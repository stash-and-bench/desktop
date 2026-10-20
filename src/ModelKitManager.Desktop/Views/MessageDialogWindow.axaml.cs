using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MessageDialogWindow : Window
{
    private readonly bool _cancelAvailable;
    private readonly bool _showDiscard;

    public MessageDialogWindow()
    {
        InitializeComponent();
    }

    public MessageDialogWindow(
        string title,
        string message,
        string confirmText,
        string? cancelText,
        bool isDestructive,
        bool isError,
        bool showDiscard = false)
        : this()
    {
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        _cancelAvailable = cancelText is not null;
        CancelButton.Content = cancelText;
        CancelButton.IsVisible = _cancelAvailable;
        _showDiscard = showDiscard;
        DiscardButton.IsVisible = showDiscard;

        ConfirmButton.Classes.Add(isDestructive ? "danger" : "primary");

        if (isError)
        {
            IconSurface.Background = FindBrush("ErrorHoverBrush");
            DialogIcon.Foreground = FindBrush("ErrorBrush");
        }

        Opened += OnOpened;
        KeyDown += OnKeyDown;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (_cancelAvailable)
        {
            CancelButton.Focus();
            return;
        }

        ConfirmButton.Focus();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseChoice(confirm: !_cancelAvailable);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            // The unsaved-changes dialog defaults to Stay; Enter respects focus.
            if (_showDiscard) return;
            CloseChoice(confirm: true);
            e.Handled = true;
        }
    }

    private void ConfirmButton_OnClick(object? sender, RoutedEventArgs e)
    {
        CloseChoice(confirm: true);
    }

    private void CancelButton_OnClick(object? sender, RoutedEventArgs e)
    {
        CloseChoice(confirm: false);
    }

    private void DiscardButton_OnClick(object? sender, RoutedEventArgs e) =>
        Close(UnsavedChangesChoice.Discard);

    private void CloseChoice(bool confirm)
    {
        if (_showDiscard) Close(confirm ? UnsavedChangesChoice.Save : UnsavedChangesChoice.Stay);
        else Close(confirm);
    }

    private IBrush? FindBrush(string key)
    {
        return this.FindResource(key) as IBrush;
    }
}
