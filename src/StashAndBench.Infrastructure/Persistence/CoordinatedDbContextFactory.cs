using Microsoft.EntityFrameworkCore;

namespace StashAndBench.Infrastructure.Persistence;

public sealed class CoordinatedDbContextFactory : IDbContextFactory<StashAndBenchDbContext>
{
    private readonly DbContextOptions<StashAndBenchDbContext> _options;
    private readonly TimeProvider _timeProvider;
    private readonly DatabaseOperationCoordinator _coordinator;

    public CoordinatedDbContextFactory(
        DbContextOptions<StashAndBenchDbContext> options,
        TimeProvider timeProvider,
        DatabaseOperationCoordinator coordinator)
    {
        _options = options;
        _timeProvider = timeProvider;
        _coordinator = coordinator;
    }

    public StashAndBenchDbContext CreateDbContext()
    {
        var lease = _coordinator.EnterContext();
        try
        {
            return new StashAndBenchDbContext(_options, _timeProvider) { OperationLease = lease };
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public Task<StashAndBenchDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}
