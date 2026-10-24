namespace StashAndBench.Application.Currencies;

public static class ExchangeRateSource
{
    public const string DefaultApiBaseUrl = "https://open.er-api.com/v6/";
    public const string ProviderUrl = "https://www.exchangerate-api.com";
    public const string Description = "Rates are fetched online when needed and cached in settings for 6 hours. The source updates daily.";
    public static TimeSpan CacheDuration { get; } = TimeSpan.FromHours(6);

    public static IReadOnlyList<string> SupportedCurrencyCodes { get; } =
        Array.AsReadOnly(new[] { "USD", "EUR", "UAH", "PLN", "DKK", "GBP", "CAD", "JPY" });
}
