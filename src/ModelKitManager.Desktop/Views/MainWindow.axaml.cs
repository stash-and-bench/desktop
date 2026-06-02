using Avalonia.Controls;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(MainWindowViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
