namespace ModelKitManager.Application.Currencies;

public sealed class MockExchangeRateProvider(CurrencyOptions options) : IExchangeRateProvider
{
    private const string BaseCurrencyCode = "USD";

    private static readonly IReadOnlyDictionary<string, decimal> KnownRates = new Dictionary<string, decimal>(StringComparer.Ordinal)
    {
        ["USD"] = 1.00m,
        ["EUR"] = 0.92m,
        ["UAH"] = 41.00m,
        ["PLN"] = 3.95m,
        ["DKK"] = 6.86m,
        ["GBP"] = 0.78m,
        ["CAD"] = 1.37m,
        ["JPY"] = 157.00m
    };

    public Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CurrencyOptionsValidator.ValidateAndNormalize(options);

        var rates = new Dictionary<string, decimal>(KnownRates, StringComparer.Ordinal);

        foreach (var currencyCode in CurrencyOptionsValidator.GetSupportedCurrencyCodes(options))
        {
            // TODO: Replace this fallback when a real exchange-rate provider is wired in.
            rates.TryAdd(currencyCode, 1.00m);
        }

        return Task.FromResult(new ExchangeRates
        {
            BaseCurrencyCode = BaseCurrencyCode,
            Rates = rates,
            RetrievedAt = DateTimeOffset.UtcNow
        });
    }
}
