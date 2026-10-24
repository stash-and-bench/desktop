using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelKitManager.Application.Configuration;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Export;
using ModelKitManager.Application.Import;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Workshop;

namespace ModelKitManager.Application;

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
