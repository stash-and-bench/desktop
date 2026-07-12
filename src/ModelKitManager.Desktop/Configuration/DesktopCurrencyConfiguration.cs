using System.Text.Json;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopCurrencyConfiguration
{
    private const string SettingsFileName = "appsettings.json";
    private const string CurrencySectionName = "Currency";

    public static CurrencyOptions Load()
    {
        var options = new CurrencyOptions();
        var settingsPath = Path.Combine(AppContext.BaseDirectory, SettingsFileName);

        if (File.Exists(settingsPath))
        {
            ApplySettingsFile(options, settingsPath);
        }

        var desktopSettings = DesktopSettingsFile.Load();
        if (CurrencyCode.TryCreate(desktopSettings.LocalCurrency, out var localCurrency))
        {
            ApplyLocalCurrency(options, localCurrency.Value);
        }

        CurrencyOptionsValidator.ValidateAndNormalize(options);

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
        var defaultOriginalCurrency = options.DefaultOriginalCurrency;
        options.LocalCurrency = parsedLocalCurrency.Value;
        var supportedOriginalCurrencies = new[] { "USD", "EUR", options.LocalCurrency };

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

        if (!document.RootElement.TryGetProperty(CurrencySectionName, out var currencySection)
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
