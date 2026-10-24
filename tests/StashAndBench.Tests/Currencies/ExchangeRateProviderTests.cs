using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.ModelKits;
using StashAndBench.Desktop;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.ValueObjects;
using StashAndBench.Infrastructure.Currencies;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests.Currencies;

public sealed class ExchangeRateProviderTests
{
    [Fact]
    public async Task CacheSurvivesRestartAndRefreshesExactlyAtSixHours()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        using var source = CreateSource(handler, clock);
        var settings = new DesktopSettingsStore(location.Path);
        settings.SaveTheme(ApplicationTheme.Dark);
        settings.SaveLocalCurrency("PLN");
        settings.SaveKitNameColumnWidth(333);
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        var first = await cache.GetCurrentRatesAsync(default);
        Assert.Equal(ExchangeRateSource.DefaultApiBaseUrl + "latest/USD", handler.LastUri?.AbsoluteUri);
        Assert.Equal(clock.GetUtcNow().AddHours(-12), first.UpdatedAt);
        Assert.Equal(clock.GetUtcNow(), first.RetrievedAt);

        clock.Advance(TimeSpan.FromHours(6) - TimeSpan.FromTicks(1));
        var restartedSettings = new DesktopSettingsStore(location.Path);
        using var restarted = new CachedExchangeRateProvider(source, restartedSettings, clock);
        Assert.Equal(first.RetrievedAt, (await restarted.GetCurrentRatesAsync(default)).RetrievedAt);
        Assert.Equal(1, handler.RequestCount);
        clock.Advance(TimeSpan.FromTicks(1));
        handler.EurRate = 0.95m;
        var refreshed = await restarted.GetCurrentRatesAsync(default);
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(0.95m, refreshed.Rates["EUR"]);
        Assert.Equal(clock.GetUtcNow(), refreshed.RetrievedAt);
        var saved = new DesktopSettingsStore(location.Path);
        Assert.Equal(refreshed.RetrievedAt, saved.CachedExchangeRates?.RetrievedAt);
        Assert.Equal(ApplicationTheme.Dark, saved.ConfiguredTheme);
        Assert.Equal("PLN", saved.ConfiguredLocalCurrency);
        Assert.Equal(333, saved.ConfiguredKitNameColumnWidth);
        // A separate, older settings instance must merge the newest cache when saving preferences.
        settings.SaveLocalCurrency("UAH");
        Assert.Equal(0.95m, new DesktopSettingsStore(location.Path).CachedExchangeRates!.Rates["EUR"]);
    }

    [Fact]
    public async Task ConcurrentConversionsShareOneFetchAndKeepProviderTimestamp()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock) { Completion = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using var source = CreateSource(handler, clock);
        using var cache = new CachedExchangeRateProvider(source, new DesktopSettingsStore(location.Path), clock);
        var conversion = new CurrencyConversionService(cache, new CurrencyOptions());
        var conversions = Enumerable.Range(0, 4).Select(_ => conversion.ConvertAsync(10m, "USD", default)).ToArray();
        Assert.Equal(1, handler.RequestCount);
        handler.Completion.SetResult();
        var results = await Task.WhenAll(conversions);
        Assert.All(results, result =>
        {
            Assert.True(result.Success);
            Assert.Equal(410m, result.CostLocal);
            Assert.Equal(clock.GetUtcNow().AddHours(-12), result.ExchangeRateUpdatedAt);
        });
        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData("http")]
    [InlineData("json")]
    [InlineData("error")]
    [InlineData("base")]
    [InlineData("missing")]
    [InlineData("zero")]
    [InlineData("timestamp")]
    [InlineData("future")]
    [InlineData("timeout")]
    public async Task FailedRefreshKeepsPreviousCacheAndReturnsStableFailure(string failure)
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        using var source = CreateSource(handler, clock);
        var settings = new DesktopSettingsStore(location.Path);
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        await cache.GetCurrentRatesAsync(default);
        var previous = File.ReadAllBytes(location.Path);
        clock.Advance(TimeSpan.FromHours(6));
        handler.Failure = failure;
        var result = await new CurrencyConversionService(cache, new CurrencyOptions()).ConvertAsync(10m, "USD", default);
        Assert.False(result.Success);
        Assert.Null(result.CostUsd);
        Assert.Contains("internet connection", result.ErrorMessage);
        Assert.DoesNotContain("private response", result.ErrorMessage);
        Assert.Equal(previous, File.ReadAllBytes(location.Path));
        handler.Failure = null;
        Assert.True((await cache.GetCurrentRatesAsync(default)).IsFresh(clock.GetUtcNow()));
    }

    [Fact]
    public async Task CancellationRejectsLateResponseAndDoesNotWriteSettings()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock) { Completion = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using var source = CreateSource(handler, clock);
        var settings = new DesktopSettingsStore(location.Path);
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        using var cancellation = new CancellationTokenSource();
        var pending = new CurrencyConversionService(cache, new CurrencyOptions()).ConvertAsync(10m, "USD", cancellation.Token);
        cancellation.Cancel();
        handler.Completion.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Null(settings.CachedExchangeRates);
        Assert.False(File.Exists(location.Path));
        handler.Completion = null;
        await cache.GetCurrentRatesAsync(default);
        Assert.True(File.Exists(location.Path));
    }

    [Fact]
    public async Task SaveFailureKeepsSessionCacheAndRetryPreservesPreferences()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        using var source = CreateSource(handler, clock);
        var files = new DesktopSettingsTests.FaultFiles();
        var settings = new DesktopSettingsStore(location.Path, files);
        settings.SaveTheme(ApplicationTheme.Dark);
        var previous = File.ReadAllBytes(location.Path);
        files.FailureStage = "commit";
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        var fetched = await cache.GetCurrentRatesAsync(default);
        Assert.True(settings.HasPendingChanges);
        Assert.True(settings.Result.IsFailure);
        Assert.Equal(previous, File.ReadAllBytes(location.Path));
        Assert.Same(fetched, await cache.GetCurrentRatesAsync(default));
        Assert.Equal(1, handler.RequestCount);
        files.FailureStage = null;
        Assert.True(settings.Retry().IsSaved);
        var restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal(fetched.RetrievedAt, restarted.CachedExchangeRates!.RetrievedAt);
        Assert.Equal(ApplicationTheme.Dark, restarted.ConfiguredTheme);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("42")]
    [InlineData("{\"BaseCurrencyCode\":\"USD\",\"Rates\":null}")]
    [InlineData("{\"RetrievedAt\":\"invalid date\"}")]
    public async Task InvalidCacheDoesNotDiscardValidPreferences(string invalidCache)
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        File.WriteAllText(location.Path, "{\"Theme\":\"Dark\",\"LocalCurrency\":\"PLN\",\"ExchangeRates\":" + invalidCache + "}");
        var settings = new DesktopSettingsStore(location.Path);
        Assert.Equal(ApplicationTheme.Dark, settings.ConfiguredTheme);
        Assert.Equal("PLN", settings.ConfiguredLocalCurrency);
        Assert.Null(settings.CachedExchangeRates);
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        using var source = CreateSource(handler, clock);
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        await cache.GetCurrentRatesAsync(default);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task ClockRollbackDoesNotExtendCacheLifetime()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        using var source = CreateSource(handler, clock);
        var settings = new DesktopSettingsStore(location.Path);
        using var cache = new CachedExchangeRateProvider(source, settings, clock);
        var fetched = await cache.GetCurrentRatesAsync(default);
        clock.Advance(TimeSpan.FromHours(1));
        settings.SaveExchangeRates(new ExchangeRates
        {
            BaseCurrencyCode = "USD", Rates = fetched.Rates,
            RetrievedAt = clock.GetUtcNow(), UpdatedAt = fetched.UpdatedAt
        });
        var earlierClock = new TestTimeProvider();
        var earlierHandler = new RateHandler(earlierClock);
        using var earlierSource = CreateSource(earlierHandler, earlierClock);
        using var earlierCache = new CachedExchangeRateProvider(earlierSource, settings, earlierClock);
        var refreshed = await earlierCache.GetCurrentRatesAsync(default);
        Assert.Equal(1, earlierHandler.RequestCount);
        Assert.Equal(earlierClock.GetUtcNow(), refreshed.RetrievedAt);
    }

    [Fact]
    public async Task EditedKitUsesOnlineRatesAndRetainsAmountsWhenExpiredRefreshFails()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var clock = new TestTimeProvider();
        var handler = new RateHandler(clock);
        var registrations = new ServiceCollection();
        registrations.AddSingleton<TimeProvider>(clock);
        registrations.AddDesktop(new DesktopStartupPaths(Path.Combine(location.Root, "appsettings.json"),
            location.Path, Path.Combine(location.Root, "kits.db")));
        registrations.AddSingleton(_ => CreateSource(handler, clock));
        registrations.AddSingleton<IUserDialogService, StubDialogService>();
        using (var services = registrations.BuildServiceProvider())
        {
            services.GetRequiredService<StashAndBenchDatabaseInitializer>().Initialize();
            var kits = services.GetRequiredService<IModelKitService>();
            var created = await kits.CreateAsync(new ModelKitSaveDto
            {
                Name = "Currency integration", OriginalCostAmount = 10m,
                OriginalCostCurrency = CurrencyCode.Usd, CostUsd = 8m, CostEur = 7m, CostLocal = 300m, LocalCurrencyCode = "UAH"
            });
            var editor = services.GetRequiredService<KitEditViewModel>();
            Assert.True(await editor.LoadForEditAsync(created.ModelKit!.Id));
            await editor.RecalculateCurrenciesCommand.ExecuteAsync(null);
            Assert.Equal(1, handler.RequestCount);
            Assert.Equal(410m, decimal.Parse(editor.CostLocalText!, CultureInfo.CurrentCulture));
            Assert.Equal(9.2m, decimal.Parse(editor.CostEurText!, CultureInfo.CurrentCulture));
            Assert.Equal(10m, decimal.Parse(editor.OriginalCostAmountText!, CultureInfo.CurrentCulture));
            Assert.Equal(clock.GetUtcNow().AddHours(-12), editor.ExchangeRateUpdatedAt);
            editor.SelectedManufacturer = editor.Manufacturers.First();
            editor.SelectedScale = editor.Scales.First();
            editor.SelectedKitKind = editor.KitKinds.First();
            await editor.SaveCommand.ExecuteAsync(null);
            var saved = await kits.GetDetailsAsync(created.ModelKit.Id);
            Assert.Equal(410m, saved!.CostLocal);
            Assert.Equal("UAH", saved.LocalCurrencyCode);
            Assert.Equal(editor.ExchangeRateUpdatedAt, saved.ExchangeRateUpdatedAt);
            var timestamp = editor.ExchangeRateUpdatedAt;
            clock.Advance(TimeSpan.FromHours(6));
            handler.Failure = "http";
            await editor.RecalculateCurrenciesCommand.ExecuteAsync(null);
            Assert.Contains("internet connection", editor.ConvertedCostValidationMessage);
            Assert.Equal(410m, decimal.Parse(editor.CostLocalText!, CultureInfo.CurrentCulture));
            Assert.Equal(timestamp, editor.ExchangeRateUpdatedAt);
        }
        SqliteConnection.ClearAllPools();
    }

    private static ExchangeRateApiProvider CreateSource(RateHandler handler, TimeProvider clock) =>
        new(new HttpClient(handler, disposeHandler: false), new CurrencyOptions(), clock);

    private sealed class RateHandler : HttpMessageHandler
    {
        private readonly TimeProvider _clock;
        public RateHandler(TimeProvider clock) => _clock = clock;
        public int RequestCount { get; private set; }
        public Uri? LastUri { get; private set; }
        public decimal EurRate { get; set; } = 0.92m;
        public string? Failure { get; set; }
        public TaskCompletionSource? Completion { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            LastUri = request.RequestUri;
            // Deliberately ignore cancellation to exercise rejection of late results.
            if (Completion is not null) await Completion.Task;
            if (Failure == "timeout") throw new TaskCanceledException("private response");
            var rates = new Dictionary<string, decimal>(MockExchangeRateProvider.KnownRates) { ["EUR"] = EurRate };
            if (Failure == "missing") rates.Remove("JPY");
            if (Failure == "zero") rates["EUR"] = 0;
            var json = Failure == "json" ? "private response" : JsonSerializer.Serialize(new
            {
                result = Failure == "error" ? "error" : "success",
                base_code = Failure == "base" ? "EUR" : "USD",
                time_last_update_unix = Failure == "timestamp" ? 0 :
                    _clock.GetUtcNow().AddHours(Failure == "future" ? 12 : -12).ToUnixTimeSeconds(),
                rates
            });
            return new HttpResponseMessage(Failure == "http" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            { Content = new StringContent(json) };
        }
    }
}
