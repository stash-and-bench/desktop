using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Desktop.Views;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop;

public static class DependencyInjection
{
    public static IServiceCollection AddDesktop(this IServiceCollection services)
    {
        services.AddApplication();
        services.AddInfrastructure(ModelKitManagerDatabase.GetDefaultDatabasePath());

        services.AddSingleton<KitsPageViewModel>();
        services.AddSingleton<AddKitPageViewModel>();
        services.AddSingleton<LookupsPageViewModel>();
        services.AddSingleton<ExportPageViewModel>();
        services.AddSingleton<BackupPageViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>();

        return services;
    }
}
