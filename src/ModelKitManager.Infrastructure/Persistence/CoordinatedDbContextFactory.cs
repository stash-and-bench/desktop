using Microsoft.EntityFrameworkCore;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class CoordinatedDbContextFactory : IDbContextFactory<ModelKitManagerDbContext>
{
    private readonly DbContextOptions<ModelKitManagerDbContext> _options;
    private readonly TimeProvider _timeProvider;
    private readonly DatabaseOperationCoordinator _coordinator;

    public CoordinatedDbContextFactory(
        DbContextOptions<ModelKitManagerDbContext> options,
        TimeProvider timeProvider,
        DatabaseOperationCoordinator coordinator)
    {
        _options = options;
        _timeProvider = timeProvider;
        _coordinator = coordinator;
    }

    public ModelKitManagerDbContext CreateDbContext()
    {
        var lease = _coordinator.EnterContext();
        try
        {
            return new ModelKitManagerDbContext(_options, _timeProvider) { OperationLease = lease };
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public Task<ModelKitManagerDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}
