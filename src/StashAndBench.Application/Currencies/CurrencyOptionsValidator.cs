using StashAndBench.Application.Configuration;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Application.Currencies;

public static class CurrencyOptionsValidator
{
    public static void ValidateAndNormalize(CurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();

        options.BaseCurrencies = NormalizeCurrencyCodes(options.BaseCurrencies, ConfigurationNames.Values.BaseCurrencies, errors).ToArray();
        options.LocalCurrency = NormalizeCurrencyCode(options.LocalCurrency, ConfigurationNames.Values.LocalCurrency, errors);
        options.DefaultOriginalCurrency = NormalizeCurrencyCode(options.DefaultOriginalCurrency, ConfigurationNames.Values.DefaultOriginalCurrency, errors);

        if (!options.BaseCurrencies.Contains("USD", StringComparer.Ordinal))
        {
            errors.Add($"{ConfigurationNames.Sections.Currency}:{ConfigurationNames.Values.BaseCurrencies} must include USD.");
        }

        if (!options.BaseCurrencies.Contains("EUR", StringComparer.Ordinal))
        {
            errors.Add($"{ConfigurationNames.Sections.Currency}:{ConfigurationNames.Values.BaseCurrencies} must include EUR.");
        }

        var supportedOriginalCurrencies = CreateSupportedCurrencyCodes();
        if (!supportedOriginalCurrencies.Contains(options.DefaultOriginalCurrency, StringComparer.Ordinal))
        {
            errors.Add($"{ConfigurationNames.Sections.Currency}:{ConfigurationNames.Values.DefaultOriginalCurrency} is not a supported currency.");
        }

        if (!string.IsNullOrWhiteSpace(options.ExchangeRateApiBaseUrl)
            && (!Uri.TryCreate(options.ExchangeRateApiBaseUrl, UriKind.Absolute, out var apiUri)
                || apiUri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(apiUri.Query)
                || !string.IsNullOrEmpty(apiUri.Fragment) || !string.IsNullOrEmpty(apiUri.UserInfo)))
            errors.Add($"{ConfigurationNames.Sections.Currency}:{ConfigurationNames.Values.ExchangeRateApiBaseUrl} must be an absolute HTTPS base URL without credentials, a query, or a fragment.");

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }
    }

    public static IReadOnlyList<string> GetSupportedCurrencyCodes(CurrencyOptions options)
    {
        ValidateAndNormalize(options);

        return CreateSupportedCurrencyCodes();
    }

    private static IReadOnlyList<string> CreateSupportedCurrencyCodes()
    {
        return ExchangeRateSource.SupportedCurrencyCodes;
    }

    private static IEnumerable<string> NormalizeCurrencyCodes(
        IEnumerable<string>? values,
        string settingName,
        ICollection<string> errors)
    {
        if (values is null)
        {
            errors.Add($"{ConfigurationNames.Sections.Currency}:{settingName} is required.");
            return [];
        }

        var normalized = new List<string>();
        foreach (var value in values)
        {
            var code = NormalizeCurrencyCode(value, settingName, errors);
            if (!string.IsNullOrWhiteSpace(code))
            {
                normalized.Add(code);
            }
        }

        return normalized.Distinct(StringComparer.Ordinal);
    }

    private static string NormalizeCurrencyCode(
        string? value,
        string settingName,
        ICollection<string> errors)
    {
        if (!CurrencyCode.TryCreate(value, out var currencyCode))
        {
            errors.Add($"{ConfigurationNames.Sections.Currency}:{settingName} must be a three-letter ISO 4217 currency code.");
            return string.Empty;
        }

        return currencyCode.Value;
    }
}
