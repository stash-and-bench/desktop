using Avalonia.Controls;
using Avalonia.Interactivity;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.Views;

public sealed partial class StartupFailureWindow : Window
{
    public StartupFailureWindow() { InitializeComponent(); }

    internal StartupFailureWindow(StartupFailure failure) : this()
    {
        DataContext = failure;
        OpenLogsButton.IsEnabled = failure.Diagnostics.IsAvailable;
        Opened += (_, _) => CloseButton.Focus();
    }

    private void Close_OnClick(object? sender, RoutedEventArgs e) => Close();

    private void OpenLogs_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not StartupFailure failure) return;
        if (!LocalFolderService.TryOpen(failure.LogLocation, failure.Diagnostics.CreateLogger("ModelKitManager.Recovery")))
            OpenFolderStatus.Text = "The folder could not be opened. Copy the log path above into File Explorer.";
    }
}
