using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;

namespace ModelKitManager.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IModelKitService, ModelKitService>();
        services.AddSingleton<IKitLookupService, KitLookupService>();
        services.AddSingleton<ILookupManagementService, LookupManagementService>();

        return services;
    }
}
