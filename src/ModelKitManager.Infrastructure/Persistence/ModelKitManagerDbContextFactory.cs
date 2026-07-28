using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDbContextFactory : IDesignTimeDbContextFactory<ModelKitManagerDbContext>
{
    public ModelKitManagerDbContext CreateDbContext(string[] args)
    {
        var databasePath = ModelKitManagerDatabase.EnsureDatabaseDirectory(
            ModelKitManagerDatabase.GetDefaultDatabasePath());

        var optionsBuilder = new DbContextOptionsBuilder<ModelKitManagerDbContext>();
        optionsBuilder.UseSqlite(ModelKitManagerDatabase.CreateConnectionString(databasePath));

        return new ModelKitManagerDbContext(optionsBuilder.Options, TimeProvider.System);
    }
}
