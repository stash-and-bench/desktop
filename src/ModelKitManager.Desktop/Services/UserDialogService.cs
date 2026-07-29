using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.Logging;
using ModelKitManager.Desktop.Views;

namespace ModelKitManager.Desktop.Services;

public sealed class UserDialogService : IUserDialogService
{
    private readonly ILogger<UserDialogService> _logger;

    public UserDialogService(ILogger<UserDialogService> logger)
    {
        _logger = logger;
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

    public async Task ShowErrorAsync(string title, string message)
    {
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

        return ShowErrorAsync(title, message);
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
