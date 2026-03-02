using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Channels;
using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;
using Cally.Application.Implementations;
using Cally.Configuration.Options;
using Cally.Domain.Attributes;
using Cally.Domain.Channels;
using Cally.Domain.Entities;
using Cally.Domain.Enums;
using Cally.Infrastructure.BackgroundServices;
using Cally.Infrastructure.Locking;
using Cally.Infrastructure.Serialization;
using Cally.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cally.Configuration.Builder;

/// <summary>
/// Builder for configuring Cally services.
/// </summary>
public sealed class CallyBuilder
{
    private readonly IServiceCollection _services;
    private readonly CallyOptions _options;
    private readonly RedisOptions _redisOptions = new();
    private readonly MemoryOptions _memoryOptions = new();
    private readonly List<Action<IServiceProvider, Application.Implementations.Cally>> _tableRegistrations = new();
    private bool _verboseLogging;

    internal CallyBuilder(IServiceCollection services, CallyOptions options)
    {
        _services = services;
        _options = options;
    }

    /// <summary>
    /// Configures Redis connection settings.
    /// </summary>
    public CallyBuilder WithRedisConnection(string connectionString, Action<RedisOptions>? configure = null)
    {
        _redisOptions.ConnectionString = connectionString;

        configure?.Invoke(_redisOptions);

        return this;
    }

    /// <summary>
    /// Configures in-memory storage limits.
    /// </summary>
    public CallyBuilder WithMemoryLimits(Action<MemoryOptions> configure)
    {
        configure(_memoryOptions);

        return this;
    }

    /// <summary>
    /// Registers a table type for micro-ORM operations.
    /// </summary>
    public CallyBuilder WithTable<T>(Action<TableOptions<T>>? configure = null) where T : class
    {
        TableOptions<T> tableOptions = new();

        configure?.Invoke(tableOptions);

        _tableRegistrations.Add((sp, cally) =>
        {
            var metadata = BuildTableMetadata<T>(tableOptions);

            cally.RegisterTable<T>(metadata);
        });

        return this;
    }

    /// <summary>
    /// Enables verbose logging for debugging.
    /// </summary>
    public CallyBuilder TellMeEverything()
    {
        _verboseLogging = true;

        return this;
    }

    /// <summary>
    /// Builds and registers all Cally services.
    /// </summary>
    internal void Build()
    {
        _services.AddSingleton(_options);
        _services.AddSingleton(_redisOptions);
        _services.AddSingleton(_memoryOptions);

        _services.AddSingleton<ICallySerializer, CallyJsonSerializer>();

        RegisterStorages();

        RegisterLockManager();

        RegisterSyncService();

        RegisterCally();
    }

    private void RegisterStorages()
    {
        if (_options.PrimaryStorage == CallyStorage.Redis)
        {
            _services.AddSingleton<ICallyStorage>(sp =>
            {
                var redisClient = CreateRedisClient(sp);

                return new RedisStorage(redisClient, _options.KeyPrefix);
            });
        }
        else
        {
            _services.AddSingleton<ICallyStorage>(sp =>
                new MemoryStorage(
                    _memoryOptions.MaxSize?.Bytes,
                    _memoryOptions.EvictionPolicy,
                    _memoryOptions.CleanupIntervalSeconds
                )
            );
        }

        var fallbackType = _options.EffectiveFallbackStorage;

        if (fallbackType == CallyStorage.Redis)
        {
            _services.AddKeyedSingleton<ICallyStorage>("fallback", (sp, _) =>
            {
                var redisClient = CreateRedisClient(sp);

                return new RedisStorage(redisClient, $"{_options.KeyPrefix}:fallback");
            });
        }
        else
        {
            _services.AddKeyedSingleton<ICallyStorage>("fallback", (sp, _) =>
                new MemoryStorage(
                    _memoryOptions.MaxSize?.Bytes,
                    _memoryOptions.EvictionPolicy,
                    _memoryOptions.CleanupIntervalSeconds
                )
            );
        }
    }

    private static IRedisClient CreateRedisClient(IServiceProvider sp)
    {
        // TODO: User can provide their own IRedisClient implementation
        var client = sp.GetService<IRedisClient>();

        if (client is null)
        {
            throw new InvalidOperationException(
                "No IRedisClient registered. Register your Redis client implementation using services.AddSingleton<IRedisClient, YourRedisClient>()");
        }

        return client;
    }

    private void RegisterLockManager()
    {
        if (_options.PrimaryStorage == CallyStorage.Redis)
        {
            _services.AddSingleton<ILockManager>(sp =>
            {
                var redisClient = sp.GetRequiredService<IRedisClient>();

                return new RedisLockManager(redisClient, $"{_options.KeyPrefix}:lock");
            });
        }
        else
        {
            _services.AddSingleton<ILockManager, InMemoryLockManager>();
        }
    }

