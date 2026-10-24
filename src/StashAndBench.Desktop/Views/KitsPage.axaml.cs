using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using StashAndBench.Application.ModelKits;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Configuration;

namespace StashAndBench.Desktop.Views;

public sealed partial class KitsPage : UserControl
{
    private const double CompactDetailsThreshold = 720;
    private bool _isCompactDetailsLayout;
    private KitsListViewModel? _columnWidthViewModel;
    private double _restoredNameColumnWidth;

    private DataGridColumn NameColumn => KitsGrid.Columns[0];

    public KitsPage()
    {
        InitializeComponent();
        InventoryKeyboard.Attach(this, KitsGrid, DetailsPanel,
            () => (DataContext as KitsListViewModel)?.ViewDetailsCommand,
            () => _isCompactDetailsLayout,
            () =>
            {
                if (_isCompactDetailsLayout && DataContext is KitsListViewModel { HasSelectedKitDetails: true })
                    ShowCompactDetails();
            },
            () => { if (_isCompactDetailsLayout) ShowCompactCollection(); });
        SizeChanged += OnPageSizeChanged;
        DataContextChanged += (_, _) => RestoreNameColumnWidth();
        AttachedToVisualTree += (_, _) => RestoreNameColumnWidth();
        DetachedFromVisualTree += (_, _) => SaveNameColumnWidth();
        // Commit once at the end of a drag, including handled header releases.
        KitsGrid.AddHandler(PointerReleasedEvent, (_, _) => SaveNameColumnWidth(),
            RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void RestoreNameColumnWidth()
    {
        SaveNameColumnWidth();
        _columnWidthViewModel = DataContext as KitsListViewModel;
        _restoredNameColumnWidth = _columnWidthViewModel?.NameColumnWidth ?? KitListLayout.DefaultNameColumnWidth;
        NameColumn.Width = new DataGridLength(_restoredNameColumnWidth);
    }

    private void SaveNameColumnWidth()
    {
        if (_columnWidthViewModel is null) return;
        var width = KitListLayout.NormalizeNameColumnWidth(NameColumn.Width.DisplayValue);
        if (width == _restoredNameColumnWidth) return;
        _columnWidthViewModel.SaveNameColumnWidth(width);
        _restoredNameColumnWidth = width;
    }

    private void KitsGrid_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not KitsListViewModel viewModel
            || e.Source is not Control source
            || source.FindAncestorOfType<DataGridRow>()?.DataContext is not KitListItemViewModel kit)
        {
            return;
        }

        if (viewModel.EditCommand.CanExecute(kit))
        {
            viewModel.EditCommand.Execute(kit);
            e.Handled = true;
        }
    }

    private void ExternalLink_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is KitsListViewModel viewModel
            && sender is TextBlock { Text: { } url }
            && !string.IsNullOrWhiteSpace(url)
            && viewModel.OpenExternalLinkCommand.CanExecute(url))
        {
            viewModel.OpenExternalLinkCommand.Execute(url);
            e.Handled = true;
        }
    }

    private void KitsGrid_OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        // Keep header sorting on the same application path as the sort dropdown, including scales.
        e.Handled = true;
        if (DataContext is KitsListViewModel viewModel
            && Enum.TryParse<ModelKitSortField>(e.Column.SortMemberPath, out var field))
        {
            viewModel.SortByCommand.Execute(field);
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
            PageKeyboard.Focus(KitsGrid);
        }
    }

    private void OnPageSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        var useCompactLayout = e.NewSize.Width < CompactDetailsThreshold;
        FiltersLayout.MaxHeight = Math.Clamp(e.NewSize.Height * 0.3, 96, 260);
        CollectionMetrics.IsVisible = !useCompactLayout;
        FilterGrid.Columns = e.NewSize.Width < 900 ? 2 : 4;
        if (useCompactLayout == _isCompactDetailsLayout)
        {
            return;
        }

        _isCompactDetailsLayout = useCompactLayout;
        if (useCompactLayout)
        {
            ShowCompactCollection();
            return;
        }

        CollectionContentGrid.ColumnDefinitions.Clear();
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(1.15, GridUnitType.Star)));
        Grid.SetColumn(CollectionPanel, 0);
        Grid.SetColumn(DetailsPanel, 1);
        CollectionPanel.IsVisible = true;
        DetailsPanel.IsVisible = true;
        CloseDetailsButton.IsVisible = false;
    }

    private void ShowCompactCollection()
    {
        SetCompactColumns(collectionWidth: 1, detailsWidth: 0);
        CollectionPanel.IsVisible = true;
        DetailsPanel.IsVisible = false;
        CloseDetailsButton.IsVisible = false;
    }

    private void ShowCompactDetails()
    {
        SetCompactColumns(collectionWidth: 0, detailsWidth: 1);
        CollectionPanel.IsVisible = false;
        DetailsPanel.IsVisible = true;
        CloseDetailsButton.IsVisible = true;
    }

    private void SetCompactColumns(double collectionWidth, double detailsWidth)
    {
        CollectionContentGrid.ColumnDefinitions.Clear();
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(collectionWidth, GridUnitType.Star)));
        CollectionContentGrid.ColumnDefinitions.Add(
            new ColumnDefinition(new GridLength(detailsWidth, GridUnitType.Star)));
        Grid.SetColumn(CollectionPanel, 0);
        Grid.SetColumn(DetailsPanel, 1);
    }
}
