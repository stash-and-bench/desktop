namespace ModelKitManager.Application.Currencies;

public interface IExchangeRateProvider
{
    Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken);
}
