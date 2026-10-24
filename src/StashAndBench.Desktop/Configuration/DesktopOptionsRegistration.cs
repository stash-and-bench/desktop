using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Currencies;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.Configuration;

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
