using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Text.Json;
using StashAndBench.Application.Backup;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Tests;

[CollectionDefinition("Process environment", DisableParallelization = true)]
public sealed class ProcessEnvironmentCollection;

[Collection("Process environment")]
public sealed class OptionsRegistrationTests
{
    [Fact]
    public async Task ValidatedCurrencyIsSharedWithSettingsAndConversion()
    {
        using var files = new ConfigurationFiles();
        File.WriteAllText(files.Paths.ConfigurationPath,
            """{"Currency":{"BaseCurrencies":[" eur ","usd"],"LocalCurrency":"UAH","DefaultOriginalCurrency":"UAH"}}""");
        File.WriteAllText(files.Paths.SettingsPath, """{"LocalCurrency":"PLN"}""");
        var clock = new TestTimeProvider(3);
        var registrations = new ServiceCollection();
        registrations.AddSingleton<TimeProvider>(clock);
        registrations.AddDesktop(files.Paths);
        registrations.AddSingleton<IExchangeRateProvider, MockExchangeRateProvider>();
        using var services = registrations.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        var options = services.GetRequiredService<CurrencyOptions>();
        Assert.Same(options, services.GetRequiredService<IOptions<CurrencyOptions>>().Value);
        Assert.Same(services.GetRequiredService<DatabaseBackupOptions>(), services.GetRequiredService<IOptions<DatabaseBackupOptions>>().Value);
        Assert.Same(services.GetRequiredService<ConsumablePhotoOptions>(), services.GetRequiredService<IOptions<ConsumablePhotoOptions>>().Value);
        Assert.Equal(new[] { "EUR", "USD" }, options.BaseCurrencies);
        Assert.Equal("PLN", options.LocalCurrency);
        Assert.Equal("PLN", options.DefaultOriginalCurrency);
        var conversion = services.GetRequiredService<ICurrencyConversionService>();
        var first = await conversion.ConvertAsync(10, "USD", default);
        Assert.True(first.Success);
        Assert.Equal(39.5m, first.CostLocal);
        Assert.Equal(clock.GetUtcNow(), first.ExchangeRateUpdatedAt);

        Assert.True(services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency("UAH").IsSaved);
        clock.Advance(TimeSpan.FromHours(2));
        var second = await conversion.ConvertAsync(10, "USD", default);
        Assert.Equal("UAH", options.LocalCurrency);
        Assert.Equal("UAH", second.LocalCurrencyCode);
        Assert.Equal(410m, second.CostLocal);
        Assert.Equal(clock.GetUtcNow(), second.ExchangeRateUpdatedAt);
        Assert.Equal("PLN", first.LocalCurrencyCode);
        Assert.Equal(39.5m, first.CostLocal);
        // Resolving and validating options must not create a database directory.
        Assert.False(Directory.Exists(Path.GetDirectoryName(files.Paths.DatabasePath)));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"currency":{"LocalCurrency":"CHF"},"Currency":{"LocalCurrency":123},"Backup":{"FallbackBackupFolder":false,"UseOneDriveWhenAvailable":false}}""")]
    public async Task MissingAndIgnoredValuesKeepExistingDefaults(string configuration)
    {
        using var files = new ConfigurationFiles();
        File.WriteAllText(files.Paths.ConfigurationPath, configuration);
        var registrations = new ServiceCollection();
        registrations.AddDesktop(files.Paths);
        using var services = registrations.BuildServiceProvider();
        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);
        Assert.Equal("UAH", services.GetRequiredService<CurrencyOptions>().LocalCurrency);
        Assert.Equal(new[] { "USD", "EUR" }, services.GetRequiredService<CurrencyOptions>().BaseCurrencies);
        Assert.True(services.GetRequiredService<DatabaseBackupOptions>().UseOneDriveWhenAvailable);
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDataRoot = string.IsNullOrWhiteSpace(localData) ? AppContext.BaseDirectory : localData;
        Assert.Equal(Path.Combine(appDataRoot, "StashAndBench", "Backups"),
            services.GetRequiredService<DatabaseBackupOptions>().FallbackBackupFolder);
        Assert.Equal(1920, services.GetRequiredService<ConsumablePhotoOptions>().MaximumStoredImageDimension);
    }

    [Fact]
    public void BackupLocation_PrefersBrandedOneDriveFolder_ThenUsesConfiguredFallback()
    {
        using var files = new ConfigurationFiles();
        var oneDrive = Directory.CreateDirectory(Path.Combine(files.Root, "OneDrive")).FullName;
        var fallback = Path.Combine(files.Root, "Custom backups");
        File.WriteAllText(files.Paths.ConfigurationPath,
            JsonSerializer.Serialize(new { Backup = new { FallbackBackupFolder = fallback } }));
        var registrations = new ServiceCollection();
        registrations.AddDesktop(files.Paths);
        using var services = registrations.BuildServiceProvider();
        var provider = services.GetRequiredService<IDatabaseBackupLocationProvider>();

        var previousOneDrive = Environment.GetEnvironmentVariable("OneDrive");
        try
        {
            Environment.SetEnvironmentVariable("OneDrive", oneDrive);
            Assert.Equal(Path.Combine(oneDrive, "StashAndBench", "Backups"), provider.GetLocations().BackupDestinationPath);

            Environment.SetEnvironmentVariable("OneDrive", Path.Combine(oneDrive, "Missing"));
            Assert.Equal(fallback, provider.GetLocations().BackupDestinationPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OneDrive", previousOneDrive);
        }
    }

    [Theory]
    [InlineData("""{"Currency":{"BaseCurrencies":[]}}""")]
    [InlineData("""{"Currency":{"BaseCurrencies":["USD"]}}""")]
    [InlineData("""{"Currency":{"LocalCurrency":"CHF"}}""")]
    [InlineData("""{"Currency":{"DefaultOriginalCurrency":"CHF"}}""")]
    [InlineData("""{"Currency":{"ExchangeRateApiBaseUrl":"http://example.com/v6/"}}""")]
    [InlineData("""{"Currency":{"ExchangeRateApiBaseUrl":"https://example.com/v6/?key=value"}}""")]
    [InlineData("""{"ConsumablePhotos":{"MaximumStoredImageDimension":100}}""")]
    [InlineData("""{"ConsumablePhotos":{"MaximumThumbnailSizeBytes":6000000}}""")]
    [InlineData("""{"ConsumablePhotos":{"MaximumSourcePixelCount":0}}""")]
    public void StartupRejectsInvalidOptionsBeforeCreatingDatabaseDirectory(string configuration)
    {
        using var files = new ConfigurationFiles();
        File.WriteAllText(files.Paths.ConfigurationPath, configuration);
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), Path.Combine(files.Root, "Logs"));
        var shellStarted = false;
        var result = DesktopStartup.Start(diagnostics, files.Paths, _ => shellStarted = true);
        Assert.Null(result.Services);
        Assert.Equal(StartupStage.Configuration, result.Failure?.Stage);
        Assert.False(shellStarted);
        Assert.False(Directory.Exists(Path.GetDirectoryName(files.Paths.DatabasePath)));
    }

    private sealed class ConfigurationFiles : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "StashAndBench.OptionsTests", Guid.NewGuid().ToString("N"));
        public DesktopStartupPaths Paths { get; }

        public ConfigurationFiles()
        {
            Directory.CreateDirectory(Root);
            Paths = new(Path.Combine(Root, "appsettings.json"), Path.Combine(Root, "settings.json"), Path.Combine(Root, "Database", "test.db"));
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
