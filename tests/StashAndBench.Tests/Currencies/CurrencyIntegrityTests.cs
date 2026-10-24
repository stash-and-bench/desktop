using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Export;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;
using StashAndBench.Infrastructure;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests.Currencies;

public sealed class CurrencyIntegrityTests
{
    [Fact]
    public async Task ControlledRateTimestampSurvivesPersistenceAndUnrelatedEdits()
    {
        using var environment = new CurrencyEnvironment();
        await using var services = environment.Open();
        await CreateRecordsAsync(services, "UAH");
        var editors = await LoadEditorsAsync(services, "UAH");
        var createdAt = environment.Clock.GetUtcNow();
        environment.Clock.Advance(TimeSpan.FromHours(1));
        var calculatedAt = environment.Clock.GetUtcNow();
        await editors.Kit.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Tool.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Consumable.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Maintenance.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await SaveAsync(editors);
        environment.Clock.Advance(TimeSpan.FromHours(1));
        await EditAsync(services, "UAH", "PLN");
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal(calculatedAt, db.ModelKits.Single().ExchangeRateUpdatedAt);
        Assert.Equal(calculatedAt, db.Tools.Single().ExchangeRateUpdatedAt);
        Assert.Equal(calculatedAt, db.Consumables.Single().ExchangeRateUpdatedAt);
        Assert.Equal(calculatedAt, db.ToolMaintenanceRecords.Single().ExchangeRateUpdatedAt);
        Assert.Equal(createdAt, db.ModelKits.Single().CreatedAt);
        Assert.Equal(createdAt, db.Tools.Single().CreatedAt);
        Assert.Equal(environment.Clock.GetUtcNow(), db.ModelKits.Single().UpdatedAt);
        Assert.Equal(environment.Clock.GetUtcNow(), db.Tools.Single().UpdatedAt);
        Assert.Equal(410m, db.ModelKits.Single().CostLocal);
        Assert.Equal("UAH", db.ModelKits.Single().LocalCurrencyCode);
        Assert.Equal(410m, db.Consumables.Single().CostLocal);
        Assert.Equal("UAH", db.Consumables.Single().LocalCurrencyCode);
    }

    [Fact]
    public async Task FailedPreferenceSaveAndRetry_PreserveHistoricalValuationsAndEditorPairs()
    {
        using var environment = new CurrencyEnvironment();
        var files = new DesktopSettingsTests.FaultFiles();
        await using (var services = environment.Open(files))
        {
            var currency = services.GetRequiredService<ILocalCurrencySettingsService>();
            Assert.True(currency.ApplyLocalCurrency("UAH").IsSaved);
            await CreateRecordsAsync(services, "UAH");
            await CreateRecordsAsync(services, "PLN");
            Assert.True(currency.ApplyLocalCurrency("UAH").IsSaved);
            var editors = await LoadEditorsAsync(services, "UAH");
            files.FailureStage = "commit";
            Assert.False(currency.ApplyLocalCurrency("PLN").IsSaved);
            AssertEditorPair(editors, "UAH");
            await SaveAsync(editors);
            await AssertDisplaysAndExportsAsync(services);
            await using (var restarted = environment.Open())
            {
                Assert.Equal("UAH", restarted.GetRequiredService<CurrencyOptions>().LocalCurrency);
                await AssertDisplaysAndExportsAsync(restarted);
            }
            files.FailureStage = null;
            Assert.True(services.GetRequiredService<DesktopSettingsStore>().Retry().IsSaved);
            AssertEditorPair(editors, "UAH");
            await SaveAsync(editors);
            await AssertDisplaysAndExportsAsync(services);
        }
        await using var savedRestart = environment.Open();
        Assert.Equal("PLN", savedRestart.GetRequiredService<CurrencyOptions>().LocalCurrency);
        await AssertDisplaysAndExportsAsync(savedRestart);
    }

    [Fact]
    public async Task HistoricalAmounts_SurviveSwitchingRestartEditingAndExport()
    {
        using var environment = new CurrencyEnvironment();
        await using (var services = environment.Open())
        {
            await CreateRecordsAsync(services, "UAH");
            await CreateRecordsAsync(services, "PLN");
            foreach (var preference in new[] { "UAH", "PLN" })
            {
                services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency(preference);
                await AssertDisplaysAndExportsAsync(services);
            }
            await EditAsync(services, "UAH", "PLN");
            await EditAsync(services, "PLN", "UAH");
            await AssertDisplaysAndExportsAsync(services);
        }
        // Recreate persisted options, services, contexts, and the startup
        // initializer with isolated database and settings files.
        await using var restarted = environment.Open();
        Assert.Equal("UAH", restarted.GetRequiredService<CurrencyOptions>().LocalCurrency);
        await AssertDisplaysAndExportsAsync(restarted);
        await EditAsync(restarted, "UAH", "PLN");
        await EditAsync(restarted, "PLN", "UAH");
        await AssertDisplaysAndExportsAsync(restarted);
    }

