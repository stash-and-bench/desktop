namespace ModelKitManager.Application.Currencies;

public sealed class CurrencyOptions
{
    public string[] BaseCurrencies { get; set; } = ["USD", "EUR"];

    public string LocalCurrency { get; set; } = "UAH";

    public string DefaultOriginalCurrency { get; set; } = "UAH";

    public string? ExchangeRateApiBaseUrl { get; set; }
}