    private void RegisterSyncService()
    {
        var channel = Channel.CreateBounded<FallbackSyncCommand>(
            new BoundedChannelOptions(_options.SyncChannelCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            }
        );

        _services.AddSingleton(channel);
        _services.AddSingleton(channel.Writer);
        _services.AddSingleton(channel.Reader);

        _services.AddSingleton<FallbackSyncService>(sp =>
        {
            var primaryStorage = sp.GetRequiredService<ICallyStorage>();
            var fallbackStorage = sp.GetRequiredKeyedService<ICallyStorage>("fallback");
            var logger = sp.GetRequiredService<ILogger<FallbackSyncService>>();

            return new FallbackSyncService(
                primaryStorage,
                fallbackStorage,
                _options.FallbackRetry.Value,
                logger,
                _options.SyncChannelCapacity
            );
        });

        _services.AddHostedService(sp => sp.GetRequiredService<FallbackSyncService>());
        _services.AddSingleton<IFallbackSyncState>(sp => sp.GetRequiredService<FallbackSyncService>());
    }

    private void RegisterCally()
    {
        _services.AddSingleton<ICally>(sp =>
        {
            var primaryStorage = sp.GetRequiredService<ICallyStorage>();
            var fallbackStorage = sp.GetRequiredKeyedService<ICallyStorage>("fallback");
            var serializer = sp.GetRequiredService<ICallySerializer>();
            var lockManager = sp.GetRequiredService<ILockManager>();
            var channelWriter = sp.GetRequiredService<ChannelWriter<FallbackSyncCommand>>();
            var syncState = sp.GetRequiredService<IFallbackSyncState>();

            var config = new CallyConfiguration
            {
                PrimaryStorageType = _options.PrimaryStorage,
                FallbackStorageType = _options.EffectiveFallbackStorage,
                DefaultExpiration = _options.DefaultExpiration,
                LockExpiry = _options.LockExpiry,
                LockTimeout = _options.LockTimeout,
                FallbackRetryPeriod = _options.FallbackRetry.Value
            };

            var cally = new Application.Implementations.Cally(
                primaryStorage,
                fallbackStorage,
                serializer,
                lockManager,
                config,
                channelWriter,
                syncState);

            foreach (var registration in _tableRegistrations)
                registration(sp, cally);

            return cally;
        });
    }

    private static TableMetadata BuildTableMetadata<T>(TableOptions<T> options) where T : class
    {
        var type = typeof(T);

        // Determine table name
        var tableName = options.TableName
                        ?? type.GetCustomAttribute<CallyTableAttribute>()?.Name
                        ?? type.Name;

        // Determine key property
        var keyPropertyName = GetKeyPropertyName<T>(options);

        // Determine indexed properties
        var indexedProperties = GetIndexedProperties<T>(options);

        // Get default expiration
        var defaultExpiration = options.DefaultExpiration
                                ?? (type.GetCustomAttribute<CallyTableAttribute>()?.DefaultExpirationMinutes is int mins
                                    ? TimeSpan.FromMinutes(mins)
                                    : null);

        return new TableMetadata
        {
            TableName = tableName,
            EntityTypeName = type.AssemblyQualifiedName ?? type.FullName ?? type.Name,
            KeyPropertyName = keyPropertyName,
            IndexedProperties = indexedProperties,
            DefaultExpiration = defaultExpiration,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static string GetKeyPropertyName<T>(TableOptions<T> options) where T : class
    {
        // From fluent config
        if (options.KeyPropertyExpression is not null)
        {
            return GetPropertyName(options.KeyPropertyExpression);
        }

        var type = typeof(T);

        // From [CallyKey] attribute
        var keyProperty = type.GetProperties()
            .FirstOrDefault(p => p.GetCustomAttribute<CallyKeyAttribute>() is not null);

        if (keyProperty is not null)
            return keyProperty.Name;

        // Convention: "Id" or "{TypeName}Id"
        var idProperty = type.GetProperty("Id") ?? type.GetProperty($"{type.Name}Id");

        if (idProperty is not null)
            return idProperty.Name;

        throw new InvalidOperationException(
            $"No key property found for type {type.Name}. Use [CallyKey] attribute or configure with .KeyProperty()");
    }

    private static string[] GetIndexedProperties<T>(TableOptions<T> options) where T : class
    {
        var type = typeof(T);
        var indexed = new HashSet<string>();

        // From fluent config
        foreach (var expr in options.IndexExpressions)
        {
            indexed.Add(GetPropertyName(expr));
        }

        // From [CallyIndex] attributes
        foreach (var prop in type.GetProperties())
        {
            if (prop.GetCustomAttribute<CallyIndexAttribute>() is not null)
            {
                indexed.Add(prop.Name);
            }
        }

        return indexed.ToArray();
    }

    private static string GetPropertyName<T>(Expression<Func<T, object>> expression)
    {
        var member = expression.Body switch
        {
            MemberExpression m => m,
            UnaryExpression { Operand: MemberExpression m } => m,
            _ => throw new ArgumentException("Expression must be a property access", nameof(expression))
        };

        return member.Member.Name;
    }
}