using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    [Theory]
    [InlineData(WorkshopLookupType.ToolCategory, NavigationPageKey.Tools)]
    [InlineData(WorkshopLookupType.ConsumableCategory, NavigationPageKey.Consumables)]
    public async Task WorkshopLookups_CategoryShortcutOpensItsTypeAndReturnsToItsInventory(
        WorkshopLookupType type, NavigationPageKey inventory)
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.True(await navigation.NavigateToPageAsync(inventory));
        var opened = new TaskCompletionSource();
        navigation.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(navigation.CurrentPage) && navigation.CurrentPage == manager)
                opened.TrySetResult();
        };
        if (type == WorkshopLookupType.ToolCategory)
            services.GetRequiredService<ToolsListViewModel>().ManageCategoriesCommand.Execute(null);
        else services.GetRequiredService<ConsumablesListViewModel>().ManageCategoriesCommand.Execute(null);
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(type, manager.SelectedLookupType.LookupType);
        Assert.Equal(NavigationPageKey.WorkshopLookups, navigation.SelectedWorkshopItem?.PageKey);
        Assert.True(await navigation.ReturnFromStorageLocationsAsync());
        Assert.Equal(NavigationPageKey.Inventory, navigation.SelectedWorkshopItem?.PageKey);
        Assert.Equal(inventory == NavigationPageKey.Tools ? InventoryScope.Tools : InventoryScope.Materials,
            Assert.IsType<InventoryViewModel>(navigation.CurrentPage).Scope);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(WorkshopLookupType.StorageLocation)]
    [InlineData(WorkshopLookupType.ToolCategory)]
    [InlineData(WorkshopLookupType.ConsumableCategory)]
    public async Task WorkshopLookups_SearchCountsAndActivationUseTheSelectedType(WorkshopLookupType type)
    {
        using var fixture = new Fixture(seedInventory: false);
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var manager = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        var navItem = navigation.WorkshopItems.Single(item => item.PageKey == NavigationPageKey.WorkshopLookups);
        Assert.Equal("Lookups", navItem.Label);
        Assert.True(await navigation.OpenWorkshopLookupsAsync(type));
        Assert.Same(manager, navigation.CurrentPage);
        Assert.Equal(3, manager.LookupTypes.Count);
        var option = manager.SelectedLookupType;
        var originalCount = option.ActiveCount;
        var changes = new List<WorkshopLookupType>();
        manager.LookupChanged += changed => { changes.Add(changed); return Task.CompletedTask; };
        manager.NewName = "  Bench reference  ";
        await manager.AddCommand.ExecuteAsync(null);
        var saved = manager.SelectedValue!;
        Assert.Equal("Bench reference", saved.Name);
        Assert.Equal(originalCount + 1, option.ActiveCount);
        Assert.Null(manager.NewName);
        manager.Description = "Upper DRAWER";
        manager.SortOrderText = "-3";
        await manager.SaveCommand.ExecuteAsync(null);
        manager.Name = "Draft name";
        manager.SearchText = "drawer";
        Assert.Single(manager.Values);
        Assert.Equal("Draft name", manager.Name);
        Assert.Equal($"1 shown / {originalCount + 1} total", manager.ResultsText);

        // Activation works on the persisted row, independently of unsaved form fields.
        await manager.DeactivateSelectedCommand.ExecuteAsync(null);
        Assert.True(manager.SelectedValue!.IsActive); // confirmation defaults to Cancel
        fixture.Dialogs.Confirm = true;
        await manager.DeactivateSelectedCommand.ExecuteAsync(null);
        Assert.Equal("Bench reference", manager.SelectedValue!.Name);
        Assert.False(manager.SelectedValue.IsActive);
        Assert.Equal(originalCount, option.ActiveCount);
        Assert.Equal(1, option.InactiveCount);
        manager.ShowInactive = false;
        manager.SearchText = "drawer";
        Assert.Empty(manager.Values);
        Assert.Null(manager.SelectedValue);
        manager.ShowInactive = true;
        manager.SelectedValue = Assert.Single(manager.Values);
        await manager.ReactivateSelectedCommand.ExecuteAsync(null);
        Assert.True(manager.SelectedValue!.IsActive);
        Assert.Equal(0, option.InactiveCount);
        Assert.All(changes, changed => Assert.Equal(type, changed));

        // A type switch clears both selection and draft; no row from the old type is accepted.
        var oldRow = manager.SelectedValue;
        manager.SelectedLookupType = manager.LookupTypes.First(value => value.LookupType != type);
        Assert.Null(manager.SelectedValue);
        Assert.Equal(string.Empty, manager.Name);
        manager.SelectedValue = oldRow;
        Assert.Null(manager.SelectedValue);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkshopLookups_TypeSwitchInvalidatesPendingConfirmation(bool activate)
    {
        using var fixture = new Fixture();
        var manager = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.True(await manager.InitializeAsync(lookupType: WorkshopLookupType.ToolCategory));
        manager.SelectedValue = manager.Values.First();
        var original = manager.SelectedValue;
        var confirmation = new TaskCompletionSource<bool>();
        fixture.Dialogs.ConfirmOverride = () => confirmation.Task;
        var pending = activate ? manager.DeactivateSelectedCommand.ExecuteAsync(null) : manager.DeleteCommand.ExecuteAsync(null);
        Assert.True(manager.IsBusy);
        Assert.False(manager.AddCommand.CanExecute(null));
        manager.SelectedLookupType = manager.LookupTypes.Single(value => value.LookupType == WorkshopLookupType.ConsumableCategory);
        manager.SelectedValue = manager.Values.First();
        var other = manager.SelectedValue;
        confirmation.SetResult(true);
        await pending;
        Assert.Same(other, manager.SelectedValue);
        var service = fixture.Services.GetRequiredService<IWorkshopLookupService>();
        Assert.Equal(original, (await service.ListAsync(WorkshopLookupType.ToolCategory)).Single(value => value.Id == original!.Id));
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(WorkshopLookupType.ToolCategory)]
    [InlineData(WorkshopLookupType.ConsumableCategory)]
    public async Task WorkshopLookups_CategoryMutationsRefreshAssignedDraftsAndBlockReferencedDeletion(WorkshopLookupType type)
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var editor = await fixture.LoadAsync(type == WorkshopLookupType.ToolCategory ? "Tool" : "Consumable");
        var tool = services.GetRequiredService<ToolEditViewModel>();
        var consumable = services.GetRequiredService<ConsumableEditViewModel>();
        var assigned = type == WorkshopLookupType.ToolCategory ? tool.SelectedCategory! : consumable.SelectedCategory!;
        Assert.True(await navigation.OpenWorkshopLookupsAsync(type));
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        manager.SelectedValue = manager.Values.Single(value => value.Id == assigned.Id);
        manager.Name = "Renamed assigned category";
        manager.IsActive = false;
        await manager.SaveCommand.ExecuteAsync(null);
        var updated = type == WorkshopLookupType.ToolCategory ? tool.SelectedCategory! : consumable.SelectedCategory!;
        Assert.Equal(assigned.Id, updated.Id);
        Assert.Equal("Renamed assigned category", updated.Name);
        Assert.False(updated.IsActive);
        Assert.False(editor.IsDirty);
        fixture.Dialogs.Confirm = true;
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.Contains("cannot be deleted", manager.FormValidationMessage);
        Assert.NotNull(manager.SelectedValue);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task WorkshopLookups_CommittedAddRefreshesItsTypeAndPreservesANewerSelectionAfterCancellation()
    {
        using var fixture = new Fixture();
        var manager = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        Assert.True(await manager.InitializeAsync(lookupType: WorkshopLookupType.StorageLocation));
        var locationType = manager.SelectedLookupType;
        var entered = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        WorkshopLookupType? changed = null;
        manager.LookupChanged += async type =>
        {
            changed = type;
            entered.SetResult();
            await release.Task;
        };
        manager.NewName = "Committed location";
        var saving = manager.AddCommand.ExecuteAsync(null);
        await entered.Task;
        Assert.True(manager.IsBusy);
        manager.AddCommand.Cancel();
        manager.SelectedLookupType = manager.LookupTypes.Single(option => option.LookupType == WorkshopLookupType.ToolCategory);
        manager.SelectedValue = manager.Values.First();
        var selection = manager.SelectedValue;
        manager.Name = "Newer category draft";
        release.SetResult();
        await saving;
        Assert.Equal(WorkshopLookupType.StorageLocation, changed);
        Assert.Equal(1, locationType.ActiveCount);
        Assert.Same(selection, manager.SelectedValue);
        Assert.Equal("Newer category draft", manager.Name);
        Assert.False(manager.IsBusy);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task WorkshopLookups_ReturnFromAnotherTypeDoesNotAssignACategoryAsALocation()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var navigation = services.GetRequiredService<NavigationViewModel>();
        Assert.True(await fixture.StartNewAsync("Tool"));
        var editor = services.GetRequiredService<ToolEditViewModel>();
        navigation.SelectedItem = navigation.WorkshopItems.Single(item => item.PageKey == NavigationPageKey.Inventory);
        navigation.CurrentPage = editor;
        editor.Name = "Unsaved tool";
        Assert.True(await navigation.OpenStorageLocationsAsync());
        var manager = services.GetRequiredService<WorkshopLookupsViewModel>();
        manager.NewName = "Bench";
        await manager.AddCommand.ExecuteAsync(null);
        manager.SelectedLookupType = manager.LookupTypes.Single(option => option.LookupType == WorkshopLookupType.ToolCategory);
        manager.SelectedValue = manager.Values.First();
        Assert.True(await navigation.ReturnFromStorageLocationsAsync());
        Assert.Same(editor, navigation.CurrentPage);
        Assert.Null(editor.SelectedStorageLocation);
        Assert.Equal("Unsaved tool", editor.Name);
        Assert.True(editor.IsDirty);
        Assert.Empty(fixture.Dialogs.Errors);
    }
}
