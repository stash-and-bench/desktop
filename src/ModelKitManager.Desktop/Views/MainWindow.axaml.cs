using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private const double CompactNavigationThreshold = 980;
    private bool _responsiveStateInitialized;
    private bool _isCompactWidth;
    private bool _closeApproved;
    private bool _checkingClose;

    public bool IsCloseApproved => _closeApproved;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += OnWindowSizeChanged;
        Closing += OnClosing;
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

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeApproved) return;
        if (DataContext is not MainWindowViewModel viewModel || viewModel.RestartRequired)
        {
            _closeApproved = true;
            return;
        }
        e.Cancel = true;
        if (_checkingClose) return;
        _checkingClose = true;
        try
        {
            if (await viewModel.Navigation.CanCloseAsync())
            {
                _closeApproved = true;
                Dispatcher.UIThread.Post(Close);
            }
        }
        finally { _checkingClose = false; }
    }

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
        PageContentBorder.Bind(Border.PaddingProperty, PageContentBorder.GetResourceObservable(
            isCompactWidth ? "CompactCardPadding" : "PagePadding"));
        NavigationSplitView.DisplayMode = isCompactWidth
            ? SplitViewDisplayMode.CompactOverlay
            : SplitViewDisplayMode.CompactInline;
        NavigationSplitView.IsPaneOpen = !isCompactWidth;
    }
}
