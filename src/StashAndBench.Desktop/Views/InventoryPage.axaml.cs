using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class InventoryPage : UserControl
{
    private InventoryViewModel? _inventory;

    public InventoryPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => LayoutBody();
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
        ShowLink();
    }

    private void OnScopeChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(InventoryViewModel.Scope)) ShowScope();
        if (args.PropertyName == nameof(InventoryViewModel.LinkEditor)) ShowLink();
    }

    private void ShowLink()
    {
        LinkHost.Child = _inventory?.LinkEditor is { } editor
            ? new ToolConsumableRelationshipEditPage { DataContext = editor }
            : null;
        LayoutBody();
    }

    private void LayoutBody()
    {
        var linking = _inventory?.IsLinking == true;
        var compact = Bounds.Width < 950;
        ScopeHost.IsVisible = !linking || !compact;
        Body.ColumnSpacing = linking && !compact ? 12 : 0;
        Body.ColumnDefinitions = new ColumnDefinitions(!linking ? "*,0" : compact ? "0,*" : "*,480");
    }

    private void TryLeaveLink(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        _inventory?.LinkEditor?.CancelCommand.Execute(null);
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

        // A newly attached grid starts at its first row, including after Cancel.
        // Restore the selected record to the viewport once the grid has been arranged.
        var view = ScopeHost.Content;
        Dispatcher.UIThread.Post(() =>
        {
            if (_inventory != inventory || ScopeHost.Content != view || view is not Control control) return;
            var grid = control.GetVisualDescendants().OfType<DataGrid>().FirstOrDefault();
            if (grid?.SelectedItem is { } selected) grid.ScrollIntoView(selected, null);
        }, DispatcherPriority.Loaded);
    }
}
