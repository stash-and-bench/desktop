using System.Reflection;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Application.Backup;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests;

public sealed class EditorLifecycleTests
{
    [Theory]
    [InlineData(LookupType.Manufacturer)]
    [InlineData(LookupType.Seller)]
    [InlineData(LookupType.Scale)]
    [InlineData(LookupType.KitKind)]
    public async Task LookupMutations_RefreshInitializedConsumers_AndPreserveAssignedInactiveValues(LookupType type)
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        int assignedId;
        using (var db = services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContext())
        {
            var manufacturer = db.Manufacturers.First();
            var seller = new Seller { Name = "Assigned seller" };
            db.Sellers.Add(seller);
            db.SaveChanges();
            db.ModelKits.Single().SellerId = seller.Id;
            db.Tools.Single().ManufacturerId = manufacturer.Id;
            db.Tools.Single().SellerId = seller.Id;
            db.Consumables.Single().ManufacturerId = manufacturer.Id;
            db.Consumables.Single().SellerId = seller.Id;
            db.SaveChanges();
            assignedId = type switch
            {
                LookupType.Manufacturer => manufacturer.Id,
                LookupType.Seller => seller.Id,
                LookupType.Scale => db.ModelKits.Single().ScaleId!.Value,
                _ => db.ModelKits.Single().KitKindId!.Value
            };
        }
        _ = services.GetRequiredService<NavigationViewModel>();
        var kits = services.GetRequiredService<KitsListViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        var consumables = services.GetRequiredService<ConsumablesListViewModel>();
        await Task.WhenAll(kits.InitializeAsync(), tools.InitializeAsync(), consumables.InitializeAsync());
        var kitEditor = (KitEditViewModel)await fixture.LoadAsync("Kit");
        var toolEditor = (ToolEditViewModel)await fixture.LoadAsync("Tool");
        var consumableEditor = (ConsumableEditViewModel)await fixture.LoadAsync("Consumable");
        kitEditor.Notes = "Unsaved kit draft";
        toolEditor.Notes = "Unsaved tool draft";
        consumableEditor.Notes = "Unsaved consumable draft";
        switch (type)
        {
            case LookupType.Manufacturer:
                kits.SelectedManufacturerFilter = kits.Manufacturers.Single(value => value.Id == assignedId);
                tools.SelectedManufacturerFilter = tools.Manufacturers.Single(value => value.Id == assignedId);
                consumables.SelectedManufacturerFilter = consumables.Manufacturers.Single(value => value.Id == assignedId);
                break;
            case LookupType.Seller: kits.SelectedSellerFilter = kits.Sellers.Single(value => value.Id == assignedId); break;
            case LookupType.Scale: kits.SelectedScaleFilter = kits.Scales.Single(value => value.Id == assignedId); break;
            case LookupType.KitKind: kits.SelectedKitKindFilter = kits.KitKinds.Single(value => value.Id == assignedId); break;
        }

        var lookups = services.GetRequiredService<LookupsViewModel>();
        lookups.SelectedLookupType = lookups.LookupTypes.Single(option => option.LookupType == type);
        await lookups.InitializeAsync();
        lookups.SelectedLookupValue = lookups.LookupValues.Single(value => value.Id == assignedId);
        lookups.EditName = "Renamed reference";
        await lookups.SaveSelectedCommand.ExecuteAsync(null);
        AssertConsumers("Renamed reference", true);
        fixture.Dialogs.Confirm = true;
        await lookups.DeactivateSelectedCommand.ExecuteAsync(null);
        AssertConsumers("Renamed reference", false);
        Assert.Contains("Inactive", lookups.SelectionStatusText);
        await lookups.ReactivateSelectedCommand.ExecuteAsync(null);
        AssertConsumers("Renamed reference", true);
        lookups.NewName = "Created reference";
        await lookups.AddCommand.ExecuteAsync(null);
        Assert.All(FilterCollections(), values => Assert.Contains(values, value => value.Name == "Created reference"));
        Assert.All(EditorCollections(), values => Assert.Contains(values, value => value.Name == "Created reference"));
        Assert.Equal("Unsaved kit draft", kitEditor.Notes);
        Assert.Equal("Unsaved tool draft", toolEditor.Notes);
        Assert.Equal("Unsaved consumable draft", consumableEditor.Notes);
        Assert.True(kitEditor.IsDirty);
        Assert.Empty(fixture.Dialogs.Errors);

