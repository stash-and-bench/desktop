namespace ModelKitManager.Application.Currencies;

public sealed class MockExchangeRateProvider : IExchangeRateProvider
{
    private readonly CurrencyOptions _options;
    private readonly TimeProvider _timeProvider;

    public MockExchangeRateProvider(CurrencyOptions options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
    }

    private const string BaseCurrencyCode = "USD";

    public const string Description = "Fixed mock rates (not live): 1 USD = 0.92 EUR = 41 UAH = 3.95 PLN = 6.86 DKK = 0.78 GBP = 1.37 CAD = 157 JPY. Rate timestamp records calculation time.";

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
