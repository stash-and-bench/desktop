namespace ModelKitManager.Application.Currencies;

public sealed class CurrencyConversionResult
{
    public bool Success { get; init; }

    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string LocalCurrencyCode { get; init; } = string.Empty;

    public DateTimeOffset? ExchangeRateUpdatedAt { get; init; }

    public string? ErrorMessage { get; init; }
}
