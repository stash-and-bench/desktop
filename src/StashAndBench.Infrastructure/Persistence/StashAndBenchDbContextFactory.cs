using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StashAndBench.Infrastructure.Persistence;

public sealed class StashAndBenchDbContextFactory : IDesignTimeDbContextFactory<StashAndBenchDbContext>
{
    public StashAndBenchDbContext CreateDbContext(string[] args)
    {
        var databasePath = StashAndBenchDatabase.EnsureDatabaseDirectory(
            StashAndBenchDatabase.GetDefaultDatabasePath());

        var optionsBuilder = new DbContextOptionsBuilder<StashAndBenchDbContext>();
        optionsBuilder.UseSqlite(StashAndBenchDatabase.CreateConnectionString(databasePath));

        return new StashAndBenchDbContext(optionsBuilder.Options, TimeProvider.System);
    }
}
