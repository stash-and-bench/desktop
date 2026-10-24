using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.Logging;
using ModelKitManager.Desktop.Views;

namespace ModelKitManager.Desktop.Services;

public sealed class UserDialogService : IUserDialogService
{
    private readonly ILogger<UserDialogService> _logger;
    private readonly LocalDiagnostics? _diagnostics;

    public UserDialogService(ILogger<UserDialogService> logger, LocalDiagnostics? diagnostics = null)
    {
        _logger = logger;
        _diagnostics = diagnostics;
    }

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel")
    {
        var dialog = new MessageDialogWindow(
            title,
            message,
            confirmText,
            cancelText,
            isDestructive: true,
            isError: false);

        return ShowDialogAsync(dialog, defaultResult: false);
    }

    public Task<UnsavedChangesChoice> UnsavedChangesAsync(string action)
    {
        var owner = GetMainWindow();
        if (owner is null) return Task.FromResult(UnsavedChangesChoice.Stay);
        var dialog = new MessageDialogWindow("Unsaved changes",
            $"Save your changes before you {action}?", "Save", "Stay",
            isDestructive: false, isError: false, showDiscard: true);
        return dialog.ShowDialog<UnsavedChangesChoice>(owner);
    }

    public async Task ShowErrorAsync(string title, string message)
    {
        if (GetMainWindow() is null) return;
        var dialog = new MessageDialogWindow(
            title,
            message,
            "OK",
            cancelText: null,
            isDestructive: false,
            isError: true);

        await ShowDialogAsync(dialog, defaultResult: true);
    }

    public Task ShowErrorAsync(
        string title,
        string message,
        Exception exception)
    {
        _logger.LogError(exception, "User operation failed: {ErrorTitle}", title);

        return ShowErrorAsync(title, _diagnostics is null ? message : $"{message}\n\n{_diagnostics.LocationMessage}");
    }

    private static Task<bool> ShowDialogAsync(Window dialog, bool defaultResult)
    {
        var owner = GetMainWindow();

        return owner is null
            ? Task.FromResult(defaultResult)
            : dialog.ShowDialog<bool>(owner);
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
