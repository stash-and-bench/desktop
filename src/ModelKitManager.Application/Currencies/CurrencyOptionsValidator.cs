using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.Currencies;

public static class CurrencyOptionsValidator
{
    public static void ValidateAndNormalize(CurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();

        options.BaseCurrencies = NormalizeCurrencyCodes(options.BaseCurrencies, nameof(options.BaseCurrencies), errors).ToArray();
        options.LocalCurrency = NormalizeCurrencyCode(options.LocalCurrency, nameof(options.LocalCurrency), errors);
        options.DefaultOriginalCurrency = NormalizeCurrencyCode(options.DefaultOriginalCurrency, nameof(options.DefaultOriginalCurrency), errors);

        if (!options.BaseCurrencies.Contains("USD", StringComparer.Ordinal))
        {
            errors.Add("Currency:BaseCurrencies must include USD.");
        }

        if (!options.BaseCurrencies.Contains("EUR", StringComparer.Ordinal))
        {
            errors.Add("Currency:BaseCurrencies must include EUR.");
        }

        var supportedOriginalCurrencies = CreateSupportedCurrencyCodes(options);
        if (!supportedOriginalCurrencies.Contains(options.DefaultOriginalCurrency, StringComparer.Ordinal))
        {
            errors.Add("Currency:DefaultOriginalCurrency must be USD, EUR, or Currency:LocalCurrency.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }
    }

    public static IReadOnlyList<string> GetSupportedCurrencyCodes(CurrencyOptions options)
    {
        ValidateAndNormalize(options);

        return CreateSupportedCurrencyCodes(options);
    }

    private static IReadOnlyList<string> CreateSupportedCurrencyCodes(CurrencyOptions options)
    {
        return new[] { "USD", "EUR", options.LocalCurrency }
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static IEnumerable<string> NormalizeCurrencyCodes(
        IEnumerable<string>? values,
        string settingName,
        ICollection<string> errors)
    {
        if (values is null)
        {
            errors.Add($"Currency:{settingName} is required.");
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
            errors.Add($"Currency:{settingName} must be a three-letter ISO 4217 currency code.");
            return string.Empty;
        }

        return currencyCode.Value;
    }
}
