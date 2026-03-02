using System.Linq.Expressions;
using System.Reflection;
using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;
using Cally.Domain.Attributes;
using Cally.Domain.DTOs;
using Cally.Domain.Entities;
using Cally.Domain.Exceptions;

namespace Cally.Application.Implementations;

/// <summary>
/// Implementation of micro-ORM table operations.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
internal sealed class CallyTable<T> : ICallyTable<T>, CallyTableContext<T> where T : class
{
    private readonly ICallyStorage _primaryStorage;
    private readonly ICallyStorage _fallbackStorage;
    private readonly ICallySerializer _serializer;
    private readonly TableMetadata _metadata;
    
    private readonly string _tablePrefix;
    private readonly string _indexPrefix;

    private TimeSpan? _expiration;
    private bool _ignoreIndexRestriction;

    private readonly PropertyInfo _keyProperty;
    private readonly Dictionary<string, PropertyInfo> _indexedProperties;
    private readonly Func<T, object> _keyGetter;

    internal CallyTable(
        ICallyStorage primaryStorage,
        ICallyStorage fallbackStorage,
        ICallySerializer serializer,
        TableMetadata metadata
    )
    {
        _primaryStorage = primaryStorage ?? throw new ArgumentNullException(nameof(primaryStorage));
        _fallbackStorage = fallbackStorage ?? throw new ArgumentNullException(nameof(fallbackStorage));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _metadata = metadata;

        _tablePrefix = $"cally:tbl:{_metadata.TableName}";
        _indexPrefix = $"cally:idx:{_metadata.TableName}";

        _keyProperty = GetKeyProperty();
        _keyGetter = CreateKeyGetter(_keyProperty);
        _indexedProperties = GetIndexedProperties();
    }

    #region Configuration (Chainable)

    /// <inheritdoc />
    public ICallyTable<T> WithExpiration(TimeSpan expiration)
    {
        _expiration = expiration;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyTable<T> IgnoreIndexRestriction()
    {
        _ignoreIndexRestriction = true;
        
        return this;
    }

    #endregion

    #region Create Operations

    /// <inheritdoc />
    public async Task InsertAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var key = GetEntityKey(entity);
        var storageKey = BuildEntityKey(key);

        if (await GetStorageAsync().ExistsAsync(storageKey, ct))
        {
            throw new DuplicateEntityException(typeof(T), key);
        }

        await SaveEntityInternalAsync(entity, key, ct);
    }

    /// <inheritdoc />
    public async Task InsertManyAsync(IEnumerable<T> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);

