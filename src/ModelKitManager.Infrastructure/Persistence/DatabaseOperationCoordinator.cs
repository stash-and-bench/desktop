using Microsoft.Extensions.Logging;
using ModelKitManager.Application.Backup;

namespace ModelKitManager.Infrastructure.Persistence;

/// <summary>Leases cover entire context lifetimes, including open readers and transactions.</summary>
public sealed class DatabaseOperationCoordinator : IDatabaseOperationState
{
    private readonly ILogger<DatabaseOperationCoordinator> _logger;

    public DatabaseOperationCoordinator(ILogger<DatabaseOperationCoordinator> logger)
    {
        _logger = logger;
    }

    private readonly object _sync = new();
    private int _contextCount;
    private TaskCompletionSource? _drained;
    private bool _isRestoring;
    private bool _restartRequired;
    private string? _safetyBackupPath;

    public bool IsRestoring { get { lock (_sync) return _isRestoring; } }
    public bool RestartRequired { get { lock (_sync) return _restartRequired; } }
    public string? SafetyBackupPath { get { lock (_sync) return _safetyBackupPath; } }
    public event EventHandler? Changed;

    internal IDisposable EnterContext()
    {
        lock (_sync)
        {
            if (_restartRequired)
                throw new InvalidOperationException("Restart Model Kit Manager before using the database again.");
            if (_isRestoring)
                throw new InvalidOperationException("Database restore is in progress. Wait for it to finish.");
            _contextCount++;
            return new ContextLease(this);
        }
    }

    internal async Task<IDisposable> BeginRestoreAsync(CancellationToken cancellationToken)
    {
        Task drained;
        lock (_sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_restartRequired || _isRestoring)
                throw new InvalidOperationException("Database restore is unavailable. Wait for restore to finish or restart the application.");
            _isRestoring = true;
            _safetyBackupPath = null;
            drained = _contextCount == 0
                ? Task.CompletedTask
                : (_drained = new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }

        try
        {
            NotifyChanged();
            await drained.WaitAsync(cancellationToken);
            return new RestoreLease(this);
        }
        catch
        {
            EndRestore();
            throw;
        }
    }

    internal void SetSafetyBackup(string path)
    {
        lock (_sync) _safetyBackupPath = path;
        NotifyChanged();
    }

    internal void RequireRestart()
    {
        lock (_sync) _restartRequired = true;
        NotifyChanged();
    }

    private void ExitContext()
    {
        lock (_sync)
        {
            if (--_contextCount == 0)
                _drained?.TrySetResult();
        }
    }

    private void EndRestore()
    {
        lock (_sync)
        {
            _isRestoring = false;
            _drained = null;
        }
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        // Observers must not turn a committed replacement into a failed or canceled operation.
        if (Changed is not { } handlers) return;
        foreach (EventHandler handler in handlers.GetInvocationList())
        {
            try { handler(this, EventArgs.Empty); }
            catch (Exception ex) { _logger.LogError(ex, "Database availability observer failed."); }
        }
    }

    private sealed class ContextLease : IDisposable
    {
        public ContextLease(DatabaseOperationCoordinator owner)
        {
            _owner = owner;
        }

        private DatabaseOperationCoordinator? _owner;
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ExitContext();
    }

    private sealed class RestoreLease : IDisposable
    {
        public RestoreLease(DatabaseOperationCoordinator owner)
        {
            _owner = owner;
        }

        private DatabaseOperationCoordinator? _owner;
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.EndRestore();
    }
}