        // Inactive values survive only as assignments, never as new-draft defaults.
        lookups.SelectedLookupValue = lookups.LookupValues.Single(value => value.Id == assignedId);
        await lookups.DeactivateSelectedCommand.ExecuteAsync(null);
        await kitEditor.StartNewAsync();
        await toolEditor.StartNewAsync();
        await consumableEditor.StartNewAsync();
        Assert.All(EditorCollections(), values => Assert.DoesNotContain(values, value => value.Id == assignedId));

        IEnumerable<IEnumerable<LookupItemDto>> FilterCollections() => type switch
        {
            LookupType.Manufacturer => [kits.Manufacturers, tools.Manufacturers, consumables.Manufacturers],
            LookupType.Seller => [kits.Sellers],
            LookupType.Scale => [kits.Scales],
            _ => [kits.KitKinds]
        };
        IEnumerable<IEnumerable<LookupItemDto>> EditorCollections() => type switch
        {
            LookupType.Manufacturer => [kitEditor.Manufacturers, toolEditor.Manufacturers, consumableEditor.Manufacturers],
            LookupType.Seller => [kitEditor.Sellers, toolEditor.Sellers, consumableEditor.Sellers],
            LookupType.Scale => [kitEditor.Scales],
            _ => [kitEditor.KitKinds]
        };
        void AssertConsumers(string name, bool active)
        {
            var selected = type switch
            {
                LookupType.Manufacturer => new[] { kits.SelectedManufacturerFilter, tools.SelectedManufacturerFilter,
                    consumables.SelectedManufacturerFilter, kitEditor.SelectedManufacturer, toolEditor.SelectedManufacturer,
                    consumableEditor.SelectedManufacturer },
                LookupType.Seller => [kits.SelectedSellerFilter, kitEditor.SelectedSeller, toolEditor.SelectedSeller, consumableEditor.SelectedSeller],
                LookupType.Scale => [kits.SelectedScaleFilter, kitEditor.SelectedScale],
                _ => [kits.SelectedKitKindFilter, kitEditor.SelectedKitKind]
            };
            Assert.All(selected, value =>
            {
                Assert.NotNull(value);
                Assert.Equal(assignedId, value.Id);
                Assert.Equal(name, value.Name);
                Assert.Equal(active, value.IsActive);
            });
            Assert.All(FilterCollections().Concat(EditorCollections()), values =>
                Assert.Contains(values, value => selected.Any(selection => ReferenceEquals(selection, value))));
        }
    }

    [Fact]
    public async Task PartialImport_RefreshesKitsSummaryLookupsAndSharedWorkshopFilters()
    {
        using var fixture = new Fixture(new ScalematesPicker());
        var services = fixture.Services;
        _ = services.GetRequiredService<NavigationViewModel>();
        var kits = services.GetRequiredService<KitsListViewModel>();
        var summary = services.GetRequiredService<SummaryViewModel>();
        var lookups = services.GetRequiredService<LookupsViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        var consumables = services.GetRequiredService<ConsumablesListViewModel>();
        await Task.WhenAll(kits.InitializeAsync(), summary.InitializeAsync(), lookups.InitializeAsync(),
            tools.InitializeAsync(), consumables.InitializeAsync());
        Assert.Equal(1, summary.TotalKits);

        var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        PageViewModelBase[] screens = [kits, summary, lookups, tools, consumables];
        foreach (var screen in screens) screen.PropertyChanged += CheckRefresh;
        try
        {
            var writes = 0;
            fixture.Kits.Overrides["CreateAsync"] = (method, args) => ++writes == 2
                ? throw new IOException("Simulated second-row storage failure")
                : method.Invoke(fixture.Kits.Target, args)!;
            var import = services.GetRequiredService<ImportViewModel>();
            await import.SelectFileCommand.ExecuteAsync(null);
            await import.ImportCommand.ExecuteAsync(null);
            await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, import.ImportedRows);
            Assert.Contains("stopped", import.StatusText);
        }
        finally
        {
            foreach (var screen in screens) screen.PropertyChanged -= CheckRefresh;
        }

        void CheckRefresh(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (summary.TotalKits == 2 && kits.Kits.Any(kit => kit.Name == "Imported kit")
                && lookups.LookupValues.Any(value => value.Name == "Imported maker")
                && tools.Manufacturers.Any(value => value.Name == "Imported maker")
                && consumables.Manufacturers.Any(value => value.Name == "Imported maker")
                && !kits.IsBusy && !summary.IsBusy && !lookups.IsBusy && !tools.IsBusy && !consumables.IsBusy)
                refreshed.TrySetResult();
        }
    }

    [Theory]
    [InlineData("Kit")]
    [InlineData("Tool")]
    [InlineData("Consumable")]
    [InlineData("Maintenance")]
    [InlineData("Relationship")]
    public async Task DirtyTracking_RevertsToBaseline_AndResetSupportsAllChoices(string kind)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        Assert.False(editor.IsDirty);
        SetNotes(editor, " changed \n**memo** ");
        Assert.True(editor.IsDirty);
        SetNotes(editor, "baseline");
        Assert.False(editor.IsDirty);
        SetNotes(editor, "edited");
        fixture.Dialogs.Choice = UnsavedChangesChoice.Stay;
        await Command(editor, "Reset").ExecuteAsync(null);
        Assert.Equal("edited", Notes(editor));
        fixture.Dialogs.Choice = UnsavedChangesChoice.Discard;
        await Command(editor, "Reset").ExecuteAsync(null);
        Assert.Equal("baseline", Notes(editor));
        Assert.False(editor.IsDirty);
        SetNotes(editor, "saved by reset");
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        await Command(editor, "Reset").ExecuteAsync(null);
        Assert.Equal("saved by reset", Notes(editor));
        Assert.False(editor.IsDirty);
        Assert.True(editor.IsSessionReady);
    }

    [Theory]
    [InlineData("Kit")]
    [InlineData("Tool")]
    [InlineData("Consumable")]
    [InlineData("Maintenance")]
    [InlineData("Relationship")]
    public async Task MissingLoads_ClearPreviousRecord_AndDisableSaving(string kind)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        Assert.False(await fixture.LoadRecordAsync(kind, 999));
        Assert.False(editor.IsSessionReady);
        Assert.False(editor.IsEditingEnabled);
        Assert.Null(Notes(editor));
        await Command(editor, "Save").ExecuteAsync(null);
        Assert.False(editor.IsBusy);
        Assert.Single(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData("Kit")]
    [InlineData("Tool")]
    [InlineData("Consumable")]
    [InlineData("Maintenance")]
    [InlineData("Relationship")]
    public async Task SaveFailure_KeepsDirtyDraft_AndPreventsLeaving(string kind)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        var proxy = kind == "Kit" ? fixture.Kits : fixture.Workshop;
        var method = kind switch
        {
            "Kit" => "UpdateAsync",
            "Tool" => "UpdateToolAsync",
            "Consumable" => "UpdateConsumableAsync",
            "Maintenance" => "UpdateMaintenanceRecordAsync",
            _ => "UpdateToolConsumableAsync"
        };
        proxy.Overrides[method] = (_, _) => throw new IOException("Simulated persistence failure");
        SetNotes(editor, "keep my work");
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.False(await editor.CanLeaveAsync(fixture.Dialogs, "close"));
        Assert.True(editor.IsDirty);
        Assert.Equal("keep my work", Notes(editor));
        Assert.False(editor.IsBusy);
        Assert.Single(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Navigation_FailedLoadAndLateCompletionNeverExposeOldKit()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        Assert.True(await navigation.OpenKitAsync(1));
        Assert.False(await navigation.OpenKitAsync(999));
        Assert.IsType<KitsListViewModel>(navigation.CurrentPage);
        Assert.Equal(NavigationPageKey.Kits, navigation.SelectedItem!.PageKey);
        var oldResult = await ((IModelKitService)fixture.Kits.Target).GetDetailsAsync(1);
        var pending = new TaskCompletionSource<ModelKitDetailsDto?>();
        fixture.Kits.Overrides["GetDetailsAsync"] = (_, _) => pending.Task;
        var first = navigation.OpenKitAsync(1);
        Assert.IsType<KitsListViewModel>(navigation.CurrentPage);
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        pending.SetResult(oldResult);
        Assert.False(await first);
        Assert.IsType<ToolsListViewModel>(navigation.CurrentPage);
        Assert.False(fixture.Services.GetRequiredService<KitEditViewModel>().IsSessionReady);

        pending = new TaskCompletionSource<ModelKitDetailsDto?>();
        first = navigation.OpenKitAsync(1);
        // Selecting the still-visible source page also cancels the pending editor.
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        pending.SetResult(oldResult);
        Assert.False(await first);
        Assert.IsType<ToolsListViewModel>(navigation.CurrentPage);
    }

    [Theory]
    [InlineData("Kit", "GetDetailsAsync")]
    [InlineData("Tool", "GetToolDetailsAsync")]
    [InlineData("Consumable", "GetConsumableAsync")]
    [InlineData("Maintenance", "GetMaintenanceRecordDetailsAsync")]
    [InlineData("Relationship", "ListToolConsumableRelationshipsForToolAsync")]
    public async Task ThrowingLoads_ClearPreviousSession(string kind, string read)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        var proxy = kind == "Kit" ? fixture.Kits : fixture.Workshop;
        proxy.Overrides[read] = (_, _) => throw new IOException("Failed load");
        Assert.False(await fixture.LoadRecordAsync(kind, 1));
        Assert.False(editor.IsSessionReady);
        Assert.Null(Notes(editor));
        Assert.Single(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData("Kit", "GetDetailsAsync")]
    [InlineData("Tool", "GetToolDetailsAsync")]
    [InlineData("Consumable", "GetConsumableAsync")]
    [InlineData("Maintenance", "GetMaintenanceRecordDetailsAsync")]
    [InlineData("Relationship", "ListToolConsumableRelationshipsForToolAsync")]
    public async Task LateReads_CannotReplaceNewerSession(string kind, string read)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        var proxy = kind == "Kit" ? fixture.Kits : fixture.Workshop;
        var method = proxy.Target.GetType().GetMethod(read)!;
        var resultTask = (Task)method.Invoke(proxy.Target, [1, CancellationToken.None])!;
        await resultTask;
        var result = resultTask.GetType().GetProperty("Result")!.GetValue(resultTask);
        var pending = new TaskCompletionSource<object?>();
        proxy.Overrides[read] = (info, _) => typeof(EditorLifecycleTests)
            .GetMethod(nameof(CastTask), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(info.ReturnType.GetGenericArguments()[0]).Invoke(null, [pending.Task]);
        var oldLoad = fixture.LoadRecordAsync(kind, 1);
        Assert.True(await fixture.StartNewAsync(kind));
        SetNotes(editor, "newer session");
        pending.SetResult(result);
        Assert.False(await oldLoad);
        Assert.Equal("newer session", Notes(editor));
        Assert.True(editor.IsSessionReady);
        Assert.True(editor.IsDirty);
        Assert.False(editor.IsBusy);
    }

    private static async Task<T> CastTask<T>(Task<object?> task) => (T)(await task)!;

    [Theory]
    [InlineData("Kit")]
    [InlineData("Tool")]
    [InlineData("Consumable")]
    [InlineData("Maintenance")]
    public async Task Conversion_ExcludesConflictingWork_AndResetWaitsForDecision(string kind)
    {
        using var fixture = new Fixture();
        var editor = await fixture.LoadAsync(kind);
        editor.GetType().GetProperty("OriginalCostAmountText")!.SetValue(editor, "10");
        var currencies = (IEnumerable<CurrencyOption>)editor.GetType().GetProperty("Currencies")!.GetValue(editor)!;
        editor.GetType().GetProperty("SelectedOriginalCostCurrency")!.SetValue(editor,
            currencies.First(x => x.Currency == CurrencyCode.Usd));
        var completed = new TaskCompletionSource<CurrencyConversionResult>();
        fixture.Conversions.Overrides["ConvertAsync"] = (_, _) => completed.Task;
        var conversion = Command(editor, "RecalculateCurrencies").ExecuteAsync(null);
        Assert.True(editor.IsBusy);
        Assert.False(editor.IsEditingEnabled);
        await Command(editor, "Save").ExecuteAsync(null);
        Assert.False(await fixture.StartNewAsync(kind));
        var reset = Command(editor, "Reset").ExecuteAsync(null);
        Assert.False(reset.IsCompleted);
        Assert.True(editor.IsDecisionPending);
        completed.SetResult(new CurrencyConversionResult
        {
            Success = true,
            CostUsd = 10,
            CostEur = 9.2m,
            CostLocal = 410,
            LocalCurrencyCode = "UAH",
            ExchangeRateUpdatedAt = DateTimeOffset.UtcNow
        });
        await conversion;
        await reset;
        Assert.Equal(410m.ToString("0.00", CultureInfo.CurrentCulture),
            editor.GetType().GetProperty("CostLocalText")!.GetValue(editor));
        Assert.True(editor.IsDirty);
        Assert.False(editor.IsBusy);
        Assert.False(editor.IsDecisionPending);
    }

    [Fact]
    public async Task NumericFormattingAndLookupReload_DoNotDirtySavedKit()
    {
        using var fixture = new Fixture();
        var editor = (KitEditViewModel)await fixture.LoadAsync("Kit");
        editor.OriginalCostAmountText = "10.0000";
        editor.Name = " Kit ";
        editor.Notes = " baseline ";
        await editor.LoadLookupsCommand.ExecuteAsync(null);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Navigation_StayRestoresSidebar_AndSaveFailureBlocksClose()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        await navigation.OpenKitAsync(1);
        var editor = fixture.Services.GetRequiredService<KitEditViewModel>();
        editor.Notes = "unsaved";
        fixture.Dialogs.Choice = UnsavedChangesChoice.Stay;
        navigation.SelectedWorkshopItem = navigation.WorkshopItems[0];
        Assert.Same(editor, navigation.CurrentPage);
        Assert.Null(navigation.SelectedWorkshopItem);
        Assert.Equal(NavigationPageKey.AddKit, navigation.SelectedPrimaryItem!.PageKey);
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        fixture.Kits.Overrides["UpdateAsync"] = (_, _) => throw new IOException("Save failed");
        Assert.False(await navigation.CanCloseAsync());
        Assert.Same(editor, navigation.CurrentPage);
        Assert.True(editor.IsDirty);
        fixture.Kits.Overrides.Clear();
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        Assert.IsType<ToolsListViewModel>(navigation.CurrentPage);
        Assert.Equal("unsaved", (await ((IModelKitService)fixture.Kits.Target).GetDetailsAsync(1))!.Notes);
    }

    [Fact]
    public async Task RapidLoads_ObsoleteKitCannotReplaceNewerDraftOrBusyState()
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<KitEditViewModel>();
        var oldResult = await ((IModelKitService)fixture.Kits.Target).GetDetailsAsync(1);
        var old = new TaskCompletionSource<ModelKitDetailsDto?>();
        fixture.Kits.Overrides["GetDetailsAsync"] = (_, _) => old.Task;
        var oldLoad = editor.LoadForEditAsync(1);
        Assert.True(await editor.StartNewAsync());
        editor.Name = "newer draft";
        old.SetResult(oldResult);
        Assert.False(await oldLoad);
        Assert.Equal("newer draft", editor.Name);
        Assert.Null(editor.KitId);
        Assert.True(editor.IsDirty);
        Assert.False(editor.IsBusy);
    }

    [Theory]
    [InlineData(UnsavedChangesChoice.Stay)]
    [InlineData(UnsavedChangesChoice.Discard)]
    [InlineData(UnsavedChangesChoice.Save)]
    public async Task ClosingDuringPhotoProcessing_RespectsChoiceAndIgnoresObsoleteResult(UnsavedChangesChoice choice)
    {
        using var fixture = new Fixture();
        var editor = (ConsumableEditViewModel)await fixture.LoadAsync("Consumable");
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        // The navigation shell is exercised against the same singleton consumable editor.
        navigation.CurrentPage = editor;
        var entered = new TaskCompletionSource();
        var processed = new TaskCompletionSource<ProcessedConsumablePhoto>();
        fixture.Photos.Process = (_, _) => { entered.SetResult(); return processed.Task; };
        var photoTask = editor.SelectPhotoCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(editor.IsBusy);
        Assert.False(editor.IsEditingEnabled);
        await editor.SaveCommand.ExecuteAsync(null);
        await editor.RecalculateCurrenciesCommand.ExecuteAsync(null);
        Assert.False(await editor.StartNewAsync());
        Assert.False(editor.CanRemovePhoto);
        fixture.Dialogs.Choice = choice;
        var close = navigation.CanCloseAsync();
        if (choice == UnsavedChangesChoice.Discard)
        {
            Assert.True(await close);
            Assert.True(await editor.StartNewAsync());
            editor.Name = "newer session";
        }
        if (choice == UnsavedChangesChoice.Save) Assert.False(close.IsCompleted);
        processed.SetResult(Fixture.Photo());
        await photoTask;
        Assert.Equal(choice != UnsavedChangesChoice.Stay, await close);
        if (choice == UnsavedChangesChoice.Discard)
        {
            Assert.Equal("newer session", editor.Name);
            Assert.False(editor.HasPhotoPreview);
        }
        if (choice == UnsavedChangesChoice.Stay)
        {
            Assert.True(editor.HasPhotoPreview);
            Assert.True(editor.IsDirty);
        }
        var photo = await fixture.Services.GetRequiredService<IConsumablePhotoService>().GetAsync(1);
        Assert.Equal(choice == UnsavedChangesChoice.Save, photo is not null);
    }

    [Fact]
    public async Task PendingPhotoOnly_IsDirty_RemovalReverts_AndFailedSaveRetainsPhoto()
    {
        using var fixture = new Fixture();
        var editor = (ConsumableEditViewModel)await fixture.LoadAsync("Consumable");
        await editor.SelectPhotoCommand.ExecuteAsync(null);
        Assert.True(editor.IsDirty);
        editor.RemovePhotoCommand.Execute(null);
        Assert.False(editor.IsDirty);
        await editor.SelectPhotoCommand.ExecuteAsync(null);
        fixture.Workshop.Overrides["UpdateConsumableAsync"] = (_, _) => throw new IOException("Failed save");
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.False(await editor.CanLeaveAsync(fixture.Dialogs, "close"));
        Assert.True(editor.IsDirty);
        Assert.True(editor.HasPhotoPreview);
    }

    private static IAsyncRelayCommand Command(EditorViewModelBase editor, string name) =>
        (IAsyncRelayCommand)editor.GetType().GetProperty(name + "Command")!.GetValue(editor)!;
    private static string? Notes(EditorViewModelBase editor) =>
        (string?)editor.GetType().GetProperty("Notes")!.GetValue(editor);
    private static void SetNotes(EditorViewModelBase editor, string? value) =>
        editor.GetType().GetProperty("Notes")!.SetValue(editor, value);

    public class ServiceProxy : DispatchProxy
    {
        public object Target { get; set; } = null!;
        public Dictionary<string, Func<MethodInfo, object?[], object?>> Overrides { get; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (Overrides.TryGetValue(method!.Name, out var handler)) return handler(method, args!);
            try { return method.Invoke(Target, args); }
            catch (TargetInvocationException ex) { throw ex.InnerException!; }
        }
        public static T Wrap<T>(T target, out ServiceProxy proxy) where T : class
        {
            var wrapped = Create<T, ServiceProxy>();
            proxy = (ServiceProxy)(object)wrapped;
            proxy.Target = target;
            return wrapped;
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ModelKitManager.Tests", Guid.NewGuid().ToString("N"));
        public ServiceProvider Services { get; }
        public Dialogs Dialogs { get; } = new();
        public PhotoProcessor Photos { get; } = new();
        public ServiceProxy Kits = null!;
        public ServiceProxy Workshop = null!;
        public ServiceProxy Conversions = null!;
        public Fixture(IImportFileOpenService? importPicker = null)
        {
            Directory.CreateDirectory(_root);
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(new DatabaseBackupOptions { UseOneDriveWhenAvailable = false, FallbackBackupFolder = Path.Combine(_root, "Backups") });
            services.AddApplication();
            services.AddInfrastructure(Path.Combine(_root, "test.db"));
            services.AddSingleton<IModelKitService>(sp => ServiceProxy.Wrap<IModelKitService>(ActivatorUtilities.CreateInstance<ModelKitService>(sp), out Kits));
            services.AddSingleton<IWorkshopService>(sp => ServiceProxy.Wrap<IWorkshopService>(ActivatorUtilities.CreateInstance<WorkshopService>(sp), out Workshop));
            services.AddSingleton<ICurrencyConversionService>(sp => ServiceProxy.Wrap<ICurrencyConversionService>(ActivatorUtilities.CreateInstance<CurrencyConversionService>(sp), out Conversions));
            services.AddSingleton<IUserDialogService>(Dialogs);
            services.AddSingleton<ILocalCurrencySettingsService, StubLocalCurrencySettingsService>();
            services.AddSingleton<IExternalLinkService, StubExternalLinkService>();
            services.AddSingleton<IApplicationThemeService, Themes>();
            services.AddSingleton<IImportFileOpenService>(importPicker ?? new ImportFileOpenService());
            services.AddSingleton<IExportFileSaveService, ExportFileSaveService>();
            services.AddSingleton<IDatabaseRestoreFileOpenService, DatabaseRestoreFileOpenService>();
            services.AddSingleton<IConsumablePhotoProcessor>(Photos);
            services.AddSingleton<IConsumablePhotoFileOpenService, PhotoPicker>();
            services.AddSingleton<IConsumablePhotoBitmapService, PhotoBitmaps>();
            foreach (var type in typeof(PageViewModelBase).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(PageViewModelBase).IsAssignableFrom(t)))
                services.AddSingleton(type);
            services.AddSingleton<NavigationViewModel>();
            Services = services.BuildServiceProvider();
            Services.GetRequiredService<ModelKitManagerDatabaseInitializer>().Initialize();
            using var db = Services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContext();
            db.ModelKits.Add(new ModelKit { Id = 1, Name = "Kit", ManufacturerId = db.Manufacturers.First().Id, ScaleId = db.Scales.First().Id, KitKindId = db.KitKinds.First().Id, OriginalCostAmount = 10, OriginalCostCurrency = CurrencyCode.Usd, Notes = "baseline" });
            db.Tools.Add(new Tool { Id = 1, Name = "Tool", ToolCategoryId = db.ToolCategories.First().Id, Quantity = 1, Status = ToolStatus.Available, Condition = ToolCondition.Good, Notes = "baseline" });
            db.Consumables.Add(new Consumable { Id = 1, Name = "Consumable", ConsumableCategoryId = db.ConsumableCategories.First().Id, TrackingMode = ConsumableTrackingMode.NotTracked, Notes = "baseline" });
            db.ToolMaintenanceRecords.Add(new ToolMaintenanceRecord { Id = 1, ToolId = 1, MaintenanceDate = new DateOnly(2026, 10, 1), MaintenanceType = MaintenanceType.Cleaning, Description = "Cleaning", Notes = "baseline" });
            db.ToolConsumables.Add(new ToolConsumable { ToolId = 1, ConsumableId = 1, RelationshipType = ToolConsumableRelationshipType.Required, Notes = "baseline" });
            db.SaveChanges();
            _ = Services.GetRequiredService<IModelKitService>();
            _ = Services.GetRequiredService<IWorkshopService>();
        }
        public async Task<EditorViewModelBase> LoadAsync(string kind)
        {
            Assert.True(await LoadRecordAsync(kind, 1));
            return Editor(kind);
        }
        public EditorViewModelBase Editor(string kind) => kind switch
        {
            "Kit" => Services.GetRequiredService<KitEditViewModel>(),
            "Tool" => Services.GetRequiredService<ToolEditViewModel>(),
            "Consumable" => Services.GetRequiredService<ConsumableEditViewModel>(),
            "Maintenance" => Services.GetRequiredService<MaintenanceEditViewModel>(),
            _ => Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>()
        };
        public async Task<bool> LoadRecordAsync(string kind, int id) => kind switch
        {
            "Kit" => await Services.GetRequiredService<KitEditViewModel>().LoadForEditAsync(id),
            "Tool" => await Services.GetRequiredService<ToolEditViewModel>().LoadForEditAsync(id),
            "Consumable" => await Services.GetRequiredService<ConsumableEditViewModel>().LoadForEditAsync(id),
            "Maintenance" => await Services.GetRequiredService<MaintenanceEditViewModel>().LoadForEditAsync(id),
            _ => await Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>().StartEditAsync(
                (await ((IWorkshopService)Workshop.Target).ListToolConsumableRelationshipsForToolAsync(1)).Single() with { ConsumableId = id },
                RelationshipEditorOrigin.Tool)
        };
        public Task<bool> StartNewAsync(string kind) => kind switch
        {
            "Kit" => Services.GetRequiredService<KitEditViewModel>().StartNewAsync(),
            "Tool" => Services.GetRequiredService<ToolEditViewModel>().StartNewAsync(),
            "Consumable" => Services.GetRequiredService<ConsumableEditViewModel>().StartNewAsync(),
            "Maintenance" => Services.GetRequiredService<MaintenanceEditViewModel>().StartNewAsync(1),
            _ => Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>().StartAddForToolAsync(1, "Tool")
        };
        public static ProcessedConsumablePhoto Photo() => new()
        {
            Content = [1, 2, 3],
            ThumbnailContent = [4, 5],
            ContentType = "image/jpeg",
            Width = 10,
            Height = 8,
            ThumbnailWidth = 10,
            ThumbnailHeight = 8
        };
        public void Dispose()
        {
            Services.Dispose();
            SqliteConnection.ClearAllPools();
            Directory.Delete(_root, recursive: true);
        }
    }
    private sealed class Dialogs : IUserDialogService
    {
        public bool Confirm { get; set; }
        public UnsavedChangesChoice Choice { get; set; } = UnsavedChangesChoice.Stay;
        public List<string> Errors { get; } = [];
        public Task<UnsavedChangesChoice> UnsavedChangesAsync(string action) => Task.FromResult(Choice);
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(Confirm);
        public Task ShowErrorAsync(string title, string message) { Errors.Add(title); return Task.CompletedTask; }
    }
    private sealed class Themes : IApplicationThemeService
    {
        public IReadOnlyList<ApplicationThemeOption> AvailableThemes => [];
        public ApplicationTheme CurrentTheme => default;
        public void ApplyConfiguredTheme() { }
        public void ApplyTheme(ApplicationTheme theme) { }
    }
    private sealed class PhotoProcessor : IConsumablePhotoProcessor
    {
        public Func<Stream, CancellationToken, Task<ProcessedConsumablePhoto>> Process { get; set; } = (_, _) => Task.FromResult(Fixture.Photo());
        public Task<ProcessedConsumablePhoto> ProcessAsync(Stream source, CancellationToken cancellationToken = default) => Process(source, cancellationToken);
    }
    private sealed class PhotoPicker : IConsumablePhotoFileOpenService
    {
        public Task<ConsumablePhotoFileSelection?> SelectAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ConsumablePhotoFileSelection?>(new("photo.jpg", new MemoryStream([1, 2, 3])));
    }
    private sealed class ScalematesPicker : IImportFileOpenService
    {
        public Task<ImportFileSelection?> SelectScalematesCsvAsync(CancellationToken cancellationToken) =>
            Task.FromResult<ImportFileSelection?>(new("test.csv", "isolated test input", System.Text.Encoding.UTF8.GetBytes(
                ScalematesImportTests.Csv(
                    ScalematesImportTests.Row("Imported kit", brand: "Imported maker"),
                    ScalematesImportTests.Row("Fails to save", "https://example.com/second", brand: "Imported maker")))));
    }
    private sealed class PhotoBitmaps : IConsumablePhotoBitmapService
    {
        public bool TryCreate(byte[] content, out IImage? image) { image = new PhotoImage(); return true; }
    }
    private sealed class PhotoImage : IImage
    {
        public Size Size => new(10, 8);
        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) { }
    }
}
