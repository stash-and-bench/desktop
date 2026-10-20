using Avalonia.Controls;
using Avalonia.Interactivity;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private const double CompactNavigationThreshold = 980;
    private bool _responsiveStateInitialized;
    private bool _isCompactWidth;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += OnWindowSizeChanged;
    }

    public MainWindow(MainWindowViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    private void NavigationToggle_OnClick(object? sender, RoutedEventArgs e)
    {
        NavigationSplitView.IsPaneOpen = !NavigationSplitView.IsPaneOpen;
    }

    private void CloseApplication_OnClick(object? sender, RoutedEventArgs e) => Close();

    private void NavigationList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isCompactWidth && e.AddedItems.Count > 0)
        {
            NavigationSplitView.IsPaneOpen = false;
        }
    }

    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        var isCompactWidth = e.NewSize.Width < CompactNavigationThreshold;
        if (_responsiveStateInitialized && isCompactWidth == _isCompactWidth)
        {
            return;
        }

        _responsiveStateInitialized = true;
        _isCompactWidth = isCompactWidth;
        NavigationSplitView.DisplayMode = isCompactWidth
            ? SplitViewDisplayMode.CompactOverlay
            : SplitViewDisplayMode.CompactInline;
        NavigationSplitView.IsPaneOpen = !isCompactWidth;
    }
}
