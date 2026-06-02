using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;

namespace ModelKitManager.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(new CurrencyOptions());
        services.TryAddSingleton<IExchangeRateProvider, MockExchangeRateProvider>();
        services.TryAddSingleton<ICurrencyConversionService, CurrencyConversionService>();
        services.AddSingleton<IModelKitService, ModelKitService>();
        services.AddSingleton<IKitLookupService, KitLookupService>();
        services.AddSingleton<ILookupManagementService, LookupManagementService>();

        return services;
    }
}
