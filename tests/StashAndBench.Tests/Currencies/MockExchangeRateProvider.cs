namespace StashAndBench.Application.Currencies;

// Fixed test data only. Runtime composition uses the online provider and settings cache.
internal sealed class MockExchangeRateProvider : IExchangeRateProvider
{
    private readonly CurrencyOptions _options;
    private readonly TimeProvider _timeProvider;

    public MockExchangeRateProvider(CurrencyOptions options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
    }

    private const string BaseCurrencyCode = "USD";

    public static IReadOnlyDictionary<string, decimal> KnownRates { get; } = new System.Collections.ObjectModel.ReadOnlyDictionary<string, decimal>(new Dictionary<string, decimal>(StringComparer.Ordinal)
    {
        ["USD"] = 1.00m,
        ["EUR"] = 0.92m,
        ["UAH"] = 41.00m,
        ["PLN"] = 3.95m,
        ["DKK"] = 6.86m,
        ["GBP"] = 0.78m,
        ["CAD"] = 1.37m,
        ["JPY"] = 157.00m
    });

    public Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CurrencyOptionsValidator.ValidateAndNormalize(_options);

        var rates = new Dictionary<string, decimal>(KnownRates, StringComparer.Ordinal);

        return Task.FromResult(new ExchangeRates
        {
            BaseCurrencyCode = BaseCurrencyCode,
            Rates = rates,
            RetrievedAt = _timeProvider.GetUtcNow()
        });
    }
}
