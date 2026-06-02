using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string databasePath)
    {
        var configuredPath = ModelKitManagerDatabase.EnsureDatabaseDirectory(databasePath);

        services.AddSingleton(new ModelKitDatabaseOptions(configuredPath));
        services.AddDbContext<ModelKitManagerDbContext>((serviceProvider, options) =>
        {
            var databaseOptions = serviceProvider.GetRequiredService<ModelKitDatabaseOptions>();
            options.UseSqlite(ModelKitManagerDatabase.CreateConnectionString(databaseOptions.DatabasePath));
        });

        return services;
    }
}
