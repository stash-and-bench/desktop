using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application;
using ModelKitManager.Desktop.Configuration;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Desktop.Views;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddDesktop(
            DesktopStartupPaths? paths = null)
        {
            paths ??= DesktopStartupPaths.Default;
            var desktopSettings = new DesktopSettingsStore(paths.SettingsPath);
            services.AddSingleton(desktopSettings);
            services.AddLogging();
            services.AddApplication(DesktopOptionsConfiguration.Load(paths.ConfigurationPath));
            services.AddOptions(desktopSettings);
            services.AddInfrastructure(paths.DatabasePath);

            services.AddSingleton<IUserDialogService, UserDialogService>();
            services.AddSingleton<IExternalLinkService, ExternalLinkService>();
            services.AddSingleton<IExportFileSaveService, ExportFileSaveService>();
            services.AddSingleton<IImportFileOpenService, ImportFileOpenService>();
            services.AddSingleton<IDatabaseRestoreFileOpenService, DatabaseRestoreFileOpenService>();
            services.AddSingleton<
                IConsumablePhotoFileOpenService,
                ConsumablePhotoFileOpenService>();
            services.AddSingleton<
                IConsumablePhotoBitmapService,
                ConsumablePhotoBitmapService>();
            services.AddSingleton<
                IConsumablePhotoPreviewService,
                ConsumablePhotoPreviewService>();
            services.AddSingleton<
                IConsumableThumbnailCache,
                ConsumableThumbnailCache>();
            services.AddSingleton<IApplicationThemeService>(sp => new ApplicationThemeService(sp.GetRequiredService<DesktopSettingsStore>()));
            services.AddSingleton<ILocalCurrencySettingsService>(sp => new LocalCurrencySettingsService(
                sp.GetRequiredService<ModelKitManager.Application.Currencies.CurrencyOptions>(), sp.GetRequiredService<DesktopSettingsStore>()));

            services.AddSingleton<KitsListViewModel>();
            services.AddSingleton<SummaryViewModel>();
            services.AddSingleton<KitEditViewModel>();
            services.AddSingleton<KitDetailsViewModel>();
            services.AddSingleton<LookupsViewModel>();
            services.AddSingleton<ToolsListViewModel>();
            services.AddSingleton<ToolEditViewModel>();
            services.AddSingleton<ToolCategoriesViewModel>();
            services.AddSingleton<MaintenanceEditViewModel>();
            services.AddSingleton<MaintenanceDueViewModel>();
            services.AddSingleton<ConsumablesListViewModel>();
            services.AddSingleton<ConsumableEditViewModel>();
            services.AddSingleton<ConsumableCategoriesViewModel>();
            services.AddSingleton<StorageLocationsViewModel>();
            services.AddSingleton<ToolConsumableRelationshipEditViewModel>();
            services.AddSingleton<ImportViewModel>();
            services.AddSingleton<ExportViewModel>();
            services.AddSingleton<BackupViewModel>();
            services.AddSingleton<SettingsViewModel>();
            services.AddSingleton<NavigationViewModel>();
            services.AddSingleton<MainWindowViewModel>();

            services.AddSingleton<MainWindow>();

            return services;
        }
    }
}
