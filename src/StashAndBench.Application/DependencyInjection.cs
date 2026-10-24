using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StashAndBench.Application.Configuration;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Export;
using StashAndBench.Application.Import;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;

namespace StashAndBench.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplication(IConfiguration? configuration = null)
        {
            services.AddOptions(configuration ?? new ConfigurationBuilder().Build());
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton<IExchangeRateProvider, MockExchangeRateProvider>();
            services.TryAddSingleton<ICurrencyConversionService, CurrencyConversionService>();
            services.AddSingleton<IModelKitService, ModelKitService>();
            services.AddSingleton<IModelKitSummaryService, ModelKitSummaryService>();
            services.AddSingleton<IKitLookupService, KitLookupService>();
            services.AddSingleton<ILookupManagementService, LookupManagementService>();
            services.AddSingleton<IWorkshopService, WorkshopService>();
            services.AddSingleton<IWorkshopLookupService, WorkshopLookupService>();
            services.AddSingleton<IWorkshopReportingService, WorkshopReportingService>();
            services.AddSingleton<IConsumablePhotoService, ConsumablePhotoService>();
            services.AddSingleton<IModelKitExportRowProvider, ModelKitExportRowProvider>();
            services.AddSingleton<IModelKitExcelExporter, ModelKitExcelExporter>();
            services.AddSingleton<IModelKitCsvExporter, ModelKitCsvExporter>();
            services.AddSingleton<IScalematesCsvImporter, ScalematesCsvImporter>();

            return services;
        }
    }
}
