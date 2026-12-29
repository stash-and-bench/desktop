using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.ViewModels;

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
}
