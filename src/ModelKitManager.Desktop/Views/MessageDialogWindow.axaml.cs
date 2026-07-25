using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace ModelKitManager.Desktop.Views;

public sealed partial class MessageDialogWindow : Window
{
    private readonly bool _cancelAvailable;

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
        bool isError)
        : this()
    {
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        _cancelAvailable = cancelText is not null;
        CancelButton.Content = cancelText;
        CancelButton.IsVisible = _cancelAvailable;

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
            Close(!_cancelAvailable);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            Close(true);
            e.Handled = true;
        }
    }

    private void ConfirmButton_OnClick(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void CancelButton_OnClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private IBrush? FindBrush(string key)
    {
        return this.FindResource(key) as IBrush;
    }
}
