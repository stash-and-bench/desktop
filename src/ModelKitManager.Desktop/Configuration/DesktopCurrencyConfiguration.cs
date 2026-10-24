using System.Text.Json;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopCurrencyConfiguration
{
    public static CurrencyOptions Load(string? desktopSettingsPath = null)
        => Load(new DesktopSettingsStore(desktopSettingsPath));

    internal static CurrencyOptions Load(DesktopSettingsStore desktopSettings, string? settingsPath = null)
    {
        var options = new CurrencyOptions();
        settingsPath ??= Path.Combine(
            AppContext.BaseDirectory,
            ConfigurationNames.SettingsFileName);

        if (File.Exists(settingsPath))
        {
            ApplySettingsFile(options, settingsPath);
        }

        if (CurrencyCode.TryCreate(desktopSettings.ConfiguredLocalCurrency, out var localCurrency))
        {
            ApplyLocalCurrency(options, localCurrency.Value);
        }

        CurrencyOptionsValidator.ValidateAndNormalize(options);

        if (!MockExchangeRateProvider.KnownRates.ContainsKey(options.LocalCurrency))
        {
            throw new InvalidOperationException("Local currency is unsupported by the fixed mock rates.");
        }

        return options;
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

    private static void ApplySettingsFile(CurrencyOptions options, string settingsPath)
    {
        using var stream = File.OpenRead(settingsPath);
        using var document = JsonDocument.Parse(stream);

        if (!document.RootElement.TryGetProperty(
                ConfigurationNames.Sections.Currency,
                out var currencySection)
            || currencySection.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (TryGetStringArray(currencySection, nameof(CurrencyOptions.BaseCurrencies), out var baseCurrencies))
        {
            options.BaseCurrencies = baseCurrencies;
        }

        if (TryGetString(currencySection, nameof(CurrencyOptions.LocalCurrency), out var localCurrency))
        {
            options.LocalCurrency = localCurrency;
        }

        if (TryGetString(currencySection, nameof(CurrencyOptions.DefaultOriginalCurrency), out var defaultOriginalCurrency))
        {
            options.DefaultOriginalCurrency = defaultOriginalCurrency;
        }

        if (TryGetString(currencySection, nameof(CurrencyOptions.ExchangeRateApiBaseUrl), out var exchangeRateApiBaseUrl))
        {
            options.ExchangeRateApiBaseUrl = exchangeRateApiBaseUrl;
        }
    }

    private static bool TryGetString(
        JsonElement section,
        string propertyName,
        out string value)
    {
        value = string.Empty;

        if (!section.TryGetProperty(propertyName, out var property)
            || property.ValueKind is not JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryGetStringArray(
        JsonElement section,
        string propertyName,
        out string[] values)
    {
        values = [];

        if (!section.TryGetProperty(propertyName, out var property)
            || property.ValueKind is not JsonValueKind.Array)
        {
            return false;
        }

        values = property
            .EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString() ?? string.Empty)
            .ToArray();

        return true;
    }
}
