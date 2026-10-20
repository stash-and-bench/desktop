using Microsoft.EntityFrameworkCore;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class CoordinatedDbContextFactory(
    DbContextOptions<ModelKitManagerDbContext> options,
    TimeProvider timeProvider,
    DatabaseOperationCoordinator coordinator) : IDbContextFactory<ModelKitManagerDbContext>
{
    public ModelKitManagerDbContext CreateDbContext()
    {
        var lease = coordinator.EnterContext();
        try
        {
            return new ModelKitManagerDbContext(options, timeProvider) { OperationLease = lease };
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
