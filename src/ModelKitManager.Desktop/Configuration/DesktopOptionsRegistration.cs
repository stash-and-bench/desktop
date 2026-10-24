using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopOptionsRegistration
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddOptions(DesktopSettingsStore settings)
        {
            services.PostConfigure<CurrencyOptions>(options =>
            {
                if (CurrencyCode.TryCreate(settings.ConfiguredLocalCurrency, out var localCurrency))
                    DesktopCurrencyConfiguration.ApplyLocalCurrency(options, localCurrency.Value);
            });
            return services;
        }
    }
}
