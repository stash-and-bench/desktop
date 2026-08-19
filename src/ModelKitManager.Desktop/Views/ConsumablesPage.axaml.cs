using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class ConsumablesPage : UserControl
{
    private const double CompactDetailsThreshold = 720;
    private bool _isCompactDetailsLayout;

    public ConsumablesPage()
    {
        InitializeComponent();
        SizeChanged += OnPageSizeChanged;
    }

    private void ConsumablesGrid_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not ConsumablesListViewModel viewModel
            || e.Source is not Control source
            || source.FindAncestorOfType<DataGridRow>()?.DataContext
                is not ConsumableListItemViewModel consumable)
        {
            return;
        }

        if (viewModel.EditCommand.CanExecute(consumable))
        {
            viewModel.EditCommand.Execute(consumable);
            e.Handled = true;
        }
    }

    private async void ConsumablesGrid_OnLoadingRow(
        object? sender,
        DataGridRowEventArgs e)
    {
        if (DataContext is ConsumablesListViewModel viewModel
            && e.Row.DataContext is ConsumableListItemViewModel consumable)
        {
            await viewModel.LoadThumbnailAsync(consumable);
        }
    }

    private void ConsumablesGrid_OnUnloadingRow(
        object? sender,
        DataGridRowEventArgs e)
    {
        if (DataContext is ConsumablesListViewModel viewModel
            && e.Row.DataContext is ConsumableListItemViewModel consumable)
        {
            viewModel.ReleaseThumbnail(consumable);
        }
    }

    private void ViewDetailsButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_isCompactDetailsLayout)
        {
            ShowCompactDetails();
        }
    }

    private void CloseDetailsButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_isCompactDetailsLayout)
        {
            ShowCompactCollection();
        }
    }

    private void OnPageSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        FilterGrid.Columns = e.NewSize.Width switch
        {
            < 720 => 2,
            < 1100 => 3,
            _ => 5
        };

        var compact = e.NewSize.Width < CompactDetailsThreshold;
        if (compact == _isCompactDetailsLayout)
        {
            return;
        }

        _isCompactDetailsLayout = compact;
        if (compact)
        {
            ShowCompactCollection();
            return;
        }

        CollectionContentGrid.ColumnDefinitions.Clear();
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(1.35, GridUnitType.Star)));
        CollectionPanel.IsVisible = true;
        DetailsPanel.IsVisible = true;
        CloseDetailsButton.IsVisible = false;
    }

    private void ShowCompactCollection()
    {
        SetCompactColumns(1, 0);
        CollectionPanel.IsVisible = true;
        DetailsPanel.IsVisible = false;
        CloseDetailsButton.IsVisible = false;
    }

    private void ShowCompactDetails()
    {
        SetCompactColumns(0, 1);
        CollectionPanel.IsVisible = false;
        DetailsPanel.IsVisible = true;
        CloseDetailsButton.IsVisible = true;
    }

    private void SetCompactColumns(double collectionWidth, double detailsWidth)
    {
        CollectionContentGrid.ColumnDefinitions.Clear();
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(
                new GridLength(collectionWidth, GridUnitType.Star)));
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(
                new GridLength(detailsWidth, GridUnitType.Star)));
        Grid.SetColumn(CollectionPanel, 0);
        Grid.SetColumn(DetailsPanel, 1);
    }
}
