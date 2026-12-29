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
}