    [Theory]
    [InlineData("UAH", "PLN")]
    [InlineData("PLN", "UAH")]
    public async Task ExplicitRecalculation_ReplacesPairAndPreservesPurchase(string savedCode, string preference)
    {
        using var environment = new CurrencyEnvironment();
        await using var services = environment.Open();
        await CreateRecordsAsync(services, savedCode);
        var editors = await LoadEditorsAsync(services, savedCode);
        services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency(preference);
        await editors.Kit.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Tool.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Consumable.RecalculateCurrenciesCommand.ExecuteAsync(null);
        await editors.Maintenance.RecalculateCurrenciesCommand.ExecuteAsync(null);
        AssertEditorPair(editors, preference);
        await SaveAsync(editors);
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        AssertPurchase(db.ModelKits.Single().OriginalCostAmount, db.ModelKits.Single().OriginalCostCurrency, savedCode);
        AssertPurchase(db.Tools.Single().OriginalCostAmount, db.Tools.Single().OriginalCostCurrency, savedCode);
        AssertPurchase(db.Consumables.Single().OriginalCostAmount, db.Consumables.Single().OriginalCostCurrency, savedCode);
        AssertPurchase(db.ToolMaintenanceRecords.Single().OriginalCostAmount, db.ToolMaintenanceRecords.Single().OriginalCostCurrency, savedCode);
        Assert.Equal(preference, db.ModelKits.Single().LocalCurrencyCode);
        Assert.Equal(preference, db.Tools.Single().LocalCurrencyCode);
        Assert.Equal(preference, db.Consumables.Single().LocalCurrencyCode);
        Assert.Equal(preference, db.ToolMaintenanceRecords.Single().LocalCurrencyCode);
        Assert.Equal(Amount(preference), db.ModelKits.Single().CostLocal);
        Assert.Equal(Amount(preference), db.Tools.Single().CostLocal);
        Assert.Equal(Amount(preference), db.Consumables.Single().CostLocal);
        Assert.Equal(Amount(preference), db.ToolMaintenanceRecords.Single().CostLocal);
    }

    [Fact]
    public async Task Saves_RejectMissingLocalCodeIncludingZeroAmounts()
    {
        using var environment = new CurrencyEnvironment();
        await using var services = environment.Open();
        await CreateRecordsAsync(services, "UAH");
        var workshop = services.GetRequiredService<IWorkshopService>();
        var tool = Assert.Single(await workshop.ListToolsAsync());
        var consumable = Assert.Single(await workshop.ListConsumablesAsync());
        var maintenance = Assert.Single(await workshop.ListMaintenanceRecordsAsync(tool.Id));
        foreach (var amount in new[] { 0m, 10m })
        {
            var kit = await services.GetRequiredService<IModelKitService>().CreateAsync(new ModelKitSaveDto { Name = "Missing code", CostLocal = amount });
            Assert.Contains(kit.Validation.Errors, error => error.Field == "LocalCurrencyCode");
            tool.CostLocal = consumable.CostLocal = maintenance.CostLocal = amount;
            tool.LocalCurrencyCode = consumable.LocalCurrencyCode = maintenance.LocalCurrencyCode = null;
            Assert.Contains((await workshop.UpdateToolAsync(tool.Id, tool)).Validation.Errors, error => error.Field == "LocalCurrencyCode");
            Assert.Contains((await workshop.UpdateConsumableAsync(consumable.Id, consumable)).Validation.Errors, error => error.Field == "LocalCurrencyCode");
            Assert.Contains((await workshop.UpdateMaintenanceRecordAsync(maintenance.Id, maintenance)).Validation.Errors, error => error.Field == "LocalCurrencyCode");
        }
    }

