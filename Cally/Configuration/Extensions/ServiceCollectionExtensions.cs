using Cally.Application.Contracts.Application;
using Cally.Configuration.Builder;
using Cally.Configuration.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cally.Configuration.Extensions;

/// <summary>
/// Extension methods for registering Cally services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Cally distributed caching services to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Action to configure Cally options.</param>
    /// <returns>A builder for further configuration.</returns>
    /// <example>
    /// services.AddCally(options =>
    /// {
    ///     options.PrimaryStorage = CallyStorage.Redis;
    ///     options.FallbackStorage = CallyStorage.InMemory;
    ///     options.FallbackRetry = RetryPeriod.Minutes(5);
    /// })
    /// .WithRedisConnection("localhost:6379")
    /// .WithMemoryLimits(m => m.MaxSize = 512.Megabytes())
    /// .WithTable&lt;User&gt;(t => t.IndexOn(u => u.Email))
    /// .TellMeEverything();
    /// </example>
    public static CallyBuilder AddCally(this IServiceCollection services, Action<CallyOptions>? configure = null)
    {
        var options = new CallyOptions();
        configure?.Invoke(options);

        var builder = new CallyBuilder(services, options);
        
        services.AddSingleton<CallyBuilderFinalizer>(_ =>
        {
            builder.Build();
            return new CallyBuilderFinalizer();
        });

        services.AddHostedService<CallyStartupService>();

        return builder;
    }
}

/// <summary>
/// Marker class to track that builder was finalized.
/// </summary>
internal sealed class CallyBuilderFinalizer { }

/// <summary>
/// Startup service to ensure Cally is properly initialized.
/// </summary>
internal sealed class CallyStartupService(IServiceProvider serviceProvider) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = serviceProvider.GetRequiredService<CallyBuilderFinalizer>();
        _ = serviceProvider.GetRequiredService<ICally>();
        
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}