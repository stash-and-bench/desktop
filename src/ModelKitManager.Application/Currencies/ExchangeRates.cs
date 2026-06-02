namespace ModelKitManager.Application.Currencies;

public sealed class ExchangeRates
{
    public string BaseCurrencyCode { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, decimal> Rates { get; init; }
        = new Dictionary<string, decimal>();

    public DateTimeOffset RetrievedAt { get; init; }
}
