namespace ModelKitManager.Application.Currencies;

public interface ICurrencyConversionService
{
    Task<CurrencyConversionResult> ConvertAsync(
        decimal amount,
        string sourceCurrencyCode,
        CancellationToken cancellationToken);
}
