using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.Views;

namespace ModelKitManager.Desktop;

public sealed partial class App : Avalonia.Application
{
    private ServiceProvider? _serviceProvider;
    private LocalDiagnostics? _diagnostics;
    private bool _ownsDiagnostics;
    private bool _showingUnexpectedError;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _diagnostics = Program.Diagnostics ?? LocalDiagnostics.CreateDefault();
            _ownsDiagnostics = Program.Diagnostics is null;
            var result = DesktopStartup.Start(_diagnostics, startShell: provider =>
            {
                provider.GetRequiredService<IApplicationThemeService>().ApplyConfiguredTheme();
                desktop.MainWindow = provider.GetRequiredService<MainWindow>();
            });
            _serviceProvider = result.Services;
            if (result.Failure is { } failure)
                desktop.MainWindow = new StartupFailureWindow(failure);
            Dispatcher.UIThread.UnhandledException += OnUnexpectedUiException;
            desktop.ShutdownRequested += OnShutdownRequested;
            desktop.Exit += OnExit;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async void OnUnexpectedUiException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        _diagnostics?.CreateLogger("ModelKitManager.UI").LogError(e.Exception, "Unhandled UI operation failed.");
        if (_showingUnexpectedError) return;
        _showingUnexpectedError = true;
        try
        {
            if (_serviceProvider is not null)
                await _serviceProvider.GetRequiredService<IUserDialogService>().ShowErrorAsync(
                    "Unexpected application error",
                    "The operation could not be completed. Review your work before retrying. If the problem continues, close and reopen Model Kit Manager.",
                    e.Exception);
        }
        catch (Exception failure)
        {
            _diagnostics?.CreateLogger("ModelKitManager.UI").LogCritical(failure, "Could not display the unexpected error dialog.");
        }
        finally { _showingUnexpectedError = false; }
    }

    private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        Dispatcher.UIThread.UnhandledException -= OnUnexpectedUiException;
        try { _serviceProvider?.Dispose(); }
        finally { if (_ownsDiagnostics) _diagnostics?.Dispose(); }
    }

    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow window }
            && !window.IsCloseApproved)
        {
            e.Cancel = true;
            window.Close();
        }
    }
}
