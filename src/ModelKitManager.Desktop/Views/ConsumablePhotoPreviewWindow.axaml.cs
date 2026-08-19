using Avalonia.Interactivity;
using Avalonia.Media;

namespace ModelKitManager.Desktop.Views;

public sealed partial class ConsumablePhotoPreviewWindow : Avalonia.Controls.Window
{
    public ConsumablePhotoPreviewWindow()
    {
        InitializeComponent();
    }

    public ConsumablePhotoPreviewWindow(string title, IImage image)
        : this()
    {
        Title = title;
        PhotoImage.Source = image;
    }

    private void CloseButton_OnClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
