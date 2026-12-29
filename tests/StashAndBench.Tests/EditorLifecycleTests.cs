using System.Reflection;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application;
using StashAndBench.Application.Backup;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;
using StashAndBench.Infrastructure;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    [Theory]
    [InlineData("Kits")]
    [InlineData("Tools")]
    [InlineData("Consumables")]
    public async Task InventorySearchDebouncesLatestInputAndExplicitRefreshCancelsTimer(string inventory)
    {
        using var fixture = new Fixture();
        Action<string> search;
        Func<Task> refresh;
        string method;
        ServiceProxy proxy;
        switch (inventory)
        {
            case "Kits":
                var kits = fixture.Services.GetRequiredService<KitsListViewModel>();
                await kits.InitializeAsync();
                search = value => kits.SearchText = value;
                refresh = () => kits.RefreshCommand.ExecuteAsync(null);
                method = nameof(IModelKitService.ListAsync);
                proxy = fixture.Kits;
                break;
            case "Tools":
                var tools = fixture.Services.GetRequiredService<ToolsListViewModel>();
                await tools.InitializeAsync();
                search = value => tools.SearchText = value;
                refresh = () => tools.RefreshCommand.ExecuteAsync(null);
                method = nameof(IWorkshopService.ListToolItemsAsync);
                proxy = fixture.Workshop;
                break;
            default:
                var consumables = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
                await consumables.InitializeAsync();
                search = value => consumables.SearchText = value;
                refresh = () => consumables.RefreshCommand.ExecuteAsync(null);
                method = nameof(IWorkshopService.ListConsumableItemsAsync);
                proxy = fixture.Workshop;
                break;
        }
        var requests = new List<string?>();
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.Overrides[method] = (operation, args) =>
        {
            requests.Add((string?)args[0]!.GetType().GetProperty("SearchText")!.GetValue(args[0]));
            requested.TrySetResult();
            return operation.Invoke(proxy.Target, args);
        };
        search("old");
        fixture.Clock.Advance(TimeSpan.FromMilliseconds(249));
        Assert.Empty(requests);
        search("latest");
        fixture.Clock.Advance(TimeSpan.FromMilliseconds(249));
        Assert.Empty(requests);
        fixture.Clock.Advance(TimeSpan.FromMilliseconds(1));
        await requested.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "latest" }, requests);

        search("explicit");
        await refresh();
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(new[] { "latest", "explicit" }, requests);
    }

    [Fact]
    public async Task Summary_DrilldownsMatchCatalogAndReturningRefreshesEditsTrashAndLookupChanges()
    {
        using var fixture = new Fixture(seedInventory: false);
        var services = fixture.Services;
        var factory = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>();
        int scaleId, kindId;
        await using (var db = factory.CreateDbContext())
        {
            var scale = new Scale { Name = "", IsActive = false };
            var kind = db.KitKinds.First();
            kind.IsActive = false;
            db.Scales.Add(scale);
            await db.SaveChangesAsync();
            scaleId = scale.Id;
            kindId = kind.Id;
            db.ModelKits.AddRange(Enum.GetValues<KitStatus>().Select(status => new ModelKit
            {
                Name = status.ToString(), Status = status,
                ScaleId = (int)status % 2 == 0 ? scaleId : null,
                KitKindId = (int)status % 3 == 0 ? kindId : null,
                Notes = new string('m', 4000)
            }));
            await db.SaveChangesAsync();
        }
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var summary = services.GetRequiredService<SummaryViewModel>();
        var kits = services.GetRequiredService<KitsListViewModel>();
        await kits.InitializeAsync();
        fixture.Kits.Overrides["ListAsync"] = (_, _) => throw new Xunit.Sdk.XunitException("Summary must not read the catalog list");
        fixture.Kits.Overrides["GetDetailsAsync"] = (_, _) => throw new Xunit.Sdk.XunitException("Summary must not read kit details");
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Summary));
        fixture.Kits.Overrides.Clear();
        Assert.Equal(11, summary.TotalKits);
        var rows = summary.StatusBreakdown.Concat(summary.ScaleBreakdown).Concat(summary.KitKindBreakdown).ToArray();
        foreach (var row in rows)
        {
            // Existing catalog filters must not narrow a whole-collection shortcut.
            kits.SearchText = "excluded";
            kits.IncludeTrashed = true;
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnOpened(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(navigation.CurrentPage) && navigation.CurrentPage == kits)
                    opened.TrySetResult();
            }
            navigation.PropertyChanged += OnOpened;
            try
            {
                row.OpenCommand.Execute(null);
                await opened.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.Equal(row.Count, kits.Kits.Count);
                Assert.Single(kits.ActiveFilters);
                Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Summary));
            }
            finally { navigation.PropertyChanged -= OnOpened; }
        }

        Assert.True(await navigation.OpenKitSummaryViewAsync(new() { ScaleId = scaleId }));
        await using (var db = factory.CreateDbContext())
        {
            (await db.Scales.FindAsync(scaleId))!.Name = "1/12345";
            (await db.KitKinds.FindAsync(kindId))!.Name = "Renamed historical kind";
            var kit = await db.ModelKits.SingleAsync(item => item.Status == KitStatus.Wishlist);
            kit.Status = KitStatus.Trashed;
            kit.CostUsd = 0m;
            db.ModelKits.Add(new ModelKit { Name = "Added kit", Status = KitStatus.Completed, ScaleId = scaleId, KitKindId = kindId, CostUsd = 12.345m });
            await db.SaveChangesAsync();
        }
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Summary));
        Assert.Equal(11, summary.TotalKits); // One removed and one added.
        Assert.DoesNotContain(summary.StatusBreakdown, row => row.Label == "Wishlist");
        Assert.Equal(2, summary.CompletedCount);
        Assert.Contains(summary.ScaleBreakdown, row => row.Label == "1/12345");
        Assert.Contains(summary.KitKindBreakdown, row => row.Label == "Renamed historical kind");
        Assert.Equal(12.345m.ToString("N2", CultureInfo.CurrentCulture), summary.TotalUsdText);
        Assert.Equal(1, summary.KitsWithRecordedCost);
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Kits));
        Assert.Equal(scaleId, kits.SelectedScaleFilter?.Id);
        Assert.Equal("1/12345", kits.SelectedScaleFilter?.Name);
        Assert.Contains(kits.Kits, kit => kit.Name == "Added kit");
        Assert.DoesNotContain(kits.Kits, kit => kit.Name == "Wishlist");
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Summary_ReturningAfterGuardedSaveRefreshesCountsAndValuations()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var summary = fixture.Services.GetRequiredService<SummaryViewModel>();
        await navigation.NavigateToPageAsync(NavigationPageKey.Summary);
        Assert.Equal(0, summary.CompletedCount);
        Assert.True(await navigation.OpenKitAsync(1));
        var editor = fixture.Services.GetRequiredService<KitEditViewModel>();
        editor.SelectedStatus = editor.Statuses.Single(status => status.Status == KitStatus.Completed);
        editor.CostUsdText = "0";
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Summary));
        Assert.Same(summary, navigation.CurrentPage);
        Assert.Equal(1, summary.CompletedCount);
        Assert.Equal(1, summary.TotalKits);
        Assert.Equal(0m.ToString("N2", CultureInfo.CurrentCulture), summary.TotalUsdText);
        Assert.Contains("1 of 1 kits valued; 0 missing", summary.UsdCoverageText);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task RelationshipsAndSummary_LayoutPreservesDetailsAndBindsDrilldownButtons()
    {
        if (!OperatingSystem.IsWindows()) return;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                AppBuilder.Configure<RelationshipLayoutApplication>().UsePlatformDetect().SetupWithoutStarting();
                VerifyWorkshopLookupSelection();
                VerifyKitNameColumnWidth();
                VerifyMinimumKitListHeight();
                VerifyPhotoPreviewWindows();
                VerifyMemoEditorControls();
                VerifySettingsNavigation();
                VerifySettingsThemeSwitches();
                VerifyCollectionThemeGallery();
                VerifyStartupRecoverySurface();
                using var fixture = new Fixture();
                VerifyResponsiveDesign(fixture);
                var tools = fixture.Services.GetRequiredService<ToolsListViewModel>();
                var consumables = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
                tools.OpenToolDetailsAsync(1).GetAwaiter().GetResult();
                consumables.OpenConsumableDetailsAsync(1).GetAwaiter().GetResult();
                Verify(new StashAndBench.Desktop.Views.ToolsPage(), tools,
                    () => tools.IsDetailsOpen, value => tools.IsDetailsOpen = value);
                Verify(new StashAndBench.Desktop.Views.ConsumablesPage(), consumables,
                    () => consumables.IsDetailsOpen, value => consumables.IsDetailsOpen = value);
                var summary = fixture.Services.GetRequiredService<SummaryViewModel>();
                summary.InitializeAsync().GetAwaiter().GetResult();
                var page = new StashAndBench.Desktop.Views.SummaryPage { DataContext = summary };
                var preview = new Window { Content = page, Width = 1200, Height = 1100, Opacity = 0,
                    ShowInTaskbar = false, ShowActivated = false };
                try
                {
                    preview.Show();
                    page.Measure(new Size(1200, 1100));
                    page.Arrange(new Rect(0, 0, 1200, 1100));
                    var buttons = page.GetVisualDescendants().OfType<Button>().ToArray();
                    foreach (var command in new[] { summary.OpenActiveToolsCommand, summary.OpenBrokenToolsCommand,
                        summary.OpenMaintenanceDueCommand, summary.OpenLowStockConsumablesCommand,
                        summary.OpenOutOfStockConsumablesCommand, summary.OpenExpiredConsumablesCommand,
                        summary.OpenExpiringSoonConsumablesCommand })
                        Assert.Single(buttons, button => ReferenceEquals(button.Command, command));
                    foreach (var row in summary.StatusBreakdown.Concat(summary.ScaleBreakdown).Concat(summary.KitKindBreakdown))
                        Assert.Same(row.OpenCommand, Assert.Single(buttons, button => ReferenceEquals(button.DataContext, row)).Command);
                    using var bitmap = new RenderTargetBitmap(new PixelSize(1200, 1100), new Vector(96, 96));
                    bitmap.Render(page);
                    bitmap.Save(Path.Combine(AppContext.BaseDirectory, "summary-preview.png"), PngBitmapEncoderOptions.Default);
                }
                finally { preview.Close(); }
                CaptureManualScreenshots();
                completed.SetResult();
            }
            catch (Exception ex) { completed.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        // Opt-in documentation runs also render and inspect 35 full-size captures.
        var captureManual = !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("STASH_AND_BENCH_MANUAL_SCREENSHOTS"));
        await completed.Task.WaitAsync(TimeSpan.FromMinutes(captureManual ? 12 : 6));

        static void Verify(Avalonia.Controls.UserControl page, object viewModel,
            Func<bool> isOpen, Action<bool> setOpen)
        {
            page.DataContext = viewModel;
            var window = new Avalonia.Controls.Window
            {
                Content = page, Width = 1100, Height = 800, Opacity = 0,
                ShowInTaskbar = false, ShowActivated = false
            };
            try
            {
                window.Show();
                var collection = page.FindControl<Avalonia.Controls.Control>("CollectionPanel")!;
                var details = page.FindControl<Avalonia.Controls.Control>("DetailsPanel")!;
                void Resize(double width)
                {
                    page.Measure(new Size(width, 800));
                    page.Arrange(new Rect(0, 0, width, 800));
                }
                Resize(1100);
                Assert.True(collection.IsVisible);
                Assert.True(details.IsVisible);
                Resize(600);
                Assert.True(isOpen());
                Assert.False(collection.IsVisible);
                Assert.True(details.IsVisible);
                setOpen(false); // The compact Back to inventory action.
                Assert.True(collection.IsVisible);
                Assert.False(details.IsVisible);
                Resize(1100);
                Assert.True(collection.IsVisible);
                Assert.True(details.IsVisible);
                Resize(600);
                Assert.True(collection.IsVisible);
                setOpen(true); // A related record opened while the page is attached.
                Assert.False(collection.IsVisible);
                Assert.True(details.IsVisible);
                window.Content = null;
                setOpen(false);
                window.Content = page;
                Resize(600);
                Assert.True(collection.IsVisible);
                Assert.False(details.IsVisible);
            }
            finally { window.Close(); }
        }
    }

    public sealed class RelationshipLayoutApplication : Avalonia.Application
    {
        public override void Initialize()
        {
            // Load only resources; never invoke the desktop composition root or active database.
            var resources = new StashAndBench.Desktop.App();
            resources.Initialize();
            var dictionary = resources.Resources;
            resources.Resources = new Avalonia.Controls.ResourceDictionary();
            Resources = dictionary;
            var styles = resources.Styles.ToArray();
            resources.Styles.Clear();
            foreach (var style in styles) Styles.Add(style);
            RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relationships_OpenFilteredDestinationAndReturnToFilteredOrigin(bool fromTool)
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var tools = fixture.Services.GetRequiredService<ToolsListViewModel>();
        var consumables = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
        await tools.InitializeAsync();
        await consumables.InitializeAsync();
        tools.SearchText = "excluded tool";
        consumables.SearchText = "excluded consumable";
        await tools.ReloadAsync();
        await consumables.ReloadAsync();
        await navigation.NavigateToPageAsync(fromTool ? NavigationPageKey.Tools : NavigationPageKey.Consumables);
        if (fromTool) await tools.OpenToolDetailsAsync(1);
        else await consumables.OpenConsumableDetailsAsync(1);

        Assert.True(fromTool ? await navigation.OpenRelatedConsumableAsync(1) : await navigation.OpenRelatedToolAsync(1));
        Assert.Equal(fromTool ? InventoryScope.Materials : InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.True(fromTool ? consumables.IsDetailsOpen : tools.IsDetailsOpen);
        Assert.Equal(1, fromTool ? consumables.SelectedConsumableDetails?.Id : tools.SelectedToolDetails?.Id);
        Assert.Null(tools.SelectedTool);
        Assert.Null(consumables.SelectedConsumable);
        Assert.Equal(fromTool ? "Back to Tool (tool)" : "Back to Consumable (material)",
            fromTool ? consumables.RelationshipOriginLabel : tools.RelationshipOriginLabel);
        await tools.ReloadAsync();
        await consumables.ReloadAsync();
        Assert.Equal(1, tools.SelectedToolDetails?.Id);
        Assert.Equal(1, consumables.SelectedConsumableDetails?.Id);

        Assert.True(await navigation.ReturnToRelationshipOriginAsync());
        Assert.Equal(fromTool ? InventoryScope.Tools : InventoryScope.Materials, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.True(fromTool ? tools.IsDetailsOpen : consumables.IsDetailsOpen);
        Assert.False(tools.HasRelationshipOrigin);
        Assert.False(consumables.HasRelationshipOrigin);
        Assert.Equal("excluded tool", tools.SearchText);
        Assert.Equal("excluded consumable", consumables.SearchText);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Relationships_BackTrailSupportsBothDirectionsAndClearsOnUnrelatedNavigation()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var tools = fixture.Services.GetRequiredService<ToolsListViewModel>();
        var consumables = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
        await navigation.NavigateToPageAsync(NavigationPageKey.Tools);
        await tools.OpenToolDetailsAsync(1);
        Assert.True(await navigation.OpenRelatedConsumableAsync(1));
        Assert.True(await navigation.OpenRelatedToolAsync(1));
        Assert.True(await navigation.ReturnToRelationshipOriginAsync());
        Assert.Equal(InventoryScope.Materials, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.True(consumables.HasRelationshipOrigin);
        Assert.True(await navigation.ReturnToRelationshipOriginAsync());
        Assert.Equal(InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.False(tools.HasRelationshipOrigin);
        Assert.True(await navigation.OpenRelatedConsumableAsync(1));
        Assert.False(await navigation.OpenRelatedToolAsync(999));
        Assert.Equal(InventoryScope.Materials, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.True(consumables.HasRelationshipOrigin);
        await navigation.NavigateToPageAsync(NavigationPageKey.Settings);
        Assert.False(await navigation.ReturnToRelationshipOriginAsync());
        Assert.False(consumables.HasRelationshipOrigin);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relationships_SearchDiscardsObsoleteResultsErrorsAndSelections(bool fromTool)
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>();
        Assert.True(fromTool ? await editor.StartAddForToolAsync(1, "Tool")
            : await editor.StartAddForConsumableAsync(1, "Consumable"));
        var compatible = editor.RelationshipTypes.Single(x => x.RelationshipType == ToolConsumableRelationshipType.Compatible);
        editor.SelectedRelationshipType = compatible;
        await editor.RefreshCandidatesCommand.ExecuteAsync(null);
        Assert.Single(fromTool ? editor.ConsumableCandidates.Cast<object>() : editor.ToolCandidates.Cast<object>());
        if (fromTool) editor.SelectedConsumableCandidate = editor.ConsumableCandidates.Single();
        else editor.SelectedToolCandidate = editor.ToolCandidates.Single();

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var method = fromTool ? nameof(IWorkshopService.SearchConsumableRelationshipCandidatesAsync)
            : nameof(IWorkshopService.SearchToolRelationshipCandidatesAsync);
        var service = (IWorkshopService)fixture.Workshop.Target;
        var capturedOrigin = 0;
        var capturedType = ToolConsumableRelationshipType.Required;
        fixture.Workshop.Overrides[method] = (_, args) =>
        {
            capturedOrigin = (int)args[0]!;
            capturedType = (ToolConsumableRelationshipType)args[1]!;
            entered.TrySetResult();
            return fromTool ? (object)DelayedConsumables() : DelayedTools();
        };
        async Task<IReadOnlyList<ConsumableRelationshipCandidateDto>> DelayedConsumables()
        {
            var rows = await service.SearchConsumableRelationshipCandidatesAsync(1, compatible.RelationshipType, null);
            await release.Task; // Deliberately ignores cancellation.
            return rows;
        }
        async Task<IReadOnlyList<ToolRelationshipCandidateDto>> DelayedTools()
        {
            var rows = await service.SearchToolRelationshipCandidatesAsync(1, compatible.RelationshipType, null);
            await release.Task;
            return rows;
        }
        editor.SearchText = "old";
        Assert.Null(editor.SelectedConsumableCandidate);
        Assert.Null(editor.SelectedToolCandidate);
        Assert.Empty(editor.ConsumableCandidates);
        Assert.Empty(editor.ToolCandidates);
        var old = editor.RefreshCandidatesCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, capturedOrigin);
        Assert.Equal(compatible.RelationshipType, capturedType);
        editor.SearchText = "new";
        editor.SelectedRelationshipType = editor.RelationshipTypes[0];
        fixture.Workshop.Overrides.Remove(method);
        release.SetResult();
        await old;
        Assert.Empty(editor.ConsumableCandidates);
        Assert.Empty(editor.ToolCandidates);
        await editor.RefreshCandidatesCommand.ExecuteAsync(null);
        Assert.True(fromTool ? editor.HasNoConsumableCandidates : editor.HasNoToolCandidates);
        Assert.Contains("another type", editor.EmptySearchMessage);

        // An obsolete failing response must not overwrite a new session's state.
        entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Workshop.Overrides[method] = (_, _) =>
        {
            entered.TrySetResult();
            return fromTool ? (object)FailedConsumables() : FailedTools();
        };
        async Task<IReadOnlyList<ConsumableRelationshipCandidateDto>> FailedConsumables()
        { await release.Task; throw new InvalidOperationException("obsolete"); }
        async Task<IReadOnlyList<ToolRelationshipCandidateDto>> FailedTools()
        { await release.Task; throw new InvalidOperationException("obsolete"); }
        old = editor.RefreshCandidatesCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        editor.EndSession();
        fixture.Workshop.Overrides.Remove(method);
        Assert.True(fromTool ? await editor.StartAddForConsumableAsync(1, "Consumable")
            : await editor.StartAddForToolAsync(1, "Tool"));
        var status = editor.StatusText;
        release.SetResult();
        await old;
        Assert.Equal(status, editor.StatusText);
        Assert.Null(editor.FormValidationMessage);
        Assert.Empty(fixture.Dialogs.Errors);
        editor.EndSession();
    }

    [Theory]
    [InlineData(RelationshipEditorOrigin.Tool)]
    [InlineData(RelationshipEditorOrigin.Consumable)]
    public async Task Relationships_TypeCollisionKeepsDraftAndBothEndpoints(RelationshipEditorOrigin origin)
    {
        using var fixture = new Fixture();
        var service = fixture.Services.GetRequiredService<IWorkshopService>();
        Assert.True((await service.AddToolConsumableAsync(new ToolConsumable
        { ToolId = 1, ConsumableId = 1, RelationshipType = ToolConsumableRelationshipType.Compatible })).IsSuccess);
        var relationship = (await service.ListToolConsumableRelationshipsForToolAsync(1))
            .Single(x => x.RelationshipType == ToolConsumableRelationshipType.Compatible);
        var editor = fixture.Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>();
        Assert.True(await editor.StartEditAsync(relationship, origin));
        editor.SelectedRelationshipType = editor.RelationshipTypes[0];
        editor.Notes = "keep draft";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Contains("already linked", editor.RelationshipTypeValidationMessage);
        Assert.Equal("keep draft", editor.Notes);
        Assert.True(editor.IsDirty);
        Assert.Equal(2, (await service.ListToolConsumableRelationshipsForToolAsync(1)).Count);
        await service.DeleteToolConsumableAsync(1, 1, ToolConsumableRelationshipType.Compatible);
        Assert.NotNull(await service.GetToolDetailsAsync(1));
        Assert.NotNull(await service.GetConsumableDetailsAsync(1));
        Assert.Single(await service.ListToolConsumableRelationshipsForToolAsync(1));
        editor.EndSession();
    }

    [Fact]
    public async Task Relationships_CandidateQueriesKeepFiftyResultLimitInBothDirections()
    {
        using var fixture = new Fixture();
        using (var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            var toolCategory = db.ToolCategories.First().Id;
            var consumableCategory = db.ConsumableCategories.First().Id;
            for (var i = 0; i < 60; i++)
            {
                db.Tools.Add(new Tool { Name = $"Candidate tool {i:00}", ToolCategoryId = toolCategory });
                db.Consumables.Add(new Consumable { Name = $"Candidate consumable {i:00}", ConsumableCategoryId = consumableCategory });
            }
            db.SaveChanges();
        }
        var service = fixture.Services.GetRequiredService<IWorkshopService>();
        var consumables = await service.SearchConsumableRelationshipCandidatesAsync(1, ToolConsumableRelationshipType.Required, null);
        var tools = await service.SearchToolRelationshipCandidatesAsync(1, ToolConsumableRelationshipType.Required, null);
        Assert.Equal(50, consumables.Count);
        Assert.Equal(50, tools.Count);
        Assert.DoesNotContain(consumables, row => row.Id == 1);
        Assert.DoesNotContain(tools, row => row.Id == 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relationships_LateSearchCannotReplaceNewerResultsOrSelection(bool fromTool)
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<ToolConsumableRelationshipEditViewModel>();
        Assert.True(fromTool ? await editor.StartAddForToolAsync(1, "Tool")
            : await editor.StartAddForConsumableAsync(1, "Consumable"));
        editor.SelectedRelationshipType = editor.RelationshipTypes.Single(x => x.RelationshipType == ToolConsumableRelationshipType.Compatible);
        var method = fromTool ? nameof(IWorkshopService.SearchConsumableRelationshipCandidatesAsync)
            : nameof(IWorkshopService.SearchToolRelationshipCandidatesAsync);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = (IWorkshopService)fixture.Workshop.Target;
        fixture.Workshop.Overrides[method] = (_, _) =>
        {
            entered.TrySetResult();
            return fromTool ? (object)OldConsumables() : OldTools();
        };
        async Task<IReadOnlyList<ConsumableRelationshipCandidateDto>> OldConsumables()
        {
            await release.Task;
            var rows = await service.SearchConsumableRelationshipCandidatesAsync(1, ToolConsumableRelationshipType.Compatible, null);
            finished.TrySetResult();
            return rows;
        }
        async Task<IReadOnlyList<ToolRelationshipCandidateDto>> OldTools()
        {
            await release.Task;
            var rows = await service.SearchToolRelationshipCandidatesAsync(1, ToolConsumableRelationshipType.Compatible, null);
            finished.TrySetResult();
            return rows;
        }
        editor.SearchText = "old search";
        fixture.Clock.Advance(TimeSpan.FromMilliseconds(250));
        // Let the debounce start a request that ignores its canceled token.
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        fixture.Workshop.Overrides.Remove(method);
        editor.SearchText = fromTool ? "Consumable" : "Tool";
        await editor.RefreshCandidatesCommand.ExecuteAsync(null);
        if (fromTool) editor.SelectedConsumableCandidate = Assert.Single(editor.ConsumableCandidates);
        else editor.SelectedToolCandidate = Assert.Single(editor.ToolCandidates);
        var selection = fromTool ? (object?)editor.SelectedConsumableCandidate : editor.SelectedToolCandidate;
        var status = editor.StatusText;
        release.SetResult();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
        // Also cross the pending debounce boundary: Refresh must cancel it.
        fixture.Clock.Advance(TimeSpan.FromMilliseconds(350));
        Assert.Same(selection, fromTool ? (object?)editor.SelectedConsumableCandidate : editor.SelectedToolCandidate);
        Assert.Equal(status, editor.StatusText);
        Assert.Null(editor.FormValidationMessage);
        Assert.Empty(fixture.Dialogs.Errors);
        editor.EndSession();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relationships_ObsoleteNavigationDoesNotPublishDestinationOrBackTrail(bool fromTool)
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var tools = fixture.Services.GetRequiredService<ToolsListViewModel>();
        var consumables = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
        await tools.InitializeAsync();
        await consumables.InitializeAsync();
        await navigation.NavigateToPageAsync(fromTool ? NavigationPageKey.Tools : NavigationPageKey.Consumables);
        if (fromTool) await tools.OpenToolDetailsAsync(1);
        else await consumables.OpenConsumableDetailsAsync(1);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Workshop.Overrides[fromTool ? nameof(IWorkshopService.ListConsumableItemsAsync)
            : nameof(IWorkshopService.ListToolItemsAsync)] = (_, _) =>
        {
            entered.TrySetResult();
            return fromTool ? (object)DelayedConsumables() : DelayedTools();
        };
        async Task<IReadOnlyList<ConsumableListItemDto>> DelayedConsumables()
        { await release.Task; return []; }
        async Task<IReadOnlyList<ToolListItemDto>> DelayedTools()
        { await release.Task; return []; }
        var opening = fromTool ? navigation.OpenRelatedConsumableAsync(1) : navigation.OpenRelatedToolAsync(1);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await navigation.NavigateToPageAsync(NavigationPageKey.Settings);
        release.SetResult();
        Assert.False(await opening);
        Assert.IsType<SettingsViewModel>(navigation.CurrentPage);
        Assert.False(tools.HasRelationshipOrigin);
        Assert.False(consumables.HasRelationshipOrigin);
    }

    [Fact]
    public async Task MaintenanceDue_RefreshesCategoryChangesAndRevisitsPreservingValidFilters()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        _ = services.GetRequiredService<NavigationViewModel>();
        var due = services.GetRequiredService<MaintenanceDueViewModel>();
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        await due.InitializeAsync();
        var original = due.Categories.First();
        due.SelectedCategoryFilter = original;
        due.SelectedStateFilter = due.States.First();
        due.SelectedMaintenanceTypeFilter = due.MaintenanceTypes.First();
        await due.ReloadAsync();
        Assert.Same(original, due.SelectedCategoryFilter);

        await manager.InitializeAsync(lookupType: WorkshopLookupType.ToolCategory);
        manager.SelectedValue = manager.Values.Single(category => category.Id == original.Id);
        manager.Name = "Renamed maintenance category";
        manager.IsActive = false;
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.Equal(original.Id, due.SelectedCategoryFilter?.Id);
        Assert.Equal("Renamed maintenance category (inactive)", due.SelectedCategoryFilter?.DisplayName);
        Assert.Contains(due.SelectedCategoryFilter!, due.Categories);
        Assert.Same(due.States.First(), due.SelectedStateFilter);
        Assert.Same(due.MaintenanceTypes.First(), due.SelectedMaintenanceTypeFilter);

        // Simulate a category change outside this singleton page, then revisit it.
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.ToolCategories.Add(new ToolCategory { Name = "New unused category", IsActive = false });
            db.SaveChanges();
        }
        await due.InitializeAsync();
        due.SelectedCategoryFilter = due.Categories.Single(category => category.Name == "New unused category");
        await due.ReloadAsync();
        await manager.InitializeAsync();
        manager.SelectedValue = manager.Values.Single(category => category.Id == due.SelectedCategoryFilter.Id);
        fixture.Dialogs.Confirm = true;
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.Null(due.SelectedCategoryFilter);
        Assert.DoesNotContain(due.Categories, category => category.Name == "New unused category");
        Assert.NotNull(due.SelectedStateFilter);
        Assert.NotNull(due.SelectedMaintenanceTypeFilter);
        manager.NewValueCommand.Execute(null);
        manager.Name = "Created category";
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.Contains(due.Categories, category => category.Name == "Created category");
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task MaintenanceDue_RejectsObsoleteCategoryResponsesAndUsesCurrentSelection()
    {
        using var fixture = new Fixture();
        var due = fixture.Services.GetRequiredService<MaintenanceDueViewModel>();
        await due.InitializeAsync();
        var original = due.Categories.ToArray();
        var pending = new TaskCompletionSource<IReadOnlyList<WorkshopLookupValueDto>>();
        fixture.WorkshopLookups.Overrides["ListAsync"] = (_, _) => pending.Task;
        var obsolete = due.ReloadAsync();
        fixture.WorkshopLookups.Overrides.Clear();
        due.SelectedCategoryFilter = original.Last();
        await due.ReloadAsync();
        pending.SetResult([]);
        await obsolete;
        Assert.Equal(original.Length, due.Categories.Count);
        Assert.Equal(original.Last().Id, due.SelectedCategoryFilter?.Id);

        fixture.WorkshopLookups.Overrides["ListAsync"] = (_, _) => pending.Task;
        pending = new TaskCompletionSource<IReadOnlyList<WorkshopLookupValueDto>>();
        var refresh = due.ReloadAsync();
        due.SelectedCategoryFilter = null;
        pending.SetResult(original);
        await refresh;
        Assert.Null(due.SelectedCategoryFilter);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task MaintenanceHistory_IdentifiesActiveRecordAfterSameDateEditsAndDeletion()
    {
        var clock = new MaintenanceTimeProvider(new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero));
        using var fixture = new Fixture(timeProvider: clock);
        var services = fixture.Services;
        var factory = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>();
        using (var db = factory.CreateDbContext())
        {
            db.Tools.Single().IsMaintenanceTrackingEnabled = true;
            db.ToolMaintenanceRecords.Single().NextMaintenanceDate = new DateOnly(2026, 10, 24);
            db.ToolMaintenanceRecords.AddRange(
                new ToolMaintenanceRecord { Id = 2, ToolId = 1, MaintenanceDate = new DateOnly(2026, 10, 1), MaintenanceType = MaintenanceType.Repair, Description = "Same date, greater ID", NextMaintenanceDate = new DateOnly(2026, 10, 25) },
                new ToolMaintenanceRecord { Id = 3, ToolId = 1, MaintenanceDate = new DateOnly(2026, 9, 1), MaintenanceType = MaintenanceType.Inspection, Description = "Older, greatest ID", NextMaintenanceDate = new DateOnly(2026, 10, 24) });
            db.SaveChanges();
        }
        var tools = services.GetRequiredService<ToolsListViewModel>();
        var due = services.GetRequiredService<MaintenanceDueViewModel>();
        var workshop = services.GetRequiredService<IWorkshopService>();
        await tools.InitializeAsync();
        await tools.OpenToolDetailsAsync(1);
        Assert.Equal(new[] { 2, 1, 3 }, tools.MaintenanceHistory.Select(record => record.Id));
        Assert.Equal(2, Assert.Single(tools.MaintenanceHistory, record => record.IsActive).Id);
        await due.InitializeAsync();
        Assert.Equal("2026-10-25", Assert.Single(due.Items).NextMaintenanceDate);

        var active = new ToolMaintenanceRecord { ToolId = 1, MaintenanceDate = new DateOnly(2026, 8, 1), MaintenanceType = MaintenanceType.Repair, Description = "Edited active record", NextMaintenanceDate = new DateOnly(2026, 10, 25) };
        Assert.True((await workshop.UpdateMaintenanceRecordAsync(2, active)).IsSuccess);
        await tools.ReloadAsync();
        Assert.Equal(1, Assert.Single(tools.MaintenanceHistory, record => record.IsActive).Id);
        Assert.Equal("Due today", tools.SelectedToolDetails?.MaintenanceState);

        active.MaintenanceDate = new DateOnly(2026, 10, 1);
        active.NextMaintenanceDate = null;
        Assert.True((await workshop.UpdateMaintenanceRecordAsync(2, active)).IsSuccess);
        await tools.ReloadAsync();
        await due.ReloadAsync();
        Assert.Equal(2, Assert.Single(tools.MaintenanceHistory, record => record.IsActive).Id);
        Assert.Equal("No Schedule", tools.SelectedToolDetails?.MaintenanceState);
        Assert.Equal("No Schedule", tools.SelectedToolDetails?.NextMaintenanceDate);
        Assert.Contains("no next date", tools.SelectedToolDetails!.MaintenanceExplanation);
        Assert.Empty(due.Items);

        fixture.Dialogs.Confirm = true;
        await tools.DeleteMaintenanceCommand.ExecuteAsync(tools.MaintenanceHistory.Single(record => record.IsActive));
        await due.ReloadAsync();
        Assert.Equal(1, Assert.Single(tools.MaintenanceHistory, record => record.IsActive).Id);
        Assert.Equal(ToolMaintenanceState.DueToday, Assert.Single(due.Items).MaintenanceStateValue);

        using (var db = factory.CreateDbContext())
        {
            db.Tools.Single().IsMaintenanceTrackingEnabled = false;
            db.SaveChanges();
        }
        await tools.ReloadAsync();
        await due.ReloadAsync();
        Assert.Equal("Tracking Disabled", tools.SelectedToolDetails?.MaintenanceState);
        Assert.Equal("Tracking Disabled", tools.SelectedToolDetails?.NextMaintenanceDate);
        Assert.Contains("History is kept", tools.SelectedToolDetails!.MaintenanceExplanation);
        Assert.Single(tools.MaintenanceHistory, record => record.IsActive);
        Assert.Empty(due.Items);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-5)]
    public async Task MaintenanceDue_LocalMidnightMovesDueStatesAndInclusiveWindow(int offsetHours)
    {
        var clock = new MaintenanceTimeProvider(
            new DateTimeOffset(2026, 10, 24, 23, 59, 59, TimeSpan.FromHours(offsetHours)).ToUniversalTime(), offsetHours);
        using var fixture = new Fixture(timeProvider: clock);
        var services = fixture.Services;
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.Tools.Single().IsMaintenanceTrackingEnabled = true;
            db.ToolMaintenanceRecords.Single().NextMaintenanceDate = new DateOnly(2026, 10, 25);
            var tool = new Tool { Name = "Boundary", ToolCategoryId = db.Tools.Single().ToolCategoryId, IsMaintenanceTrackingEnabled = true };
            db.Tools.Add(tool);
            db.SaveChanges();
            db.ToolMaintenanceRecords.Add(new ToolMaintenanceRecord { ToolId = tool.Id, MaintenanceDate = new DateOnly(2026, 10, 1), Description = "Boundary", NextMaintenanceDate = new DateOnly(2026, 11, 24) });
            db.SaveChanges();
        }
        var due = services.GetRequiredService<MaintenanceDueViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await due.InitializeAsync();
        Assert.Equal(1, Assert.Single(due.Items).DaysUntilDue);
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        await due.ReloadAsync();
        Assert.Equal(2, due.Items.Count);
        Assert.Equal(ToolMaintenanceState.DueToday, due.Items.Single(item => item.ToolId == 1).MaintenanceStateValue);
        Assert.Equal(30, due.Items.Single(item => item.ToolName == "Boundary").DaysUntilDue);
        await tools.InitializeAsync();
        await tools.OpenToolDetailsAsync(1);
        Assert.Equal("Due today", tools.SelectedToolDetails?.MaintenanceState);
        clock.UtcNow = clock.UtcNow.AddDays(1);
        await due.ReloadAsync();
        await tools.ReloadAsync();
        Assert.Equal(-1, due.Items.Single(item => item.ToolId == 1).DaysUntilDue);
        Assert.Equal("Overdue", tools.SelectedToolDetails?.MaintenanceState);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task MaintenanceDue_AddMaintenanceOpensEditorForTheDueTool()
    {
        using var fixture = new Fixture(timeProvider: new MaintenanceTimeProvider(new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero)));
        ConfigureToolAttentionData(fixture, ConsumableTrackingMode.NotTracked);
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        await navigation.NavigateToPageAsync(NavigationPageKey.MaintenanceDue);
        var due = fixture.Services.GetRequiredService<MaintenanceDueViewModel>();
        await due.InitializeAsync();
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        navigation.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(navigation.CurrentPage) && navigation.CurrentPage is MaintenanceEditViewModel)
                opened.TrySetResult();
        };
        due.AddMaintenanceCommand.Execute(Assert.Single(due.Items));
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var editor = Assert.IsType<MaintenanceEditViewModel>(navigation.CurrentPage);
        Assert.Equal(1, editor.ToolId);
        Assert.Null(editor.MaintenanceRecordId);
        Assert.Equal(new DateTime(2026, 10, 24), editor.MaintenanceDate?.Date);
        Assert.False(editor.IsDirty);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    private sealed class MaintenanceTimeProvider : TimeProvider
    {
        public MaintenanceTimeProvider(
            DateTimeOffset utcNow,
            int offsetHours = 0)
        {
            UtcNow = utcNow;
            LocalTimeZone = TimeZoneInfo.CreateCustomTimeZone(
                "Maintenance test zone", TimeSpan.FromHours(offsetHours), "Maintenance test zone", "Maintenance test zone");
        }

        public DateTimeOffset UtcNow { get; set; }
        public override DateTimeOffset GetUtcNow() => UtcNow;
        public override TimeZoneInfo LocalTimeZone { get; }
    }

    [Fact]
    public async Task StorageLocations_FreshCatalogSharesRenamesDeactivatesAndSafelyRemovesAssignments()
    {
        using var fixture = new Fixture(seedInventory: false);
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.WorkshopLookups));
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.Same(manager, navigation.CurrentPage);
        Assert.Empty(manager.Values);
        manager.Name = "  Bench  ";
        manager.Description = "  Beside the window  ";
        manager.SortOrderText = "-5";
        await manager.SaveCommand.ExecuteAsync(null);
        var location = Assert.Single(manager.Values);
        Assert.Equal("Bench", location.Name);
        Assert.Equal("Beside the window", location.Description);
        Assert.Equal(-5, location.SortOrder);
        Assert.True(location.IsActive);

        var tool = services.GetRequiredService<ToolEditViewModel>();
        var consumable = services.GetRequiredService<ConsumableEditViewModel>();
        Assert.True(await tool.StartNewAsync());
        Assert.True(await consumable.StartNewAsync());
        tool.Name = "New tool";
        tool.SelectedCategory = tool.Categories.First();
        tool.SelectedStorageLocation = tool.StorageLocations.Single();
        consumable.Name = "New consumable";
        consumable.SelectedCategory = consumable.Categories.First();
        consumable.SelectedStorageLocation = consumable.StorageLocations.Single();
        await consumable.SelectPhotoCommand.ExecuteAsync(null);
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.True(await tool.CanLeaveAsync(fixture.Dialogs, "save the test tool"));
        Assert.True(await consumable.CanLeaveAsync(fixture.Dialogs, "save the test consumable"));

        var factory = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>();
        using (var db = factory.CreateDbContext())
        {
            Assert.Equal(location.Id, db.Tools.Single().StorageLocationId);
            Assert.Equal(location.Id, db.Consumables.Single().StorageLocationId);
            Assert.Single(db.ConsumablePhotos);
            db.ToolMaintenanceRecords.Add(new ToolMaintenanceRecord
            {
                ToolId = tool.ToolId!.Value, MaintenanceDate = new DateOnly(2026, 10, 1),
                MaintenanceType = MaintenanceType.Cleaning, Description = "Keep history"
            });
            db.ToolConsumables.Add(new ToolConsumable
            {
                ToolId = tool.ToolId.Value, ConsumableId = consumable.ConsumableId!.Value,
                RelationshipType = ToolConsumableRelationshipType.Required
            });
            db.SaveChanges();
        }

        var tools = services.GetRequiredService<ToolsListViewModel>();
        var consumables = services.GetRequiredService<ConsumablesListViewModel>();
        await Task.WhenAll(tools.ReloadAsync(), consumables.ReloadAsync());
        tools.SelectedStorageLocationFilter = tools.StorageLocations.Single();
        consumables.SelectedStorageLocationFilter = consumables.StorageLocations.Single();
        tool.Notes = "Unsaved tool memo";
        consumable.Notes = "Unsaved consumable memo";
        manager.Name = "Workbench";
        manager.Description = "Updated description";
        manager.SortOrderText = "7";
        manager.IsActive = false;
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Workbench", tool.SelectedStorageLocation!.Name);
        Assert.False(tool.SelectedStorageLocation.IsActive);
        Assert.Contains("inactive", tool.SelectedStorageLocation.DisplayName);
        Assert.Equal(tool.SelectedStorageLocation, consumable.SelectedStorageLocation);
        Assert.Equal(7, tool.SelectedStorageLocation.SortOrder);
        Assert.Equal("Updated description", tool.SelectedStorageLocation.Description);
        Assert.Equal(location.Id, tools.SelectedStorageLocationFilter!.Id);
        Assert.Equal(location.Id, consumables.SelectedStorageLocationFilter!.Id);
        Assert.False(tools.SelectedStorageLocationFilter.IsActive);
        Assert.False(consumables.SelectedStorageLocationFilter.IsActive);
        Assert.Equal("Unsaved tool memo", tool.Notes);
        Assert.Equal("Unsaved consumable memo", consumable.Notes);
        Assert.True(tool.IsDirty);
        Assert.True(consumable.IsDirty);

        // Reopening an assigned inactive location must use its real metadata.
        Assert.True(await tool.LoadForEditAsync(tool.ToolId!.Value));
        Assert.True(await consumable.LoadForEditAsync(consumable.ConsumableId!.Value));
        Assert.False(tool.SelectedStorageLocation!.IsActive);
        Assert.False(consumable.SelectedStorageLocation!.IsActive);
        manager.SearchText = "DESCRIPTION";
        Assert.Single(manager.Values);
        manager.SearchText = "missing";
        Assert.Empty(manager.Values);
        manager.SearchText = null;
        manager.SelectedValue = manager.Values.Single();
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.Single(manager.Values); // confirmation defaults to Cancel
        fixture.Dialogs.Confirm = true;
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.Contains("clears its assignments", fixture.Dialogs.LastConfirmation);
        Assert.Contains("Inventory records will not be deleted", fixture.Dialogs.LastConfirmation);
        Assert.Empty(manager.Values);
        Assert.Null(tool.SelectedStorageLocation);
        Assert.Null(consumable.SelectedStorageLocation);
        Assert.Empty(tools.StorageLocations);
        Assert.Empty(consumables.StorageLocations);
        Assert.Null(tools.SelectedStorageLocationFilter);
        Assert.Null(consumables.SelectedStorageLocationFilter);
        using var verification = factory.CreateDbContext();
        Assert.Null(Assert.Single(verification.Tools).StorageLocationId);
        Assert.Null(Assert.Single(verification.Consumables).StorageLocationId);
        Assert.Single(verification.ToolMaintenanceRecords);
        Assert.Single(verification.ToolConsumables);
        Assert.Single(verification.ConsumablePhotos);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData("Tool", true)]
    [InlineData("Tool", false)]
    [InlineData("Consumable", true)]
    [InlineData("Consumable", false)]
    public async Task StorageLocations_ReturnPreservesDraftAndSelectsNewLocation(string kind, bool isNew)
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        if (isNew) Assert.True(await fixture.StartNewAsync(kind));
        else await fixture.LoadAsync(kind);
        var editor = fixture.Editor(kind);
        var owner = NavigationPageKey.Inventory;
        navigation.SelectedItem = navigation.WorkshopItems.Single(item => item.PageKey == owner);
        navigation.CurrentPage = editor;
        var preciseAmount = 12.345678m.ToString(CultureInfo.CurrentCulture);
        if (editor is ToolEditViewModel tool)
        {
            tool.Name = "Draft tool";
            tool.Notes = "Uncommitted **memo**";
            tool.CostUsdText = preciseAmount;
        }
        else
        {
            var consumable = (ConsumableEditViewModel)editor;
            consumable.Name = "Draft consumable";
            consumable.Notes = "Uncommitted **memo**";
            consumable.CurrentQuantityText = preciseAmount;
            await consumable.SelectPhotoCommand.ExecuteAsync(null);
        }
        Assert.True(await navigation.OpenStorageLocationsAsync());
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.Same(manager, navigation.CurrentPage);
        Assert.True(manager.ReturnsToEditor);
        manager.Name = "New drawer";
        await manager.SaveCommand.ExecuteAsync(null);
        var location = Assert.Single(manager.Values);
        // Navigation and close must still protect the suspended draft.
        Assert.False(await navigation.NavigateToPageAsync(NavigationPageKey.Kits));
        Assert.False(await navigation.CanCloseAsync());
        Assert.Same(manager, navigation.CurrentPage);
        Assert.True(await navigation.ReturnFromStorageLocationsAsync());
        Assert.Same(editor, navigation.CurrentPage);
        Assert.Equal(owner, navigation.SelectedItem!.PageKey);
        Assert.True(editor.IsDirty);
        if (editor is ToolEditViewModel returnedTool)
        {
            Assert.Equal("Draft tool", returnedTool.Name);
            Assert.Equal("Uncommitted **memo**", returnedTool.Notes);
            Assert.Equal(preciseAmount, returnedTool.CostUsdText);
            Assert.Equal(location.Id, returnedTool.SelectedStorageLocation!.Id);
        }
        else
        {
            var returnedConsumable = (ConsumableEditViewModel)editor;
            Assert.Equal("Draft consumable", returnedConsumable.Name);
            Assert.Equal("Uncommitted **memo**", returnedConsumable.Notes);
            Assert.Equal(preciseAmount, returnedConsumable.CurrentQuantityText);
            Assert.Equal(location.Id, returnedConsumable.SelectedStorageLocation!.Id);
            Assert.True(returnedConsumable.CanRemovePhoto);
        }
        // Returning must not accept a new clean baseline or save inventory implicitly.
        Assert.False(await navigation.NavigateToPageAsync(NavigationPageKey.Kits));
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task StorageLocations_PendingDeleteBlocksDepartureAndRechecksSelection()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        Assert.True(await navigation.OpenStorageLocationsAsync());
        var manager = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        manager.Name = "Bench";
        await manager.SaveCommand.ExecuteAsync(null);
        manager.NewValueCommand.Execute(null);
        manager.Name = "Drawer";
        await manager.SaveCommand.ExecuteAsync(null);
        manager.SelectedValue = manager.Values.First();
        var confirmation = new TaskCompletionSource<bool>();
        fixture.Dialogs.ConfirmOverride = () => confirmation.Task;
        var deletion = manager.DeleteCommand.ExecuteAsync(null);
        Assert.True(manager.IsBusy);
        Assert.False(manager.SaveCommand.CanExecute(null));
        Assert.False(manager.RefreshCommand.CanExecute(null));
        Assert.False(manager.NewValueCommand.CanExecute(null));
        Assert.False(manager.CloseCommand.CanExecute(null));
        Assert.False(await navigation.NavigateToPageAsync(NavigationPageKey.Kits));
        Assert.False(await navigation.CanCloseAsync());
        manager.SelectedValue = manager.Values.Last();
        confirmation.SetResult(true);
        await deletion;
        Assert.False(manager.IsBusy);
        Assert.Equal(2, manager.Values.Count);
        var lookups = fixture.Services.GetRequiredService<IWorkshopLookupService>();
        Assert.Equal(2, (await lookups.ListAsync(WorkshopLookupType.StorageLocation)).Count);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StorageLocations_LateOpenCannotResumeAnEndedEditor(bool closeApplication)
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var editor = await fixture.LoadAsync("Tool");
        navigation.SelectedItem = navigation.WorkshopItems.Single(item => item.PageKey == NavigationPageKey.Inventory);
        navigation.CurrentPage = editor;
        var pending = new TaskCompletionSource<IReadOnlyList<WorkshopLookupValueDto>>();
        fixture.WorkshopLookups.Overrides["ListAsync"] = (_, _) => pending.Task;
        var opening = navigation.OpenStorageLocationsAsync();
        if (closeApplication) Assert.True(await navigation.CanCloseAsync());
        else Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Kits));
        pending.SetResult([]);
        Assert.False(await opening);
        Assert.False(editor.IsSessionReady);
        Assert.IsNotType<WorkshopLookupsViewModel>(navigation.CurrentPage);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task StorageLocations_ValidationOrderingAndInactiveNewDraftChoices()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        _ = services.GetRequiredService<NavigationViewModel>();
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.True(await manager.InitializeAsync());
        manager.SortOrderText = "1.5";
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.True(manager.HasNameValidationMessage);
        Assert.True(manager.HasSortOrderValidationMessage);
        Assert.Empty(manager.Values);
        manager.Name = "Cabinet";
        manager.SortOrderText = "10";
        manager.Description = new string('x', 1001);
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.True(manager.HasDescriptionValidationMessage);
        manager.Description = "Upper shelf";
        await manager.SaveCommand.ExecuteAsync(null);
        var cabinetId = manager.SelectedValue!.Id;
        manager.NewValueCommand.Execute(null);
        manager.Name = "  cABINET  ";
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.True(manager.HasNameValidationMessage);
        Assert.Single(manager.Values);
        manager.Name = "Drawer";
        manager.SortOrderText = "-1";
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "Drawer", "Cabinet" }, manager.Values.Select(value => value.Name));
        manager.Name = "CABINET";
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.True(manager.HasNameValidationMessage);
        manager.SelectedValue = manager.Values.Single(value => value.Id == cabinetId);
        manager.IsActive = false;
        await manager.SaveCommand.ExecuteAsync(null);
        Assert.True(await services.GetRequiredService<ToolEditViewModel>().StartNewAsync());
        Assert.True(await services.GetRequiredService<ConsumableEditViewModel>().StartNewAsync());
        Assert.DoesNotContain(services.GetRequiredService<ToolEditViewModel>().StorageLocations, value => value.Id == cabinetId);
        Assert.DoesNotContain(services.GetRequiredService<ConsumableEditViewModel>().StorageLocations, value => value.Id == cabinetId);
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        db.StorageLocations.Add(new StorageLocation { Name = "cabinet" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Empty(fixture.Dialogs.Errors);
    }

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
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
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
        Assert.Equal(InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.False(fixture.Services.GetRequiredService<KitEditViewModel>().IsSessionReady);

        pending = new TaskCompletionSource<ModelKitDetailsDto?>();
        first = navigation.OpenKitAsync(1);
        // Selecting the still-visible source page also cancels the pending editor.
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        pending.SetResult(oldResult);
        Assert.False(await first);
        Assert.Equal(InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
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
            ExchangeRateUpdatedAt = new TestTimeProvider().GetUtcNow()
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
        Assert.Equal(InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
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

    [Theory]
    [InlineData(ConsumableTrackingMode.ExactQuantity, false)]
    [InlineData(ConsumableTrackingMode.ExactQuantity, true)]
    [InlineData(ConsumableTrackingMode.ApproximateLevel, false)]
    [InlineData(ConsumableTrackingMode.ApproximateLevel, true)]
    public async Task Tools_ReturnReloadsLinkedStockWithoutManualRefresh(
        ConsumableTrackingMode mode, bool guardedSave)
    {
        using var fixture = new Fixture();
        ConfigureToolAttentionData(fixture, mode);
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        tools.SearchText = "Tool";
        tools.SelectedCategoryFilter = tools.Categories.Single(value => value.Name == tools.Tools.Single().Category);
        tools.SelectedStatusFilter = tools.Statuses.Single(value => value.Status == ToolStatus.Available);
        tools.SelectedSortOption = tools.SortOptions.Single(value => value.Field == ToolSortField.NextMaintenanceDate);
        tools.SortDescending = true;
        await tools.ReloadAsync();
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        Assert.False(tools.HasRequiredStockShortages);
        Assert.Equal("All required materials are in stock.", tools.RequiredStockSummaryText);
        var categoryId = tools.SelectedCategoryFilter.Id;

        // Fail if refreshing Tools regresses to complete inventory/entity graph reads.
        foreach (var method in new[] { "ListToolsAsync", "GetToolAsync", "ListMaintenanceRecordsAsync", "ListToolConsumablesAsync" })
            fixture.Workshop.Overrides[method] = (_, _) => throw new InvalidOperationException("Use projected reads.");

        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Consumables));
        if (guardedSave)
        {
            var editor = (ConsumableEditViewModel)await fixture.LoadAsync("Consumable");
            navigation.CurrentPage = editor;
            if (mode == ConsumableTrackingMode.ExactQuantity) editor.CurrentQuantityText = "0";
            else editor.SelectedApproximateLevel = editor.ApproximateLevels.Single(value => value.ApproximateLevel == ConsumableApproximateLevel.Empty);
            fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        }
        else
        {
            var consumables = services.GetRequiredService<ConsumablesListViewModel>();
            await consumables.OpenConsumableDetailsAsync(1);
            if (mode == ConsumableTrackingMode.ExactQuantity)
            {
                consumables.SetQuantityText = "0";
                await consumables.SetQuantityCommand.ExecuteAsync(null);
            }
            else
            {
                consumables.SelectedQuickApproximateLevel = consumables.ApproximateLevels.Single(value => value.ApproximateLevel == ConsumableApproximateLevel.Empty);
                await consumables.SetApproximateLevelCommand.ExecuteAsync(null);
            }
        }

        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        Assert.Equal(InventoryScope.Tools, Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.Equal(1, tools.SelectedTool?.Id);
        Assert.Equal(1, tools.SelectedToolDetails?.Id);
        Assert.True(tools.HasRequiredStockShortages);
        Assert.Equal("1 out of stock", tools.RequiredStockSummaryText);
        Assert.Equal(ConsumableStockState.OutOfStock, Assert.Single(tools.RequiredConsumables).Relationship.StockState);
        Assert.Equal("Tool", tools.SearchText);
        Assert.Equal(categoryId, tools.SelectedCategoryFilter?.Id);
        Assert.Equal(ToolStatus.Available, tools.SelectedStatusFilter?.Status);
        Assert.Equal(ToolSortField.NextMaintenanceDate, tools.SelectedSortOption?.Field);
        Assert.True(tools.SortDescending);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_RelationshipRemovalAndMaintenanceDeletionRefreshSelectedDetails()
    {
        using var fixture = new Fixture();
        ConfigureToolAttentionData(fixture, ConsumableTrackingMode.ExactQuantity);
        var services = fixture.Services;
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await tools.InitializeAsync();
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        Assert.True(tools.SelectedToolDetails!.NeedsMaintenanceAttention);
        fixture.Dialogs.Confirm = true;
        await tools.RemoveConsumableRelationshipCommand.ExecuteAsync(Assert.Single(tools.RequiredConsumables));
        Assert.Equal("No required materials linked.", tools.RequiredStockSummaryText);
        Assert.False(tools.HasRequiredStockShortages);
        Assert.Equal(1, tools.SelectedTool?.Id);
        await tools.DeleteMaintenanceCommand.ExecuteAsync(Assert.Single(tools.MaintenanceHistory));
        Assert.Equal(1, tools.SelectedTool?.Id);
        Assert.Equal(1, tools.SelectedToolDetails?.Id);
        Assert.False(tools.SelectedToolDetails!.NeedsMaintenanceAttention);
        Assert.Equal("No Schedule", tools.SelectedToolDetails.MaintenanceState);
        Assert.Empty(tools.MaintenanceHistory);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_ReturnReflectsReverseRelationshipEditAndConsumableDeletion()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        var relationship = Assert.Single(tools.RequiredConsumables).Relationship;
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Consumables));
        var editor = services.GetRequiredService<ToolConsumableRelationshipEditViewModel>();
        Assert.True(await editor.StartEditAsync(relationship, RelationshipEditorOrigin.Consumable));
        navigation.CurrentPage = editor;
        editor.SelectedRelationshipType = editor.RelationshipTypes.Single(value => value.RelationshipType == ToolConsumableRelationshipType.Recommended);
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        Assert.Empty(tools.RequiredConsumables);
        Assert.Single(tools.RecommendedConsumables);
        Assert.Equal(1, tools.SelectedTool?.Id);

        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Consumables));
        var consumables = services.GetRequiredService<ConsumablesListViewModel>();
        await consumables.ReloadAsync();
        fixture.Dialogs.Confirm = true;
        await consumables.DeleteCommand.ExecuteAsync(Assert.Single(consumables.Consumables));
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Tools));
        Assert.Empty(tools.RecommendedConsumables);
        Assert.True(tools.HasNoConsumableRelationships);
        Assert.Equal(1, tools.SelectedToolDetails?.Id);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_ActivePresetCanBeRemovedWithoutChangingFiltersOrSort()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            var tool = db.Tools.Single();
            tool.IsFavorite = true;
            db.Tools.Add(new Tool { Name = "Retired Tool", ToolCategoryId = tool.ToolCategoryId, Quantity = 1, Status = ToolStatus.Retired, Condition = ToolCondition.Good, IsFavorite = true });
            db.SaveChanges();
        }
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await tools.ShowActiveToolsAsync();
        Assert.True(tools.ActiveOnly);
        Assert.Single(tools.Tools);
        tools.SearchText = "Tool";
        tools.FavoritesOnly = true;
        tools.SelectedSortOption = tools.SortOptions.Single(value => value.Field == ToolSortField.Condition);
        tools.SortDescending = true;
        await tools.ReloadAsync();
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        tools.ClearActiveToolsFilterCommand.Execute(null);
        await tools.ReloadAsync();
        Assert.False(tools.ActiveOnly);
        Assert.Equal(2, tools.Tools.Count);
        Assert.Equal("Tool", tools.SearchText);
        Assert.True(tools.FavoritesOnly);
        Assert.True(tools.SortDescending);
        Assert.Equal(ToolSortField.Condition, tools.SelectedSortOption?.Field);
        Assert.Equal(1, tools.SelectedTool?.Id);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_RefreshKeepsLatestSelectionAndRejectsObsoleteDetails()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.Tools.Add(new Tool { Id = 2, Name = "Second Tool", ToolCategoryId = db.Tools.Single().ToolCategoryId, Quantity = 1, Status = ToolStatus.Available, Condition = ToolCondition.Good });
            db.SaveChanges();
        }
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await tools.InitializeAsync();
        var service = (IWorkshopService)fixture.Workshop.Target;
        var oldDetails = await service.GetToolDetailsAsync(1);
        var pendingDetails = new TaskCompletionSource<ToolDetailsDto?>();
        fixture.Workshop.Overrides["GetToolDetailsAsync"] = (_, args) => (int)args[0]! == 1
            ? pendingDetails.Task : service.GetToolDetailsAsync((int)args[0]!);
        var obsolete = tools.ViewDetailsCommand.ExecuteAsync(tools.Tools.Single(value => value.Id == 1));
        var rows = await service.ListToolItemsAsync();
        var pendingRows = new TaskCompletionSource<IReadOnlyList<ToolListItemDto>>();
        fixture.Workshop.Overrides["ListToolItemsAsync"] = (_, _) => pendingRows.Task;
        var refresh = tools.ReloadAsync();
        tools.SelectedTool = tools.Tools.Single(value => value.Id == 2);
        pendingRows.SetResult(rows);
        await refresh;
        pendingDetails.SetResult(oldDetails);
        await obsolete;
        Assert.Equal(2, tools.SelectedTool?.Id);
        Assert.Equal(2, tools.SelectedToolDetails?.Id);
        Assert.Empty(tools.RequiredConsumables);
        Assert.Empty(tools.MaintenanceHistory);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_LookupMutationRefreshesSelectedDetailsAndRetainsFilter()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        int manufacturerId;
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            manufacturerId = db.Manufacturers.First().Id;
            db.Tools.Single().ManufacturerId = manufacturerId;
            db.Consumables.Single().ManufacturerId = manufacturerId;
            db.SaveChanges();
        }
        _ = services.GetRequiredService<NavigationViewModel>();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await tools.InitializeAsync();
        tools.SelectedManufacturerFilter = tools.Manufacturers.Single(value => value.Id == manufacturerId);
        await tools.ReloadAsync();
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        var lookups = services.GetRequiredService<LookupsViewModel>();
        lookups.SelectedLookupType = lookups.LookupTypes.Single(value => value.LookupType == LookupType.Manufacturer);
        await lookups.InitializeAsync();
        lookups.SelectedLookupValue = lookups.LookupValues.Single(value => value.Id == manufacturerId);
        lookups.EditName = "Updated maker";
        await lookups.SaveSelectedCommand.ExecuteAsync(null);
        Assert.Equal(1, tools.SelectedTool?.Id);
        Assert.Equal(manufacturerId, tools.SelectedManufacturerFilter?.Id);
        Assert.Equal("Updated maker", tools.SelectedToolDetails?.Manufacturer);
        Assert.Equal("Updated maker", Assert.Single(tools.RequiredConsumables).ConsumableManufacturer);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Tools_ReloadKeepsInactiveCategoryAndExternalDetailsUntilSelectionIsFilteredOut()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var tools = services.GetRequiredService<ToolsListViewModel>();
        await tools.InitializeAsync();
        tools.SelectedCategoryFilter = tools.Categories.Single(value => value.Name == tools.Tools.Single().Category);
        await tools.ReloadAsync();
        await tools.ViewDetailsCommand.ExecuteAsync(Assert.Single(tools.Tools));
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            var category = db.ToolCategories.Single(value => value.Id == tools.SelectedCategoryFilter.Id);
            category.Name = "Historical category";
            category.IsActive = false;
            db.SaveChanges();
        }
        await tools.ReloadAsync();
        Assert.Equal("Historical category", tools.SelectedCategoryFilter?.Name);
        Assert.Equal("Historical category", tools.SelectedToolDetails?.Category);
        Assert.Equal(1, tools.SelectedTool?.Id);

        tools.SearchText = "no matches";
        await tools.ReloadAsync();
        Assert.Null(tools.SelectedTool);
        Assert.Null(tools.SelectedToolDetails);
        Assert.Empty(tools.RequiredConsumables);
        Assert.Empty(tools.MaintenanceHistory);
        // Direct relationship navigation can open a tool outside the retained filters.
        await tools.OpenToolDetailsAsync(1);
        await tools.ReloadAsync();
        Assert.Null(tools.SelectedTool);
        Assert.Equal(1, tools.SelectedToolDetails?.Id);
        Assert.Single(tools.RequiredConsumables);
        Assert.Equal("no matches", tools.SearchText);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    private static void ConfigureToolAttentionData(Fixture fixture, ConsumableTrackingMode mode)
    {
        using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        var consumable = db.Consumables.Single();
        consumable.TrackingMode = mode;
        consumable.CurrentQuantity = 5;
        consumable.MinimumQuantity = 2;
        consumable.QuantityUnit = ConsumableQuantityUnit.Pieces;
        consumable.ApproximateLevel = ConsumableApproximateLevel.Full;
        db.Tools.Single().IsMaintenanceTrackingEnabled = true;
        // Any future local date remains overdue; no reliance on the active catalog or wall-clock date.
        db.ToolMaintenanceRecords.Single().MaintenanceDate = new DateOnly(2000, 1, 1);
        db.ToolMaintenanceRecords.Single().NextMaintenanceDate = new DateOnly(2000, 1, 2);
        db.SaveChanges();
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
        private readonly string _root = Path.Combine(Path.GetTempPath(), "StashAndBench.Tests", Guid.NewGuid().ToString("N"));
        public ServiceProvider Services { get; }
        public TestTimeProvider Clock { get; } = new();
        public Dialogs Dialogs { get; } = new();
        public PhotoProcessor Photos { get; } = new();
        public ServiceProxy Kits = null!;
        public ServiceProxy Workshop = null!;
        public ServiceProxy WorkshopLookups = null!;
        public ServiceProxy Conversions = null!;
        public ServiceProxy PhotoReads = null!;
        public Fixture(IImportFileOpenService? importPicker = null, bool seedInventory = true, TimeProvider? timeProvider = null,
            IConsumablePhotoBitmapService? photoBitmaps = null, bool useThumbnailCache = false)
        {
            Directory.CreateDirectory(_root);
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(new StashAndBench.Desktop.Configuration.DesktopSettingsStore(Path.Combine(_root, "desktop-settings.json")));
            services.AddSingleton<TimeProvider>(timeProvider ?? Clock);
            services.AddSingleton(new DatabaseBackupOptions { UseOneDriveWhenAvailable = false, FallbackBackupFolder = Path.Combine(_root, "Backups") });
            services.AddApplication();
            services.AddSingleton<IExchangeRateProvider, MockExchangeRateProvider>();
            services.AddInfrastructure(Path.Combine(_root, "test.db"));
            var photoServiceType = services.Last(item => item.ServiceType == typeof(IConsumablePhotoService)).ImplementationType!;
            services.AddSingleton<IConsumablePhotoService>(sp => ServiceProxy.Wrap(
                (IConsumablePhotoService)ActivatorUtilities.CreateInstance(sp, photoServiceType), out PhotoReads));
            services.AddSingleton<IModelKitService>(sp => ServiceProxy.Wrap<IModelKitService>(ActivatorUtilities.CreateInstance<ModelKitService>(sp), out Kits));
            services.AddSingleton<IWorkshopService>(sp => ServiceProxy.Wrap<IWorkshopService>(ActivatorUtilities.CreateInstance<WorkshopService>(sp), out Workshop));
            services.AddSingleton<IWorkshopLookupService>(sp => ServiceProxy.Wrap<IWorkshopLookupService>(ActivatorUtilities.CreateInstance<WorkshopLookupService>(sp), out WorkshopLookups));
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
            services.AddSingleton<IConsumablePhotoBitmapService>(photoBitmaps ?? new PhotoBitmaps());
            if (useThumbnailCache) services.AddSingleton<IConsumableThumbnailCache, ConsumableThumbnailCache>();
            foreach (var type in typeof(PageViewModelBase).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(PageViewModelBase).IsAssignableFrom(t)))
                services.AddSingleton(type);
            services.AddSingleton<NavigationViewModel>();
            Services = services.BuildServiceProvider();
            Services.GetRequiredService<StashAndBenchDatabaseInitializer>().Initialize();
            if (!seedInventory) return;
            using var db = Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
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
        public string? LastConfirmation { get; private set; }
        public Func<Task<bool>>? ConfirmOverride { get; set; }
        public Task<UnsavedChangesChoice> UnsavedChangesAsync(string action) => Task.FromResult(Choice);
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel")
        {
            LastConfirmation = message;
            return ConfirmOverride?.Invoke() ?? Task.FromResult(Confirm);
        }
        public Task ShowErrorAsync(string title, string message) { Errors.Add(title); return Task.CompletedTask; }
    }
    private sealed class Themes : IApplicationThemeService
    {
        public IReadOnlyList<ApplicationThemeOption> AvailableThemes => [];
        public ApplicationTheme CurrentTheme => default;
        public void ApplyConfiguredTheme() { }
        public StashAndBench.Desktop.Configuration.SettingsPersistenceResult ApplyTheme(ApplicationTheme theme) => StashAndBench.Desktop.Configuration.SettingsPersistenceResult.Saved;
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
