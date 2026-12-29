using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    [Fact]
    public async Task Inventory_CombinesProjectionsAndKeepsMatchingIdTypesSeparate()
    {
        using var fixture = new Fixture();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        await inventory.ActivateAsync(InventoryScope.All);
        Assert.Equal(["Consumable", "Tool"], inventory.Rows.Select(row => row.Name));
        var tool = new InventoryKey(InventoryScope.Tools, 1);
        var material = new InventoryKey(InventoryScope.Materials, 1);
        Assert.True(await inventory.OpenAsync(tool));
        Assert.Equal("Tool", inventory.Tools.SelectedToolDetails?.Name);
        Assert.True(await inventory.OpenAsync(material));
        Assert.Null(inventory.Tools.SelectedToolDetails);
        Assert.Equal("Consumable", inventory.Materials.SelectedConsumableDetails?.Name);

        inventory.Descending = true;
        await inventory.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["Tool", "Consumable"], inventory.Rows.Select(row => row.Name));
        Assert.Equal(material, inventory.Selected?.Key);
        inventory.SearchText = "Tool";
        await inventory.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(tool, Assert.Single(inventory.Rows).Key);
        Assert.Null(inventory.Selected);
        Assert.Null(inventory.Displayed);
        Assert.Null(inventory.Materials.SelectedConsumableDetails);
        Assert.True(await inventory.OpenAsync(material));
        Assert.True(inventory.OutsideFilters);
        Assert.Equal("Tool", inventory.SearchText);
    }

    [Fact]
    public async Task Inventory_ScopeSwitchKeepsSharedSearchAndSelectionWithoutMixingCategories()
    {
        using var fixture = new Fixture();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        inventory.SearchText = "o";
        await inventory.ActivateAsync(InventoryScope.All);
        Assert.Equal(2, inventory.Rows.Count);
        var key = new InventoryKey(InventoryScope.Tools, 1);
        Assert.True(await inventory.OpenAsync(key));
        await inventory.ActivateAsync(InventoryScope.Tools, true);
        Assert.Equal("o", inventory.Tools.SearchText);
        Assert.Equal(key.Id, inventory.Tools.SelectedTool?.Id);
        inventory.Tools.SelectedCategoryFilter = inventory.Tools.Categories.First();
        await inventory.ActivateAsync(InventoryScope.All, true);
        Assert.Equal(2, inventory.Rows.Count);
        Assert.Equal(key, inventory.Selected?.Key);
        await inventory.ActivateAsync(InventoryScope.Materials, true);
        Assert.Null(inventory.Materials.SelectedCategoryFilter);
        Assert.Single(inventory.Materials.Consumables);
        Assert.Equal("o", inventory.Materials.SearchText);
    }

    [Fact]
    public async Task Inventory_DelayedOrFailedQueryCannotPublishPartialResults()
    {
        using var fixture = new Fixture();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        await inventory.ActivateAsync(InventoryScope.All);
        var original = inventory.Rows;
        var delayed = new TaskCompletionSource<IReadOnlyList<ToolListItemDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var method = nameof(IWorkshopService.ListToolItemsAsync);
        fixture.Workshop.Overrides[method] = (_, _) => delayed.Task;
        var first = inventory.ActivateAsync(InventoryScope.All);
        Assert.Same(original, inventory.Rows);
        fixture.Workshop.Overrides.Remove(method);
        inventory.SearchText = "Tool";
        await inventory.RefreshCommand.ExecuteAsync(null);
        delayed.SetException(new InvalidOperationException());
        await first;
        Assert.Empty(fixture.Dialogs.Errors);
        Assert.Equal("Tool", Assert.Single(inventory.Rows).Name);
        fixture.Workshop.Overrides[method] = (_, _) => Task.FromException<IReadOnlyList<ToolListItemDto>>(new InvalidOperationException());
        inventory.SearchText = null;
        await inventory.RefreshCommand.ExecuteAsync(null);
        Assert.Single(fixture.Dialogs.Errors);
        Assert.Equal("Tool", Assert.Single(inventory.Rows).Name);
        fixture.Workshop.Overrides.Remove(method);
        await inventory.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(2, inventory.Rows.Count);
    }

    private static async Task WaitForPageAsync(NavigationViewModel navigation, PageViewModelBase page, Action navigate)
    {
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(navigation.CurrentPage) && navigation.CurrentPage == page)
                opened.TrySetResult();
        }
        navigation.PropertyChanged += Check;
        try
        {
            navigate();
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally { navigation.PropertyChanged -= Check; }
    }

    [Fact]
    public async Task Inventory_SevenSummaryShortcutsClearOldFiltersAndMatchCounts()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        var due = fixture.Services.GetRequiredService<MaintenanceDueViewModel>();
        var summary = fixture.Services.GetRequiredService<SummaryViewModel>();
        Assert.Equal([NavigationPageKey.Inventory, NavigationPageKey.MaintenanceDue, NavigationPageKey.WorkshopLookups],
            navigation.WorkshopItems.Select(item => item.PageKey));
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Inventory));
        Assert.Equal(InventoryScope.All, inventory.Scope);
        await navigation.NavigateToPageAsync(NavigationPageKey.Summary);
        foreach (var (command, scope, count) in new[]
        {
            (summary.OpenActiveToolsCommand, InventoryScope.Tools, summary.ActiveToolCount),
            (summary.OpenBrokenToolsCommand, InventoryScope.Tools, summary.BrokenToolCount),
            (summary.OpenLowStockConsumablesCommand, InventoryScope.Materials, summary.LowStockConsumableCount),
            (summary.OpenOutOfStockConsumablesCommand, InventoryScope.Materials, summary.OutOfStockConsumableCount),
            (summary.OpenExpiredConsumablesCommand, InventoryScope.Materials, summary.ExpiredConsumableCount),
            (summary.OpenExpiringSoonConsumablesCommand, InventoryScope.Materials, summary.ExpiringSoonConsumableCount)
        })
        {
            inventory.Tools.SearchText = inventory.Materials.SearchText = "excluded";
            await WaitForPageAsync(navigation, inventory, () => command.Execute(null));
            Assert.Equal(scope, inventory.Scope);
            Assert.True(string.IsNullOrEmpty(inventory.IsTools ? inventory.Tools.SearchText : inventory.Materials.SearchText));
            Assert.Equal(count, inventory.IsTools ? inventory.Tools.Tools.Count : inventory.Materials.Consumables.Count);
            await navigation.NavigateToPageAsync(NavigationPageKey.Summary);
        }
        due.SelectedStateFilter = due.States.First();
        await WaitForPageAsync(navigation, due, () => summary.OpenMaintenanceDueCommand.Execute(null));
        Assert.Null(due.SelectedStateFilter);
        Assert.Equal(summary.MaintenanceDueToolCount, due.Items.Count);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Inventory_SaveOpensNewItemOutsideSearchAndRelatedBackKeepsTheMixedScope()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        var editor = fixture.Services.GetRequiredService<ToolEditViewModel>();
        await navigation.NavigateToPageAsync(NavigationPageKey.Inventory);
        inventory.SearchText = "Consumable";
        await inventory.RefreshCommand.ExecuteAsync(null);
        await WaitForPageAsync(navigation, editor, () => inventory.Tools.NewToolCommand.Execute(null));
        editor.Name = "Airbrush";
        editor.SelectedCategory = editor.Categories.First();
        await WaitForPageAsync(navigation, inventory, () => editor.SaveCommand.Execute(null));
        Assert.Equal("Airbrush", inventory.Tools.SelectedToolDetails?.Name);
        Assert.True(inventory.OutsideFilters);
        Assert.Null(inventory.Selected);
        Assert.True(await navigation.OpenRelatedConsumableAsync(1));
        Assert.Equal(InventoryScope.All, inventory.Scope);
        Assert.Equal(InventoryScope.Materials, inventory.Selected?.Key.Kind);
        Assert.True(await navigation.ReturnToRelationshipOriginAsync());
        Assert.Equal("Airbrush", inventory.Tools.SelectedToolDetails?.Name);
        Assert.Equal("Consumable", inventory.SearchText);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Inventory_RepeatMaterialWaitsForPhotoAndSavesOnlyOnce()
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        db.StorageLocations.Add(new StorageLocation { Name = "Drawer" });
        await db.SaveChangesAsync();
        Assert.True(await editor.StartNewAsync());
        editor.Name = "Masking tape";
        editor.SelectedCategory = editor.Categories.First();
        editor.SelectedStorageLocation = editor.StorageLocations.Single(item => item.Name == "Drawer");
        var category = editor.SelectedCategory.Id;
        var location = editor.SelectedStorageLocation.Id;
        editor.SelectedTrackingMode = editor.TrackingModes.First(mode => mode.TrackingMode == ConsumableTrackingMode.ExactQuantity);
        editor.CurrentQuantityText = "4";
        editor.Notes = "Narrow";
        var image = new TaskCompletionSource<ProcessedConsumablePhoto>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Photos.Process = (_, _) => image.Task;
        var select = editor.SelectPhotoCommand.ExecuteAsync(null);
        Assert.True(editor.IsProcessingPhoto);
        var repeat = editor.SaveAndAddAnotherCommand.ExecuteAsync(null);
        Assert.False(repeat.IsCompleted);
        await editor.SaveCommand.ExecuteAsync(null);
        image.SetResult(Fixture.Photo());
        await Task.WhenAll(repeat, select);
        var saved = await db.Consumables.SingleAsync(item => item.Name == "Masking tape");
        Assert.NotNull(await fixture.Services.GetRequiredService<IConsumablePhotoService>().GetAsync(saved.Id));
        Assert.Equal(category, editor.SelectedCategory?.Id);
        Assert.Equal(location, editor.SelectedStorageLocation?.Id);
        Assert.True(editor.IsNotTracked);
        Assert.Equal("0", editor.CurrentQuantityText);
        Assert.Empty(editor.Name);
        Assert.Null(editor.Notes);
        Assert.False(editor.HasPhotoChange);
        Assert.Null(editor.PhotoPreview);
        Assert.False(editor.IsDirty);
        await editor.CancelCommand.ExecuteAsync(null);
        Assert.False(editor.IsSessionReady);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Inventory_RepeatToolRejectsInvalidDraftAndDropsInactiveDefaults()
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<ToolEditViewModel>();
        using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        db.StorageLocations.Add(new StorageLocation { Name = "Shelf" });
        await db.SaveChangesAsync();
        Assert.True(await editor.StartNewAsync());
        editor.Name = "Airbrush";
        editor.SelectedCategory = editor.Categories.First();
        editor.SelectedStorageLocation = editor.StorageLocations.Single(item => item.Name == "Shelf");
        editor.IsMaintenanceTrackingEnabled = true;
        editor.QuantityText = "-1";
        await editor.SaveAndAddAnotherCommand.ExecuteAsync(null);
        Assert.Equal("Airbrush", editor.Name);
        Assert.NotNull(editor.QuantityValidationMessage);
        Assert.True(editor.IsDirty);
        editor.QuantityText = "2";
        db.ToolCategories.Single(item => item.Id == editor.SelectedCategory.Id).IsActive = false;
        db.StorageLocations.Single(item => item.Name == "Shelf").IsActive = false;
        await db.SaveChangesAsync();
        await editor.SaveAndAddAnotherCommand.ExecuteAsync(null);
        Assert.Empty(editor.Name);
        Assert.Equal("1", editor.QuantityText);
        Assert.False(editor.IsMaintenanceTrackingEnabled);
        Assert.Null(editor.SelectedCategory);
        Assert.Null(editor.SelectedStorageLocation);
        Assert.False(editor.IsDirty);
        Assert.Single(db.Tools.Where(item => item.Name == "Airbrush"));
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task Inventory_RepeatFailureAfterCommitReturnsSavedIdWithoutAnotherWrite()
    {
        using var fixture = new Fixture();
        var editor = fixture.Services.GetRequiredService<ToolEditViewModel>();
        Assert.True(await editor.StartNewAsync());
        editor.Name = "Airbrush";
        editor.SelectedCategory = editor.Categories.First();
        int? saved = null;
        editor.Saved += (_, id) => saved = id;
        fixture.WorkshopLookups.Overrides[nameof(IWorkshopLookupService.ListAsync)] = (_, _) =>
            throw new InvalidOperationException();
        await editor.SaveAndAddAnotherCommand.ExecuteAsync(null);
        Assert.NotNull(saved);
        Assert.False(editor.IsSessionReady);
        Assert.Single(fixture.Dialogs.Errors);
        fixture.WorkshopLookups.Overrides.Clear();
        Assert.True(await editor.StartNewAsync());
        var rows = await fixture.Services.GetRequiredService<IWorkshopService>().ListToolItemsAsync(new ToolListQuery());
        Assert.Equal(saved, Assert.Single(rows, item => item.Name == "Airbrush").Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Inventory_LinkInDetailsGuardsBothOriginsAndAllowsASecondType(bool fromTool)
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        await navigation.NavigateToPageAsync(NavigationPageKey.Inventory);
        var origin = new InventoryKey(fromTool ? InventoryScope.Tools : InventoryScope.Materials, 1);
        Assert.True(await inventory.OpenAsync(origin));
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        inventory.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(inventory.LinkEditor) && inventory.IsLinking) opened.TrySetResult();
        };
        if (fromTool) inventory.Tools.AddConsumableRelationshipCommand.Execute(null);
        else inventory.Materials.AddToolRelationshipCommand.Execute(null);
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var link = Assert.IsType<ToolConsumableRelationshipEditViewModel>(inventory.LinkEditor);
        Assert.Same(inventory, navigation.CurrentPage);
        Assert.False(inventory.CanBrowse);
        Assert.Empty(link.ConsumableCandidates);
        Assert.Empty(link.ToolCandidates);
        link.Notes = "Optional backup";
        Assert.False(await navigation.CanCloseAsync());
        fixture.Dialogs.Choice = UnsavedChangesChoice.Save;
        Assert.False(await navigation.NavigateToPageAsync(NavigationPageKey.Settings));
        Assert.Same(link, inventory.LinkEditor);
        Assert.Equal(origin, inventory.Displayed);
        Assert.Equal("Optional backup", link.Notes);
        link.SelectedRelationshipType = link.RelationshipTypes.Single(option =>
            option.RelationshipType == ToolConsumableRelationshipType.Recommended);
        await link.RefreshCandidatesCommand.ExecuteAsync(null);
        if (fromTool) link.SelectedConsumableCandidate = Assert.Single(link.ConsumableCandidates);
        else link.SelectedToolCandidate = Assert.Single(link.ToolCandidates);
        Assert.True(await navigation.NavigateToPageAsync(NavigationPageKey.Settings));
        Assert.Null(inventory.LinkEditor);
        Assert.True(inventory.CanBrowse);
        await navigation.NavigateToPageAsync(NavigationPageKey.Inventory);
        Assert.Equal(origin, inventory.Displayed);
        if (fromTool) Assert.Single(inventory.Tools.RecommendedConsumables);
        else Assert.Equal(2, inventory.Materials.RelatedTools.Count);
        using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal(2, db.ToolConsumables.Count());
        Assert.Single(db.ToolConsumables.Where(link => link.Notes == "Optional backup"));
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Inventory_MaintenanceReturnsToFilteredDueListAndRecomputesAfterSave(bool save)
    {
        var clock = new MaintenanceTimeProvider(new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero));
        using var fixture = new Fixture(timeProvider: clock);
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var due = fixture.Services.GetRequiredService<MaintenanceDueViewModel>();
        var editor = fixture.Services.GetRequiredService<MaintenanceEditViewModel>();
        using (var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.Tools.Single().IsMaintenanceTrackingEnabled = true;
            db.ToolMaintenanceRecords.Single().NextMaintenanceDate = new DateOnly(2026, 10, 24);
            await db.SaveChangesAsync();
        }
        await navigation.NavigateToPageAsync(NavigationPageKey.MaintenanceDue);
        due.SelectedMaintenanceTypeFilter = due.MaintenanceTypes.Single(value => value.MaintenanceType == MaintenanceType.Cleaning);
        await due.ReloadAsync();
        await WaitForPageAsync(navigation, editor, () => due.AddMaintenanceCommand.Execute(Assert.Single(due.Items)));
        Assert.Equal(NavigationPageKey.MaintenanceDue, navigation.SelectedWorkshopItem?.PageKey);
        if (save)
        {
            editor.Description = "Cleaned the airbrush";
            editor.NextMaintenanceDate = clock.GetUtcNow().AddDays(31);
            await WaitForPageAsync(navigation, due, () => editor.SaveCommand.Execute(null));
        }
        else await WaitForPageAsync(navigation, due, () => editor.CancelCommand.Execute(null));
        Assert.Equal(MaintenanceType.Cleaning, due.SelectedMaintenanceTypeFilter?.MaintenanceType);
        Assert.Equal(save ? 0 : 1, due.Items.Count);
        Assert.Empty(fixture.Dialogs.Errors);
    }
}
