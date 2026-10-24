using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelKitManager.Application.Backup;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Infrastructure.Backup;
using ModelKitManager.Infrastructure.Images;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructure(
            string databasePath)
        {
            // Resolve only after desktop options have passed startup validation.
            services.AddSingleton(_ => new ModelKitDatabaseOptions(
                ModelKitManagerDatabase.EnsureDatabaseDirectory(databasePath)));
            services.TryAddSingleton(TimeProvider.System);
            services.AddDbContextFactory<ModelKitManagerDbContext>((serviceProvider, options) =>
            {
                var databaseOptions = serviceProvider.GetRequiredService<ModelKitDatabaseOptions>();
                options.UseSqlite(ModelKitManagerDatabase.CreateConnectionString(databaseOptions.DatabasePath));
            });
            services.AddSingleton<DatabaseOperationCoordinator>();
            services.AddSingleton<IDatabaseOperationState>(provider =>
                provider.GetRequiredService<DatabaseOperationCoordinator>());
            services.Replace(ServiceDescriptor.Singleton<IDbContextFactory<ModelKitManagerDbContext>, CoordinatedDbContextFactory>());
            services.AddSingleton<ModelKitManagerDatabaseInitializer>();
            services.AddSingleton<SqliteDatabaseBackupService>();
            services.AddSingleton<DatabaseBackupDestinationResolver>();
            services.AddSingleton<IDatabaseBackupService>(serviceProvider =>
                serviceProvider.GetRequiredService<SqliteDatabaseBackupService>());
            services.AddSingleton<IDatabaseBackupLocationProvider>(serviceProvider =>
                serviceProvider.GetRequiredService<SqliteDatabaseBackupService>());
            services.AddSingleton<IDatabaseRestoreService, SqliteDatabaseRestoreService>();
            services.AddSingleton<IModelKitStore, EfModelKitStore>();
            services.AddSingleton<IModelKitSummaryStore, EfModelKitSummaryStore>();
            services.AddSingleton<IWorkshopStore, EfWorkshopStore>();
            services.AddSingleton<IConsumablePhotoStore, EfConsumablePhotoStore>();
            services.AddSingleton<IWorkshopReportingStore, EfWorkshopReportingStore>();
            services.AddSingleton<IConsumablePhotoProcessor, SkiaConsumablePhotoProcessor>();
            services.AddSingleton(typeof(ILookupStore<>), typeof(EfLookupStore<>));

            return services;
        }
    }
}
