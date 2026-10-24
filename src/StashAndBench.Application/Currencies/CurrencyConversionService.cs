using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Application.Currencies;

public sealed class CurrencyConversionService
    : ICurrencyConversionService
{
    private readonly IExchangeRateProvider _exchangeRateProvider;
    private readonly CurrencyOptions _options;

    public CurrencyConversionService(
        IExchangeRateProvider exchangeRateProvider,
        CurrencyOptions options)
    {
        _exchangeRateProvider = exchangeRateProvider;
        _options = options;
    }

    public async Task<CurrencyConversionResult> ConvertAsync(
        decimal amount,
        string sourceCurrencyCode,
        CancellationToken cancellationToken)
    {
        CurrencyOptionsValidator.ValidateAndNormalize(_options);
        // Capture the target before awaiting: a preference change must not split
        // the converted amount from the code used to calculate it.
        var localCurrencyCode = _options.LocalCurrency;

        if (amount < 0)
        {
            return Failure("Amount cannot be negative.");
        }

        if (!CurrencyCode.TryCreate(sourceCurrencyCode, out var sourceCurrency))
        {
            return Failure("Original cost currency is not valid.");
        }

        var supportedCurrencyCodes = CurrencyOptionsValidator.GetSupportedCurrencyCodes(_options);
        if (!supportedCurrencyCodes.Contains(sourceCurrency.Value, StringComparer.Ordinal))
        {
            return Failure($"Exchange rate for {sourceCurrency.Value} is unavailable.");
        }

        try
        {
            var rates = await _exchangeRateProvider.GetCurrentRatesAsync(cancellationToken);
            if (!CurrencyCode.TryCreate(rates.BaseCurrencyCode, out var baseCurrency))
            {
                return Failure("Exchange-rate provider returned an invalid base currency.");
            }

            var costUsd = Convert(amount, sourceCurrency.Value, "USD", baseCurrency.Value, rates.Rates, out var usdError);
            var costEur = Convert(amount, sourceCurrency.Value, "EUR", baseCurrency.Value, rates.Rates, out var eurError);
            var costLocal = Convert(amount, sourceCurrency.Value, localCurrencyCode, baseCurrency.Value, rates.Rates, out var localError);

            var error = usdError ?? eurError ?? localError;
            if (error is not null)
            {
                return Failure(error);
            }

            return new CurrencyConversionResult
            {
                Success = true,
                CostUsd = costUsd,
                CostEur = costEur,
                CostLocal = costLocal,
                LocalCurrencyCode = localCurrencyCode,
                ExchangeRateUpdatedAt = rates.UpdatedAt ?? rates.RetrievedAt
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return Failure("Could not fetch exchange rates. Check your internet connection and try again. Existing converted amounts have been kept.");
        }
    }

    private CurrencyConversionResult Failure(string message)
    {
        CurrencyOptionsValidator.ValidateAndNormalize(_options);

        return new CurrencyConversionResult
        {
            Success = false,
            LocalCurrencyCode = _options.LocalCurrency,
            ErrorMessage = message
        };
    }

    private static decimal? Convert(
        decimal amount,
        string sourceCurrencyCode,
        string targetCurrencyCode,
        string baseCurrencyCode,
        IReadOnlyDictionary<string, decimal> rates,
        out string? error)
    {
        error = null;

        if (!TryGetRate(sourceCurrencyCode, baseCurrencyCode, rates, out var sourceRate))
        {
            error = $"Exchange rate for {sourceCurrencyCode} is unavailable.";
            return null;
        }

        if (!TryGetRate(targetCurrencyCode, baseCurrencyCode, rates, out var targetRate))
        {
            error = $"Exchange rate for {targetCurrencyCode} is unavailable.";
            return null;
        }

        if (sourceRate <= 0 || targetRate <= 0)
        {
            error = "Exchange-rate provider returned a non-positive rate.";
            return null;
        }

        var amountInBaseCurrency = amount / sourceRate;
        var converted = amountInBaseCurrency * targetRate;

        return decimal.Round(converted, 2, MidpointRounding.AwayFromZero);
    }

    private static bool TryGetRate(
        string currencyCode,
        string baseCurrencyCode,
        IReadOnlyDictionary<string, decimal> rates,
        out decimal rate)
    {
        if (string.Equals(currencyCode, baseCurrencyCode, StringComparison.Ordinal))
        {
            rate = 1.00m;
            return true;
        }

        if (rates.TryGetValue(currencyCode, out rate))
        {
            return true;
        }

        var match = rates.FirstOrDefault(pair => string.Equals(pair.Key, currencyCode, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(match.Key))
        {
            rate = match.Value;
            return true;
        }

        rate = 0;
        return false;
    }
}
