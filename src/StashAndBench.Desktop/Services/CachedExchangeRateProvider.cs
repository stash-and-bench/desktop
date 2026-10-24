using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Configuration;

namespace StashAndBench.Desktop.Services;

public sealed class CachedExchangeRateProvider : IExchangeRateProvider, IDisposable
{
    private readonly IExchangeRateProvider _source;
    private readonly DesktopSettingsStore _settings;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    public CachedExchangeRateProvider(IExchangeRateProvider source, DesktopSettingsStore settings, TimeProvider timeProvider)
    {
        _source = source;
        _settings = settings;
        _timeProvider = timeProvider;
    }

    public async Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken)
    {
        await _refreshGate.WaitAsync(cancellationToken);
        try
        {
            var cached = _settings.CachedExchangeRates;
            if (cached is not null && cached.IsFresh(_timeProvider.GetUtcNow())) return cached;

            var rates = await _source.GetCurrentRatesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!rates.IsFresh(_timeProvider.GetUtcNow()))
                throw new InvalidDataException("The exchange-rate service returned invalid rates.");
            _settings.SaveExchangeRates(rates);
            return rates;
        }
        finally { _refreshGate.Release(); }
    }

    public void Dispose() => _refreshGate.Dispose();
}
