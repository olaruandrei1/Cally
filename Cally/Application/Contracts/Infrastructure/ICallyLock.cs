namespace Cally.Application.Contracts.Infrastructure;

/// <summary>
/// Handle to a distributed lock. Dispose to release.
/// </summary>
/// <remarks>
/// Use distributed locks for scenarios where you need to ensure only one instance
/// executes a piece of code at a time across multiple servers.
/// 
/// Common use cases:
/// - Processing a job only once across multiple instances
/// - Preventing duplicate payments
/// - Coordinating access to external resources
/// </remarks>
/// <example>
/// await using var lockHandle = await cally.TryAcquireLockAsync("process-order:456", TimeSpan.FromMinutes(5));
/// if (lockHandle is not null)
/// {
///     // Only one instance will execute this
///     await ProcessSomethingAsync(456);
/// }
/// </example>
public interface ICallyLock : IAsyncDisposable
{
    /// <summary>
    /// The lock key.
    /// </summary>
    string Key { get; }

    /// <summary>
    /// Whether the lock is currently held by this handle.
    /// May become false if the lock expires or is released.
    /// </summary>
    bool IsHeld { get; }

    /// <summary>
    /// Extends the lock expiration time.
    /// Use this for long-running operations to prevent the lock from expiring.
    /// </summary>
    /// <param name="expiry">New expiration time from now.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the lock was extended, false if it was already released or expired.</returns>
    /// <example>
    /// await using var lockHandle = await cally.AcquireLockAsync("long-job", TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(30));
    /// 
    /// await Step1Async();  // Takes 30 seconds
    /// await lockHandle.ExtendAsync(TimeSpan.FromMinutes(1));  // Extend before it expires
    /// await Step2Async();  // Takes another 30 seconds
    /// </example>
    Task<bool> ExtendAsync(TimeSpan expiry, CancellationToken ct = default);
}