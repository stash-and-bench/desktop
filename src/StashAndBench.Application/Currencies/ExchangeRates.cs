namespace StashAndBench.Application.Currencies;

public sealed class ExchangeRates
{
    public string BaseCurrencyCode { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, decimal> Rates { get; init; }
        = new Dictionary<string, decimal>();

    public DateTimeOffset RetrievedAt { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }

    public bool IsValid() => BaseCurrencyCode == "USD"
        && RetrievedAt != default
        && RetrievedAt <= DateTimeOffset.MaxValue - ExchangeRateSource.CacheDuration
        && UpdatedAt is { } updatedAt && updatedAt != default && updatedAt <= RetrievedAt
        && Rates is not null
        && Rates.TryGetValue("USD", out var baseRate) && baseRate == 1m
        && ExchangeRateSource.SupportedCurrencyCodes.All(code =>
            Rates.TryGetValue(code, out var rate) && rate > 0m);

    public bool IsFresh(DateTimeOffset now) => IsValid()
        && RetrievedAt <= now && now - RetrievedAt < ExchangeRateSource.CacheDuration;
}
