using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StashAndBench.Application.Backup;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Persistence;
using StashAndBench.Infrastructure.Backup;
using StashAndBench.Infrastructure.Currencies;
using StashAndBench.Infrastructure.Images;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructure(
            string databasePath)
        {
            // Resolve only after desktop options have passed startup validation.
            services.AddSingleton(_ => new ModelKitDatabaseOptions(
                StashAndBenchDatabase.EnsureDatabaseDirectory(databasePath)));
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton(provider => new ExchangeRateApiProvider(
                new HttpClient { Timeout = TimeSpan.FromSeconds(15) },
                provider.GetRequiredService<CurrencyOptions>(), provider.GetRequiredService<TimeProvider>()));
            services.TryAddSingleton<IExchangeRateProvider>(provider => provider.GetRequiredService<ExchangeRateApiProvider>());
            services.AddDbContextFactory<StashAndBenchDbContext>((serviceProvider, options) =>
            {
                var databaseOptions = serviceProvider.GetRequiredService<ModelKitDatabaseOptions>();
                options.UseSqlite(StashAndBenchDatabase.CreateConnectionString(databaseOptions.DatabasePath));
            });
            services.AddSingleton<DatabaseOperationCoordinator>();
            services.AddSingleton<IDatabaseOperationState>(provider =>
                provider.GetRequiredService<DatabaseOperationCoordinator>());
            services.Replace(ServiceDescriptor.Singleton<IDbContextFactory<StashAndBenchDbContext>, CoordinatedDbContextFactory>());
            services.AddSingleton<StashAndBenchDatabaseInitializer>();
            services.AddSingleton<SqliteDatabaseBackupService>();
            services.AddSingleton<DatabaseBackupDestinationResolver>();
            services.AddSingleton<IDatabaseBackupService>(serviceProvider =>
                serviceProvider.GetRequiredService<SqliteDatabaseBackupService>());
            services.AddSingleton<IDatabaseBackupLocationProvider>(serviceProvider =>
                serviceProvider.GetRequiredService<SqliteDatabaseBackupService>());
            services.AddSingleton<IDatabaseRestoreService, SqliteDatabaseRestoreService>();
            services.AddSingleton<IModelKitStore, EfModelKitStore>();
            services.AddSingleton<IModelKitSummaryStore, EfModelKitSummaryStore>();
            services.AddSingleton<IScaleMergeStore, EfScaleMergeStore>();
            services.AddSingleton<IWorkshopStore, EfWorkshopStore>();
            services.AddSingleton<IConsumablePhotoStore, EfConsumablePhotoStore>();
            services.AddSingleton<IWorkshopReportingStore, EfWorkshopReportingStore>();
            services.AddSingleton<IConsumablePhotoProcessor, SkiaConsumablePhotoProcessor>();
            services.AddSingleton(typeof(ILookupStore<>), typeof(EfLookupStore<>));

            return services;
        }
    }
}