    [Fact]
    public async Task FixedRates_RejectUnknownSourceAndTargetAndAcceptHistoricalSource()
    {
        var options = new CurrencyOptions { LocalCurrency = "PLN" };
        var provider = new MockExchangeRateProvider(options, new TestTimeProvider());
        var conversion = new CurrencyConversionService(provider, options);
        var result = await conversion.ConvertAsync(410m, "UAH", default);
        Assert.True(result.Success);
        Assert.Equal(10m, result.CostUsd);
        Assert.Equal(9.2m, result.CostEur);
        Assert.Equal(39.5m, result.CostLocal);
        Assert.Equal("PLN", result.LocalCurrencyCode);
        Assert.False((await conversion.ConvertAsync(10m, "CHF", default)).Success);
        options.LocalCurrency = "CHF";
        Assert.DoesNotContain("CHF", (await provider.GetCurrentRatesAsync(default)).Rates.Keys);
        var unsupported = await conversion.ConvertAsync(10m, "USD", default);
        Assert.False(unsupported.Success);
        Assert.Null(unsupported.CostLocal);
        Assert.Contains("CHF", unsupported.ErrorMessage);
        Assert.Throws<ArgumentException>(() => DesktopCurrencyConfiguration.ApplyLocalCurrency(new CurrencyOptions(), "CHF"));
    }

    [Fact]
    public async Task Conversion_KeepsTargetWhenPreferenceChangesWhileAwaitingRates()
    {
        var options = new CurrencyOptions();
        var provider = new DelayedRates();
        var pending = new CurrencyConversionService(provider, options).ConvertAsync(10m, "USD", default);
        options.LocalCurrency = "PLN";
        provider.Complete();
        var result = await pending;
        Assert.True(result.Success);
        Assert.Equal(410m, result.CostLocal);
        Assert.Equal("UAH", result.LocalCurrencyCode);
    }

