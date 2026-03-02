using System.Threading.Channels;
using Cally.Application.Contracts.Application;
using Cally.Application.Contracts.Infrastructure;
using Cally.Domain.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cally.Infrastructure.BackgroundServices;

/// <summary>
/// Background service that syncs data from Fallback storage back to Primary storage
/// when Primary becomes available again.
/// </summary>
public sealed class FallbackSyncService : BackgroundService, IFallbackSyncState
{
    private readonly ICallyStorage _primaryStorage;
    private readonly ICallyStorage _fallbackStorage;
    private readonly Channel<FallbackSyncCommand> _channel;
    private readonly TimeSpan _retryPeriod;
    private readonly ILogger<FallbackSyncService> _logger;

    private readonly Dictionary<string, FallbackSyncCommand> _pendingEntries = new();
    private readonly object _pendingLock = new();

    private DateTimeOffset? _lastSyncAt;
    private DateTimeOffset? _lastSyncFailureAt;
    private string? _lastSyncError;
    private int _lastSyncCount;
    private bool _isSyncing;

    #region IFallbackSyncState Implementation

    /// <inheritdoc />
    public int PendingCount
    {
        get
        {
            lock (_pendingLock)
            {
                return _pendingEntries.Count;
            }
        }
    }

    /// <inheritdoc />
    public DateTimeOffset? LastSyncAt => _lastSyncAt;

    /// <inheritdoc />
    public DateTimeOffset? LastSyncFailureAt => _lastSyncFailureAt;

    /// <inheritdoc />
    public string? LastSyncError => _lastSyncError;

    /// <inheritdoc />
    public int LastSyncCount => _lastSyncCount;

    /// <inheritdoc />
    public bool IsSyncing => _isSyncing;

    #endregion

    /// <summary>
    /// Gets the channel writer for sending sync commands.
    /// </summary>
    public ChannelWriter<FallbackSyncCommand> Writer => _channel.Writer;

    public FallbackSyncService(
        ICallyStorage primaryStorage,
        ICallyStorage fallbackStorage,
        TimeSpan retryPeriod,
        ILogger<FallbackSyncService> logger,
        int channelCapacity = 10_000
    )
    {
        _primaryStorage = primaryStorage ?? throw new ArgumentNullException(nameof(primaryStorage));
        _fallbackStorage = fallbackStorage ?? throw new ArgumentNullException(nameof(fallbackStorage));
        _retryPeriod = retryPeriod;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _channel = Channel.CreateBounded<FallbackSyncCommand>(new BoundedChannelOptions(channelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("FallbackSyncService started. Retry period: {RetryPeriod}", _retryPeriod);

        var readTask = ReadCommandsAsync(stoppingToken);
        var syncTask = SyncLoopAsync(stoppingToken);

        await Task.WhenAll(readTask, syncTask);

        _logger.LogInformation("FallbackSyncService stopped");
    }

    /// <summary>
    /// Continuously reads commands from channel and updates pending entries.
    /// </summary>
    private async Task ReadCommandsAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var command in _channel.Reader.ReadAllAsync(ct))
            {
                ProcessCommand(command);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            /* Graceful shutdown */
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading from channel");
        }
    }

    private void ProcessCommand(FallbackSyncCommand command)
    {
        lock (_pendingLock)
        {
            switch (command.Operation)
            {
                case FallbackSyncOperation.Set:
                    _pendingEntries[command.Key] = command;
                    _logger.LogDebug("Added pending entry: {Key}", command.Key);
                    break;

                case FallbackSyncOperation.Remove:
                    _pendingEntries.Remove(command.Key);
                    _logger.LogDebug("Removed pending entry: {Key}", command.Key);
                    break;
            }
        }
    }

    /// <summary>
    /// Periodically attempts to sync pending entries to primary.
    /// </summary>
    private async Task SyncLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_retryPeriod, ct);
                await TrySyncAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in sync loop");
                _lastSyncFailureAt = DateTimeOffset.UtcNow;
                _lastSyncError = ex.Message;
            }
        }
    }

    private async Task TrySyncAsync(CancellationToken ct)
    {
        if (!await IsPrimaryAvailableAsync(ct))
        {
            _logger.LogDebug("Primary storage not available, skipping sync");
            
            return;
        }

        List<FallbackSyncCommand> entriesToSync;
        lock (_pendingLock)
        {
            if (_pendingEntries.Count == 0)
            {
                _logger.LogDebug("No pending entries to sync");
                
                return;
            }

            entriesToSync = _pendingEntries.Values.ToList();
        }

        _logger.LogInformation("Starting sync of {Count} pending entries to Primary", entriesToSync.Count);
        _isSyncing = true;

        try
        {
            var syncedCount = 0;
            var failedKeys = new List<string>();

            foreach (var entry in entriesToSync)
            {
                try
                {
                    await SyncEntryAsync(entry, ct);
                    
                    syncedCount++;

                    lock (_pendingLock)
                    {
                        _pendingEntries.Remove(entry.Key);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to sync key {Key}", entry.Key);
                    
                    failedKeys.Add(entry.Key);
                }
            }

            _lastSyncAt = DateTimeOffset.UtcNow;
            _lastSyncCount = syncedCount;

            if (failedKeys.Count > 0)
            {
                _lastSyncError = $"Failed to sync {failedKeys.Count} entries";
                
                _logger.LogWarning("Sync completed with errors. Synced: {Synced}, Failed: {Failed}",
                    syncedCount, failedKeys.Count);
            }
            else
            {
                _lastSyncError = null;
                
                _logger.LogInformation("Sync completed successfully. Synced: {Count} entries", syncedCount);
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private async Task<bool> IsPrimaryAvailableAsync(CancellationToken ct)
    {
        try
        {
            return await _primaryStorage.IsAvailableAsync(ct);
        }
        catch
        {
            return false;
        }
    }

    private async Task SyncEntryAsync(FallbackSyncCommand entry, CancellationToken ct)
    {
        if (entry.Value is null)
        {
            _logger.LogWarning("Entry {Key} has no value, skipping", entry.Key);
            
            return;
        }

        await _primaryStorage.SetAsync(entry.Key, entry.Value, entry.Expiration, ct);

        await _fallbackStorage.RemoveAsync(entry.Key, ct);

        _logger.LogDebug("Synced key {Key} to Primary", entry.Key);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _channel.Writer.Complete();

        await base.StopAsync(cancellationToken);
    }
}
