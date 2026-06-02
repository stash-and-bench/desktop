using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;

namespace ModelKitManager.Desktop.Services;

public sealed class UserDialogService : IUserDialogService
{
    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel")
    {
        var dialog = CreateDialog(title, message, confirmText, cancelText, out var confirmButton, out var cancelButton);

        confirmButton.Click += (_, _) => dialog.Close(true);
        cancelButton!.Click += (_, _) => dialog.Close(false);

        return ShowDialogAsync(dialog, false);
    }

    public async Task ShowErrorAsync(string title, string message)
    {
        var dialog = CreateDialog(title, message, "OK", null, out var confirmButton, out _);

        confirmButton.Click += (_, _) => dialog.Close(true);

        await ShowDialogAsync(dialog, true);
    }

    private static Window CreateDialog(
        string title,
        string message,
        string confirmText,
        string? cancelText,
        out Button confirmButton,
        out Button? cancelButton)
    {
        confirmButton = new Button
        {
            Content = confirmText,
            MinWidth = 92,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };

        cancelButton = cancelText is null
            ? null
            : new Button
            {
                Content = cancelText,
                MinWidth = 92,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        if (cancelButton is not null)
        {
            actions.Children.Add(cancelButton);
        }

        actions.Children.Add(confirmButton);

        return new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = title,
                        FontSize = 18,
                        FontWeight = Avalonia.Media.FontWeight.SemiBold,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    new TextBlock
                    {
                        Text = message,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    actions
                }
            }
        };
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
