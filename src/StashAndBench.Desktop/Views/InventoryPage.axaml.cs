using System.ComponentModel;
using Avalonia.Controls;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class InventoryPage : UserControl
{
    private InventoryViewModel? _inventory;

    public InventoryPage()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => BindInventory(DataContext as InventoryViewModel);
        DetachedFromVisualTree += (_, _) => BindInventory(null);
        DataContextChanged += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not null) BindInventory(DataContext as InventoryViewModel);
        };
    }

    private void BindInventory(InventoryViewModel? inventory)
    {
        if (_inventory is not null) _inventory.PropertyChanged -= OnScopeChanged;
        _inventory = inventory;
        if (inventory is null) return;
        inventory.PropertyChanged += OnScopeChanged;
        ShowScope();
    }

    private void OnScopeChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(InventoryViewModel.Scope)) ShowScope();
    }

    private void ShowScope()
    {
        if (_inventory is not { } inventory) return;
        ScopeHost.Content = inventory.Scope switch
        {
            InventoryScope.Tools => new ToolsPage { DataContext = inventory.Tools },
            InventoryScope.Materials => new ConsumablesPage { DataContext = inventory.Materials },
            _ => new AllItemsView { DataContext = inventory }
        };
    }
}
