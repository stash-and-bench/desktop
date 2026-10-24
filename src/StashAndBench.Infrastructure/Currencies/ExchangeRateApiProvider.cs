using System.Collections.ObjectModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using StashAndBench.Application.Currencies;

namespace StashAndBench.Infrastructure.Currencies;

public sealed class ExchangeRateApiProvider : IExchangeRateProvider, IDisposable
{
    private readonly HttpClient _client;
    private readonly CurrencyOptions _options;
    private readonly TimeProvider _timeProvider;

    public ExchangeRateApiProvider(HttpClient client, CurrencyOptions options, TimeProvider timeProvider)
    {
        _client = client;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken)
    {
        CurrencyOptionsValidator.ValidateAndNormalize(_options);
        var baseUrl = string.IsNullOrWhiteSpace(_options.ExchangeRateApiBaseUrl)
            ? ExchangeRateSource.DefaultApiBaseUrl : _options.ExchangeRateApiBaseUrl.Trim();
        var endpoint = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "latest/USD");
        var response = await _client.GetFromJsonAsync<ApiResponse>(endpoint, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (response is not { Result: "success", BaseCode: "USD", Rates: not null }
            || response.LastUpdateUnix <= 0)
            throw new InvalidDataException("The exchange-rate service returned an invalid response.");

        var rates = new ExchangeRates
        {
            BaseCurrencyCode = response.BaseCode,
            Rates = new ReadOnlyDictionary<string, decimal>(response.Rates),
            RetrievedAt = _timeProvider.GetUtcNow(),
            UpdatedAt = DateTimeOffset.FromUnixTimeSeconds(response.LastUpdateUnix)
        };
        if (!rates.IsValid())
            throw new InvalidDataException("The exchange-rate service returned incomplete or invalid rates.");
        return rates;
    }

    public void Dispose() => _client.Dispose();

    private sealed class ApiResponse
    {
        [JsonPropertyName("result")]
        public string? Result { get; init; }
        [JsonPropertyName("base_code")]
        public string? BaseCode { get; init; }
        [JsonPropertyName("time_last_update_unix")]
        public long LastUpdateUnix { get; init; }
        [JsonPropertyName("rates")]
        public Dictionary<string, decimal>? Rates { get; init; }
    }
}