        foreach (var entity in entities)
            await InsertAsync(entity, ct);
    }

    /// <inheritdoc />
    public Task InsertManyAsync(params T[] entities)
    => InsertManyAsync(entities.AsEnumerable());

    #endregion

    #region Read Operations

    /// <inheritdoc />
    public async Task<T?> GetAsync(object id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        var storageKey = BuildEntityKey(id);
        var bytes = await GetStorageAsync().GetAsync(storageKey, ct);

        return bytes is null ? null : _serializer.Deserialize<T>(bytes);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> GetManyAsync(IEnumerable<object> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var idList = ids.ToList();
        
        if (idList.Count.Equals(0))
            return Array.Empty<T>();

        var storageKeys = idList.Select(BuildEntityKey).ToList();
        var results = await GetStorageAsync().GetManyAsync(storageKeys, ct);

        return results.Values
            .Select(bytes => _serializer.Deserialize<T>(bytes))
            .Where(entity => entity is not null)
            .Cast<T>()
            .ToList();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<T>> GetManyAsync(params object[] ids)
    => GetManyAsync(ids.AsEnumerable());

    /// <inheritdoc />
    public async Task<CallyPaginatedResult<T>> GetPaginatedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");

        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "PageSize must be at least 1.");

        var allEntities = await GetAllAsync(ct);
        var totalCount = allEntities.Count;

        var pagedEntities = allEntities
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new CallyPaginatedResult<T>
        {
            Items = pagedEntities,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <inheritdoc />
    public async Task<CallyPaginatedResult<T>> GetPaginatedAsync(
        Expression<Func<T, bool>> predicate, 
        int page, 
        int pageSize, 
        CancellationToken ct = default
    )
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");

        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "PageSize must be at least 1.");

        var matchingEntities = await WhereAsync(predicate, ct);
        var totalCount = matchingEntities.Count;

        var pagedEntities = matchingEntities
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new CallyPaginatedResult<T>
        {
            Items = pagedEntities,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
    {
        var pattern = $"{_tablePrefix}:*";
        var keys = await GetStorageAsync().GetKeysAsync(pattern, ct);

        if (keys.Count == 0)
            return Array.Empty<T>();

        var results = await GetStorageAsync().GetManyAsync(keys, ct);

        return results.Values
            .Select(bytes => _serializer.Deserialize<T>(bytes))
            .Where(entity => entity is not null)
            .Cast<T>()
            .ToList();
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        var pattern = $"{_tablePrefix}:*";
        var keys = await GetStorageAsync().GetKeysAsync(pattern, ct);
        
        return keys.Count;
    }

    #endregion

    #region Update Operations

    /// <inheritdoc />
    public async Task UpdateAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var key = GetEntityKey(entity);
        var storageKey = BuildEntityKey(key);

        if (!await GetStorageAsync().ExistsAsync(storageKey, ct))
            throw new EntityNotFoundException(typeof(T), key);

        var oldEntity = await GetAsync(key, ct);
        
        if (oldEntity is not null)
            await RemoveIndexesAsync(oldEntity, key, ct);

        await SaveEntityInternalAsync(entity, key, ct);
    }

    /// <inheritdoc />
    public async Task UpdateManyAsync(IEnumerable<T> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);

        foreach (var entity in entities)
            await UpdateAsync(entity, ct);
    }

    /// <inheritdoc />
    public Task UpdateManyAsync(params T[] entities)
    => UpdateManyAsync(entities.AsEnumerable());

    /// <inheritdoc />
    public async Task UpsertAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var key = GetEntityKey(entity);

        var oldEntity = await GetAsync(key, ct);
        
        if (oldEntity is not null)
            await RemoveIndexesAsync(oldEntity, key, ct);

        await SaveEntityInternalAsync(entity, key, ct);
    }

    /// <inheritdoc />
    public async Task UpsertManyAsync(IEnumerable<T> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);

        foreach (var entity in entities)
            await UpsertAsync(entity, ct);
    }

    /// <inheritdoc />
    public Task UpsertManyAsync(params T[] entities)
    => UpsertManyAsync(entities.AsEnumerable());

    #endregion

    #region Delete Operations

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(object id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        var entity = await GetAsync(id, ct);
        
        if (entity is null)
            return false;

        await RemoveIndexesAsync(entity, id, ct);

        var storageKey = BuildEntityKey(id);
        
        return await GetStorageAsync().RemoveAsync(storageKey, ct);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var key = GetEntityKey(entity);
        
        return await DeleteAsync(key, ct);
    }

    /// <inheritdoc />
    public async Task<int> DeleteManyAsync(IEnumerable<object> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var deleted = 0;
        
        foreach (var id in ids)
            if (await DeleteAsync(id, ct))
                deleted++;

        return deleted;
    }

    /// <inheritdoc />
    public Task<int> DeleteManyAsync(params object[] ids)
    => DeleteManyAsync(ids.AsEnumerable());

    /// <inheritdoc />
    public async Task<int> DeleteWhereAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var entities = await WhereAsync(predicate, ct);
        var deleted = 0;

        foreach (var entity in entities)
            if (await DeleteAsync(entity, ct))
                deleted++;

        return deleted;
    }

    /// <inheritdoc />
    public async Task<int> TruncateAsync(CancellationToken ct = default)
    {
        var entityPattern = $"{_tablePrefix}:*";
        
        var entityKeys = await GetStorageAsync().GetKeysAsync(entityPattern, ct);

        var indexPattern = $"{_indexPrefix}:*";
        var indexKeys = await GetStorageAsync().GetKeysAsync(indexPattern, ct);

        var allKeys = entityKeys.Concat(indexKeys).ToList();
        
        if (allKeys.Count == 0)
            return 0;

        return await GetStorageAsync().RemoveManyAsync(allKeys, ct);
    }

    #endregion

    #region Query Operations

    /// <inheritdoc />
    public ICallyQuery<T> Query()
    => new CallyQuery<T>(this, _ignoreIndexRestriction);

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> WhereAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await Query()
            .Where(predicate)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await Query()
            .Where(predicate)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await Query()
            .Where(predicate)
            .AnyAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(CancellationToken ct = default)
    => await CountAsync(ct) > 0;

    /// <inheritdoc />
    public async Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return await Query()
            .Where(predicate)
            .CountAsync(ct);
    }

    #endregion

    #region Existence Check

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(object id, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        var storageKey = BuildEntityKey(id);
        return await GetStorageAsync().ExistsAsync(storageKey, ct);
    }

    #endregion

    #region CallyTableContext Implementation

    bool CallyTableContext<T>.IsPropertyIndexed(string propertyName)
    {
        return _indexedProperties.ContainsKey(propertyName);
    }

    async Task<IReadOnlyList<T>> CallyTableContext<T>.GetAllEntitiesAsync(CancellationToken ct)
    {
        return await GetAllAsync(ct);
    }

    async Task<IReadOnlyList<string>> CallyTableContext<T>.GetEntityKeysByIndexAsync(
        string propertyName, 
        object? value, 
        CancellationToken ct)
    {
        var indexKey = BuildIndexKey(propertyName, value);
        var bytes = await GetStorageAsync().GetAsync(indexKey, ct);

        if (bytes is null)
            return Array.Empty<string>();

        return _serializer.Deserialize<List<string>>(bytes) ?? new List<string>();
    }

    async Task<IReadOnlyList<T>> CallyTableContext<T>.GetEntitiesByKeysAsync(
        IEnumerable<string> keys, 
        CancellationToken ct)
    {
        var storageKeys = keys.Select(k => $"{_tablePrefix}:{k}").ToList();
        var results = await GetStorageAsync().GetManyAsync(storageKeys, ct);

        return results.Values
            .Select(bytes => _serializer.Deserialize<T>(bytes))
            .Where(entity => entity is not null)
            .Cast<T>()
            .ToList();
    }

    #endregion

    #region Utilities

    private ICallyStorage GetStorageAsync()
    {
        // TODO: Implement failover logic
        return _primaryStorage;
    }

    private string BuildEntityKey(object id) => $"{_tablePrefix}:{id}";

    private string BuildIndexKey(string propertyName, object? value) 
    => $"{_indexPrefix}:{propertyName}:{value ?? "null"}";

    private object GetEntityKey(T entity) => _keyGetter(entity);

    private async Task SaveEntityInternalAsync(T entity, object key, CancellationToken ct)
    {
        var storageKey = BuildEntityKey(key);
        var bytes = _serializer.Serialize(entity);
        var expiration = _expiration ?? _metadata.DefaultExpiration;

        await GetStorageAsync().SetAsync(storageKey, bytes, expiration, ct);

        await UpdateIndexesAsync(entity, key, ct);
    }

    private async Task UpdateIndexesAsync(T entity, object key, CancellationToken ct)
    {
        foreach (var (propertyName, propertyInfo) in _indexedProperties)
        {
            var value = propertyInfo.GetValue(entity);
            var indexKey = BuildIndexKey(propertyName, value);

            var existingBytes = await GetStorageAsync().GetAsync(indexKey, ct);
            
            var entityKeys = existingBytes is not null
                ? _serializer.Deserialize<List<string>>(existingBytes) ?? new List<string>()
                : [];

            var keyString = key.ToString()!;
            if (entityKeys.Contains(keyString))
                continue;
            
            entityKeys.Add(keyString);
            
            var newBytes = _serializer.Serialize(entityKeys);
            
            await GetStorageAsync().SetAsync(indexKey, newBytes, null, ct);
        }
    }

    private async Task RemoveIndexesAsync(T entity, object key, CancellationToken ct)
    {
        foreach (var (propertyName, propertyInfo) in _indexedProperties)
        {
            var value = propertyInfo.GetValue(entity);
            var indexKey = BuildIndexKey(propertyName, value);

            var existingBytes = await GetStorageAsync().GetAsync(indexKey, ct);
            
            if (existingBytes is null)
                continue;

            var entityKeys = _serializer.Deserialize<List<string>>(existingBytes) ?? new List<string>();

            var keyString = key.ToString()!;
            if (!entityKeys.Remove(keyString)) 
                continue;
            
            if (entityKeys.Count.Equals(0))
            {
                await GetStorageAsync().RemoveAsync(indexKey, ct);
            }
            else
            {
                var newBytes = _serializer.Serialize(entityKeys);
                
                await GetStorageAsync().SetAsync(indexKey, newBytes, null, ct);
            }
        }
    }

    private static PropertyInfo GetKeyProperty()
    {
        var keyProperty = typeof(T).GetProperties()
            .FirstOrDefault(p => p.GetCustomAttribute<CallyKeyAttribute>() is not null);

        if (keyProperty is not null)
            return keyProperty;

        keyProperty = typeof(T).GetProperty("Id") 
            ?? typeof(T).GetProperty($"{typeof(T).Name}Id");

        return keyProperty ?? throw new InvalidKeyException(typeof(T));
    }

    private Dictionary<string, PropertyInfo> GetIndexedProperties()
    {
        return typeof(T).GetProperties()
            .Where(p => p.GetCustomAttribute<CallyIndexAttribute>() is not null)
            .ToDictionary(p => p.Name, p => p);
    }

    private static Func<T, object> CreateKeyGetter(PropertyInfo keyProperty)
    {
        var parameter = Expression.Parameter(typeof(T), "entity");
        var property = Expression.Property(parameter, keyProperty);
        var convert = Expression.Convert(property, typeof(object));

        return Expression.Lambda<Func<T, object>>(convert, parameter).Compile();
    }

    #endregion
}