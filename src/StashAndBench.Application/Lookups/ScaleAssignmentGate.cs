namespace StashAndBench.Application.Lookups;

// An import caches scale IDs across row commits. Keep those IDs valid until its last save.
public sealed class ScaleAssignmentGate : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    internal async Task<IDisposable> EnterImportAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        return new Lease(_gate);
    }

    internal IDisposable? TryEnterMerge(CancellationToken cancellationToken) =>
        _gate.Wait(0, cancellationToken) ? new Lease(_gate) : null;

    public void Dispose() => _gate.Dispose();

    private sealed class Lease : IDisposable
    {
        private SemaphoreSlim? _gate;

        public Lease(SemaphoreSlim gate) => _gate = gate;

        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }
}
