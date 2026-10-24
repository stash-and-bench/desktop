using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Desktop.Controls;

namespace ModelKitManager.Desktop.Views;

public sealed partial class ConsumablesPage : UserControl
{
    private const double CompactDetailsThreshold = 720;
    private bool _isCompactDetailsLayout;
    private bool _isAttachedToVisualTree;
    private ConsumablesListViewModel? _subscribedViewModel;

    public ConsumablesPage()
    {
        InitializeComponent();
        InventoryKeyboard.Attach(this, ConsumablesGrid, DetailsPanel,
            () => (DataContext as ConsumablesListViewModel)?.ViewDetailsCommand,
            () => _isCompactDetailsLayout, ApplyDetailsIntent,
            () => CloseDetailsButton_OnClick(this, new RoutedEventArgs()));
        SizeChanged += OnPageSizeChanged;
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_isAttachedToVisualTree) SubscribeToViewModel(DataContext as ConsumablesListViewModel);
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttachedToVisualTree = true;
        SubscribeToViewModel(DataContext as ConsumablesListViewModel);
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _isAttachedToVisualTree = false;
        SubscribeToViewModel(null);
    }

    private void SubscribeToViewModel(ConsumablesListViewModel? viewModel)
    {
        if (_subscribedViewModel is not null)
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribedViewModel = viewModel;
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            ApplyDetailsIntent();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConsumablesListViewModel.IsDetailsOpen)) ApplyDetailsIntent();
    }

    private void ApplyDetailsIntent()
    {
        if (!_isCompactDetailsLayout) return;
        if (_subscribedViewModel?.IsDetailsOpen == true) ShowCompactDetails();
        else ShowCompactCollection();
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
        ApplyDetailsIntent();
    }

    private void CloseDetailsButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ConsumablesListViewModel viewModel) viewModel.IsDetailsOpen = false;
        if (_isCompactDetailsLayout)
        {
            ShowCompactCollection();
            PageKeyboard.Focus(ConsumablesGrid);
        }
    }

    private void OnPageSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        FiltersLayout.MaxHeight = Math.Clamp(e.NewSize.Height * 0.3, 130, 260);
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
            ApplyDetailsIntent();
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
