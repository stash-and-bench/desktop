using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application.Configuration;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopCurrencyConfiguration
{
    public static CurrencyOptions Load(string? desktopSettingsPath = null)
        => Load(new DesktopSettingsStore(desktopSettingsPath));

    internal static CurrencyOptions Load(DesktopSettingsStore desktopSettings, string? settingsPath = null)
    {
        var services = new ServiceCollection();
        services.AddOptions(DesktopOptionsConfiguration.Load(settingsPath
            ?? Path.Combine(AppContext.BaseDirectory, ConfigurationNames.SettingsFileName)));
        services.AddOptions(desktopSettings);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<CurrencyOptions>();
    }

    internal static void ApplyLocalCurrency(CurrencyOptions options, string localCurrency)
    {
        if (!CurrencyCode.TryCreate(localCurrency, out var parsedLocalCurrency))
        {
            throw new ArgumentException("Local currency must be a three-letter ISO 4217 currency code.", nameof(localCurrency));
        }

        CurrencyOptionsValidator.ValidateAndNormalize(options);

        var previousLocalCurrency = options.LocalCurrency;
        if (!MockExchangeRateProvider.KnownRates.ContainsKey(parsedLocalCurrency.Value))
        {
            throw new ArgumentException("Local currency is unsupported by the fixed mock rates.", nameof(localCurrency));
        }
        var defaultOriginalCurrency = options.DefaultOriginalCurrency;
        options.LocalCurrency = parsedLocalCurrency.Value;
        var supportedOriginalCurrencies = CurrencyOptionsValidator.GetSupportedCurrencyCodes(options);

        if (!CurrencyCode.TryCreate(defaultOriginalCurrency, out var parsedDefaultOriginalCurrency)
            || string.Equals(parsedDefaultOriginalCurrency.Value, previousLocalCurrency, StringComparison.Ordinal)
            || !supportedOriginalCurrencies.Contains(parsedDefaultOriginalCurrency.Value, StringComparer.Ordinal))
        {
            options.DefaultOriginalCurrency = options.LocalCurrency;
        }

        CurrencyOptionsValidator.ValidateAndNormalize(options);
    }
}