    private static decimal Amount(string code) => code == "UAH" ? 410m : 39.5m;
    [Fact]
    public async Task PopulatedDrafts_KeepCurrenciesAndPrecisionAcrossPreferenceChangesAndEdits()
    {
        using var environment = new CurrencyEnvironment();
        await using var services = environment.Open();
        await CreateRecordsAsync(services, "UAH");
        var editors = await LoadEditorsAsync(services, "UAH");
        await editors.Kit.StartNewAsync();
        await editors.Tool.StartNewAsync();
        await editors.Consumable.StartNewAsync();
        Assert.True(await editors.Maintenance.StartNewAsync(1));
        var precise = 123.12345678901234567890123456m;
        var text = precise.ToString(CultureInfo.CurrentCulture);
        editors.Kit.OriginalCostAmountText = editors.Tool.OriginalCostAmountText = editors.Consumable.OriginalCostAmountText = editors.Maintenance.OriginalCostAmountText = text;
        editors.Kit.CostLocalText = editors.Tool.CostLocalText = editors.Consumable.CostLocalText = editors.Maintenance.CostLocalText = text;
        services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency("PLN");
        Assert.Equal("UAH", editors.Kit.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal("UAH", editors.Tool.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal("UAH", editors.Consumable.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal("UAH", editors.Maintenance.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal("Cost UAH", editors.Kit.LocalCurrencyCostLabel);
        Assert.Equal("Cost UAH", editors.Tool.LocalCurrencyCostLabel);
        Assert.Equal("Cost UAH", editors.Consumable.LocalCurrencyCostLabel);
        Assert.Equal("Cost UAH", editors.Maintenance.LocalCurrencyCostLabel);
        // Save to existing records, then reopen and save an unrelated edit.
        editors = await LoadEditorsAsync(services, "UAH");
        editors.Kit.OriginalCostAmountText = editors.Tool.OriginalCostAmountText = editors.Consumable.OriginalCostAmountText = editors.Maintenance.OriginalCostAmountText = text;
        editors.Kit.CostLocalText = editors.Tool.CostLocalText = editors.Consumable.CostLocalText = editors.Maintenance.CostLocalText = text;
        await SaveAsync(editors);
        editors = await LoadEditorsAsync(services, "UAH");
        await SaveAsync(editors);
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal(precise, db.ModelKits.Single().OriginalCostAmount);
        Assert.Equal(precise, db.Tools.Single().OriginalCostAmount);
        Assert.Equal(precise, db.Consumables.Single().OriginalCostAmount);
        Assert.Equal(precise, db.ToolMaintenanceRecords.Single().OriginalCostAmount);
        Assert.Equal(precise, db.ModelKits.Single().CostLocal);
        Assert.Equal(precise, db.Tools.Single().CostLocal);
        Assert.Equal(precise, db.Consumables.Single().CostLocal);
        Assert.Equal(precise, db.ToolMaintenanceRecords.Single().CostLocal);
    }

    private static void AssertPurchase(decimal? amount, CurrencyCode? currency, string code)
    {
        Assert.Equal(Amount(code), amount);
        Assert.Equal(code, currency?.Value);
    }

    private static async Task CreateRecordsAsync(ServiceProvider services, string code)
    {
        services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency(code);
        var lookups = services.GetRequiredService<IKitLookupService>();
        var workshopLookups = services.GetRequiredService<IWorkshopLookupService>();
        var kit = await services.GetRequiredService<IModelKitService>().CreateAsync(new ModelKitSaveDto
        {
            Name = code, ManufacturerId = (await lookups.ListManufacturersAsync()).First().Id,
            ScaleId = (await lookups.ListScalesAsync()).First().Id, KitKindId = (await lookups.ListKitKindsAsync()).First().Id,
            OriginalCostAmount = Amount(code), OriginalCostCurrency = CurrencyCode.Parse(code),
            CostUsd = 10m, CostEur = 9.2m, CostLocal = Amount(code), LocalCurrencyCode = code
        });
        Assert.True(kit.Succeeded);
        var workshop = services.GetRequiredService<IWorkshopService>();
        var tool = await workshop.CreateToolAsync(new Tool
        {
            Name = code, ToolCategoryId = (await workshopLookups.ListAsync(WorkshopLookupType.ToolCategory)).First().Id, Quantity = 1,
            OriginalCostAmount = Amount(code), OriginalCostCurrency = CurrencyCode.Parse(code),
            CostUsd = 10m, CostEur = 9.2m, CostLocal = Amount(code), LocalCurrencyCode = code
        });
        Assert.True(tool.IsSuccess);
        Assert.True((await workshop.CreateConsumableAsync(new Consumable
        {
            Name = code, ConsumableCategoryId = (await workshopLookups.ListAsync(WorkshopLookupType.ConsumableCategory)).First().Id,
            TrackingMode = ConsumableTrackingMode.NotTracked, OriginalCostAmount = Amount(code), OriginalCostCurrency = CurrencyCode.Parse(code),
            CostUsd = 10m, CostEur = 9.2m, CostLocal = Amount(code), LocalCurrencyCode = code
        })).IsSuccess);
        Assert.True((await workshop.CreateMaintenanceRecordAsync(new ToolMaintenanceRecord
        {
            ToolId = tool.Value!.Id, MaintenanceDate = new DateOnly(2026, 10, 1), Description = code,
            OriginalCostAmount = Amount(code), OriginalCostCurrency = CurrencyCode.Parse(code),
            CostUsd = 10m, CostEur = 9.2m, CostLocal = Amount(code), LocalCurrencyCode = code
        })).IsSuccess);
    }

    private sealed record Editors(KitEditViewModel Kit, ToolEditViewModel Tool, ConsumableEditViewModel Consumable, MaintenanceEditViewModel Maintenance);
    private static async Task<Editors> LoadEditorsAsync(ServiceProvider services, string code)
    {
        var options = services.GetRequiredService<CurrencyOptions>();
        var settings = services.GetRequiredService<ILocalCurrencySettingsService>();
        var conversion = services.GetRequiredService<ICurrencyConversionService>();
        var workshop = services.GetRequiredService<IWorkshopService>();
        var kits = services.GetRequiredService<IModelKitService>();
        var lookups = services.GetRequiredService<IKitLookupService>();
        var workshopLookups = services.GetRequiredService<IWorkshopLookupService>();
        var dialogs = new StubDialogService();
        var editors = new Editors(new(kits, lookups, dialogs, conversion, options, settings),
            new(workshop, lookups, workshopLookups, dialogs, conversion, options, settings),
            new(workshop, lookups, workshopLookups, dialogs, conversion, options, settings),
            new(workshop, dialogs, conversion, options, settings, new TestTimeProvider()));
        var tool = (await workshop.ListToolsAsync()).Single(item => item.Name == code);
        await editors.Kit.LoadForEditAsync((await kits.ListAsync()).Single(item => item.Name == code).Id);
        await editors.Tool.LoadForEditAsync(tool.Id);
        Assert.True(await editors.Consumable.LoadForEditAsync((await workshop.ListConsumablesAsync()).Single(item => item.Name == code).Id));
        Assert.True(await editors.Maintenance.LoadForEditAsync(Assert.Single(await workshop.ListMaintenanceRecordsAsync(tool.Id)).Id));
        return editors;
    }

    private static void AssertEditorPair(Editors editors, string code)
    {
        var expected = Amount(code).ToString("0.00", CultureInfo.CurrentCulture);
        Assert.Equal(expected, editors.Kit.CostLocalText);
        Assert.Equal(expected, editors.Tool.CostLocalText);
        Assert.Equal(expected, editors.Consumable.CostLocalText);
        Assert.Equal(expected, editors.Maintenance.CostLocalText);
        Assert.Equal($"Cost {code}", editors.Kit.LocalCurrencyCostLabel);
        Assert.Equal($"Cost {code}", editors.Tool.LocalCurrencyCostLabel);
        Assert.Equal($"Cost {code}", editors.Consumable.LocalCurrencyCostLabel);
        Assert.Equal($"Cost {code}", editors.Maintenance.LocalCurrencyCostLabel);
    }

    private static async Task EditAsync(ServiceProvider services, string code, string preference)
    {
        var editors = await LoadEditorsAsync(services, code);
        services.GetRequiredService<ILocalCurrencySettingsService>().ApplyLocalCurrency(preference);
        AssertEditorPair(editors, code);
        Assert.Equal(code, editors.Kit.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal(code, editors.Tool.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal(code, editors.Consumable.SelectedOriginalCostCurrency?.Currency.Value);
        Assert.Equal(code, editors.Maintenance.SelectedOriginalCostCurrency?.Currency.Value);
        editors.Kit.Notes = editors.Tool.Notes = editors.Consumable.Notes = editors.Maintenance.Notes = "Unrelated edit";
        await SaveAsync(editors);
    }

    private static async Task SaveAsync(Editors editors)
    {
        await editors.Kit.SaveCommand.ExecuteAsync(null);
        await editors.Tool.SaveCommand.ExecuteAsync(null);
        await editors.Consumable.SaveCommand.ExecuteAsync(null);
        await editors.Maintenance.SaveCommand.ExecuteAsync(null);
        Assert.Null(editors.Kit.FormValidationMessage);
        Assert.Null(editors.Tool.FormValidationMessage);
        Assert.Null(editors.Consumable.FormValidationMessage);
        Assert.Null(editors.Maintenance.FormValidationMessage);
        Assert.Equal("Tool saved", editors.Tool.StatusText);
        Assert.Equal("Consumable saved", editors.Consumable.StatusText);
    }

    private static async Task AssertDisplaysAndExportsAsync(ServiceProvider services)
    {
        var options = services.GetRequiredService<CurrencyOptions>();
        var kits = services.GetRequiredService<IModelKitService>();
        var workshop = services.GetRequiredService<IWorkshopService>();
        foreach (var kit in await kits.ListAsync())
        {
            var code = kit.Name;
            Assert.Equal(Amount(code), kit.CostLocal);
            Assert.Equal(code, kit.LocalCurrencyCode);
            AssertPurchase(kit.OriginalCostAmount, kit.OriginalCostCurrency, code);
            Assert.Contains(code, new KitListItemViewModel(kit).CostLocalText);
            Assert.Equal(code, new KitDetailsSummaryViewModel((await kits.GetDetailsAsync(kit.Id))!, options).LocalCurrencyLabel);
            var tool = (await workshop.ListToolsAsync()).Single(item => item.Name == code);
            var consumable = (await workshop.ListConsumablesAsync()).Single(item => item.Name == code);
            var maintenance = Assert.Single(await workshop.ListMaintenanceRecordsAsync(tool.Id));
            Assert.Equal(Amount(code), tool.CostLocal);
            Assert.Equal(Amount(code), consumable.CostLocal);
            Assert.Equal(Amount(code), maintenance.CostLocal);
            Assert.Equal(code, tool.LocalCurrencyCode);
            Assert.Equal(code, consumable.LocalCurrencyCode);
            Assert.Equal(code, maintenance.LocalCurrencyCode);
            AssertPurchase(tool.OriginalCostAmount, tool.OriginalCostCurrency, code);
            AssertPurchase(consumable.OriginalCostAmount, consumable.OriginalCostCurrency, code);
            AssertPurchase(maintenance.OriginalCostAmount, maintenance.OriginalCostCurrency, code);
            Assert.Equal(code, new ToolDetailsSummaryViewModel((await workshop.GetToolDetailsAsync(tool.Id))!, options).LocalCurrencyLabel);
            using var details = new ConsumableDetailsSummaryViewModel((await workshop.GetConsumableDetailsAsync(consumable.Id))!, options);
            Assert.Equal(code, details.LocalCurrencyLabel);
        }
        var summary = new SummaryViewModel(services.GetRequiredService<IModelKitSummaryService>(),
            services.GetRequiredService<IWorkshopReportingService>(), new StubDialogService(), new TestTimeProvider());
        await summary.InitializeAsync();
        Assert.Equal(2, summary.LocalCostTotals.Count);
        foreach (var code in new[] { "UAH", "PLN" })
            Assert.Equal(Amount(code).ToString("N2", CultureInfo.CurrentCulture), summary.LocalCostTotals.Single(total => total.CurrencyCode == code).AmountText);

        using var csvStream = new MemoryStream(await services.GetRequiredService<IModelKitCsvExporter>().ExportAsync(default));
        using var csv = new CsvReader(new StreamReader(csvStream), CultureInfo.InvariantCulture);
        csv.Read(); csv.ReadHeader();
        using var excelStream = new MemoryStream(await services.GetRequiredService<IModelKitExcelExporter>().ExportAsync(default));
        using var workbook = new XLWorkbook(excelStream);
        var sheet = workbook.Worksheet("Model Kits");
        Assert.Equal(csv.HeaderRecord, sheet.Row(1).CellsUsed().Select(cell => cell.GetString()).ToArray());
        Assert.Equal("Cost Local", csv.HeaderRecord![12]);
        Assert.Equal("Local Currency Code", csv.HeaderRecord[13]);
        var row = 2;
        while (csv.Read())
        {
            var code = csv.GetField("Name")!;
            Assert.Equal(code, csv.GetField("Local Currency Code"));
            Assert.Equal(Amount(code), csv.GetField<decimal>("Cost Local"));
            Assert.Equal(code, csv.GetField("Original Cost Currency"));
            Assert.Equal(Amount(code), csv.GetField<decimal>("Original Cost Amount"));
            Assert.Equal(Amount(code), sheet.Cell(row, 13).GetValue<decimal>());
            Assert.Equal(code, sheet.Cell(row++, 14).GetString());
        }
        Assert.Equal(4, row);
        foreach (var name in new[] { "Tools", "Tool Maintenance", "Consumables" })
        {
            var data = workbook.Worksheet(name);
            var column = data.Row(1).CellsUsed().Single(cell => cell.GetString() == "Cost Local").Address.ColumnNumber;
            foreach (var dataRow in data.RowsUsed().Skip(1))
            {
                var code = dataRow.Cell(column + 1).GetString();
                Assert.Contains(code, new[] { "UAH", "PLN" });
                Assert.Equal(Amount(code), dataRow.Cell(column).GetValue<decimal>());
            }
        }
    }

    private sealed class DelayedRates : IExchangeRateProvider
    {
        private readonly TaskCompletionSource<ExchangeRates> _completion = new();
        public Task<ExchangeRates> GetCurrentRatesAsync(CancellationToken cancellationToken) => _completion.Task;
        public void Complete() => _completion.SetResult(new ExchangeRates { BaseCurrencyCode = "USD", Rates = MockExchangeRateProvider.KnownRates });
    }

    private sealed class CurrencyEnvironment : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "StashAndBench.CurrencyTests", Guid.NewGuid().ToString("N"));
        public TestTimeProvider Clock { get; } = new();
        public ServiceProvider Open(DesktopSettingsFileOperations? files = null)
        {
            Directory.CreateDirectory(_root);
            var path = Path.Combine(_root, "desktop-settings.json");
            var settings = new DesktopSettingsStore(path, files ?? new DesktopSettingsFileOperations());
            var options = DesktopCurrencyConfiguration.Load(settings);
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton(options);
            services.AddSingleton(settings);
            services.AddSingleton<ILocalCurrencySettingsService>(new LocalCurrencySettingsService(options, settings));
            services.AddApplication();
            services.AddSingleton<IExchangeRateProvider, MockExchangeRateProvider>();
            services.AddInfrastructure(Path.Combine(_root, "currency.db"));
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
            provider.GetRequiredService<StashAndBenchDatabaseInitializer>().Initialize();
            return provider;
        }
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
    }
}
