using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Desktop.Views;

public sealed partial class AllItemsView : UserControl
{
    private InventoryViewModel? _inventory;
    private bool Compact => Bounds.Width < 720;

    public AllItemsView()
    {
        InitializeComponent();
        InventoryKeyboard.Attach(this, ItemsGrid, DetailsPanel, () => _inventory?.ViewDetailsCommand,
            () => Compact, LayoutPanes, CloseDetailsPane);
        SizeChanged += (_, _) => LayoutPanes();
        AttachedToVisualTree += (_, _) =>
        {
            if (DataContext is not InventoryViewModel inventory) return;
            _inventory = inventory;
            _inventory.PropertyChanged += Changed;
            _inventory.AddRequested += OpenAdd;
            ShowDetails();
            LayoutPanes();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_inventory is null) return;
            _inventory.PropertyChanged -= Changed;
            _inventory.AddRequested -= OpenAdd;
            _inventory = null;
        };
    }

    private void OpenAdd(object? sender, EventArgs e) => AddButton.Flyout?.ShowAt(AddButton);

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InventoryViewModel.Displayed)) ShowDetails();
        if (e.PropertyName == nameof(InventoryViewModel.IsDetailsOpen)) LayoutPanes();
    }

    private void ShowDetails()
    {
        DetailHost.Content = _inventory?.Displayed?.Kind switch
        {
            InventoryScope.Tools => new ToolDetailsPane { DataContext = _inventory.Tools },
            InventoryScope.Materials => new MaterialDetailsPane { DataContext = _inventory.Materials },
            _ => null
        };
    }

    private void LayoutPanes()
    {
        var open = _inventory?.IsDetailsOpen == true;
        Filters.Columns = Bounds.Width < 900 ? 2 : 4;
        // Fit the most common actions alongside the name at the 640 px window minimum.
        var narrow = Bounds.Width < 940;
        ItemsGrid.Columns[0].Width = new DataGridLength(narrow ? 178 : 225);
        ItemsGrid.Columns[1].Width = new DataGridLength(narrow ? 114 : 125);
        ItemsGrid.Columns[2].Width = new DataGridLength(narrow ? 102 : 115);
        CollectionPanel.IsVisible = !Compact || !open;
        DetailsPanel.IsVisible = !Compact || open;
        CloseDetails.IsVisible = Compact;
        Panes.ColumnDefinitions = new ColumnDefinitions(!Compact ? "3*,1.6*" : open ? "0,*" : "*,0");
    }

    private void Close(object? sender, RoutedEventArgs e) => CloseDetailsPane();

    private void CloseDetailsPane()
    {
        if (_inventory is not null) _inventory.IsDetailsOpen = false;
        PageKeyboard.Focus(ItemsGrid);
    }

    private void EditRow(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control source && source is not Button && source.FindAncestorOfType<Button>() is null
            && source.FindAncestorOfType<DataGridRow>()?.DataContext is InventoryRow row)
            _inventory?.EditCommand.Execute(row);
    }

    private async void LoadRow(object? sender, DataGridRowEventArgs e)
    {
        if (DataContext is InventoryViewModel vm && e.Row.DataContext is InventoryRow { Material: { } item })
            await vm.Materials.LoadThumbnailAsync(item);
    }

    private void UnloadRow(object? sender, DataGridRowEventArgs e)
    {
        if (DataContext is InventoryViewModel vm && e.Row.DataContext is InventoryRow { Material: { } item })
            vm.Materials.ReleaseThumbnail(item);
    }
}
