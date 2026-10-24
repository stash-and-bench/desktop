using System.ComponentModel.DataAnnotations;

namespace ModelKitManager.Application.Currencies;

public sealed class CurrencyOptions
{
    [Required, MinLength(1)]
    public string[] BaseCurrencies { get; set; } = ["USD", "EUR"];

    [Required]
    public string LocalCurrency { get; set; } = "UAH";

    [Required]
    public string DefaultOriginalCurrency { get; set; } = "UAH";

    public string? ExchangeRateApiBaseUrl { get; set; }
}
