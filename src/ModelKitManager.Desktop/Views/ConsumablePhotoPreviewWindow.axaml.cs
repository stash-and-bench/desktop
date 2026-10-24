using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Desktop.Views;

public sealed partial class ConsumablePhotoPreviewWindow : Avalonia.Controls.Window
{
    private Point? _dragPoint;
    private ConsumablePhotoPreviewViewModel? ViewModel => DataContext as ConsumablePhotoPreviewViewModel;

    public ConsumablePhotoPreviewWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        Opened += (_, _) => { UpdateViewport(); Viewport.Focus(); };
        ScalingChanged += (_, _) => UpdateViewport();
        Closed += (_, _) => ReleaseImage();
    }

    public ConsumablePhotoPreviewWindow(string title, IImage image)
        : this()
    {
        Title = title;
        PhotoImage.Source = image;
        var pixels = image is Bitmap bitmap
            ? new Size(bitmap.PixelSize.Width, bitmap.PixelSize.Height) : image.Size;
        DataContext = new ConsumablePhotoPreviewViewModel(pixels);
    }

    internal void ReleaseImage()
    {
        PhotoImage.Source = null;
        _dragPoint = null;
        DataContext = null;
    }

    private void UpdateViewport() => ViewModel?.SetViewport(PhotoCanvas.Bounds.Size, RenderScaling);
    private void Viewport_OnSizeChanged(object? sender, Avalonia.Controls.SizeChangedEventArgs e) => UpdateViewport();

    private void Viewport_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Viewport).Properties.IsLeftButtonPressed) return;
        Viewport.Focus();
        _dragPoint = e.GetPosition(PhotoCanvas);
        e.Pointer.Capture(Viewport);
        e.Handled = true;
    }

    private void Viewport_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragPoint is not { } previous) return;
        var point = e.GetPosition(PhotoCanvas);
        ViewModel?.Pan(point - previous);
        _dragPoint = point;
        e.Handled = true;
    }

    private void Viewport_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _dragPoint = null;
        e.Pointer.Capture(null);
    }

    private void Viewport_OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) => _dragPoint = null;

    private void Viewport_OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (e.Delta.Y == 0) return;
        ViewModel?.ZoomAt(Math.Pow(1.25, e.Delta.Y), e.GetPosition(PhotoCanvas));
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm || e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return;
        switch (e.Key)
        {
            case Key.F: vm.FitToWindowCommand.Execute(null); break;
            case Key.D0: case Key.NumPad0: vm.ActualSizeCommand.Execute(null); break;
            case Key.Add: case Key.OemPlus: vm.ZoomAt(1.25); break;
            case Key.Subtract: case Key.OemMinus: vm.ZoomAt(1 / 1.25); break;
            case Key.Left: vm.PanLeftCommand.Execute(null); break;
            case Key.Right: vm.PanRightCommand.Execute(null); break;
            case Key.Up: vm.PanUpCommand.Execute(null); break;
            case Key.Down: vm.PanDownCommand.Execute(null); break;
            case Key.Escape: Close(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void CloseButton_OnClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
