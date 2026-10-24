using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.ViewModels;

/// <summary>Viewport geometry; zoom 1 maps one image pixel to one screen pixel.</summary>
public sealed partial class ConsumablePhotoPreviewViewModel : ObservableObject
{
    private readonly Size _pixels;
    private Size _viewport;
    private double _displayScaling = 1;
    private double _zoom = 1;
    private Vector _pan;
    private bool _fitsWindow = true;

    public ConsumablePhotoPreviewViewModel(Size pixels) => _pixels = pixels;

    public double ImageWidth => _pixels.Width * _zoom / _displayScaling;
    public double ImageHeight => _pixels.Height * _zoom / _displayScaling;
    public double ImageLeft => (_viewport.Width - ImageWidth) / 2 + _pan.X;
    public double ImageTop => (_viewport.Height - ImageHeight) / 2 + _pan.Y;
    public string ZoomText => $"{_zoom:P0} · {(_fitsWindow ? "Fit to window" : "Manual zoom")}";
    public string DimensionsText => $"{_pixels.Width:0} × {_pixels.Height:0} pixels";
    public bool CanZoomIn => _zoom < 8;
    public bool CanZoomOut => _zoom > MinimumZoom;
    public bool CanPanHorizontally => ImageWidth > _viewport.Width;
    public bool CanPanVertically => ImageHeight > _viewport.Height;
    private double FitZoom => _viewport.Width > 0 && _viewport.Height > 0
        ? Math.Min(1, Math.Min(_viewport.Width * _displayScaling / _pixels.Width,
            _viewport.Height * _displayScaling / _pixels.Height)) : 1;
    private double MinimumZoom => Math.Min(.05, FitZoom);

    public void SetViewport(Size size, double displayScaling)
    {
        _viewport = size;
        _displayScaling = displayScaling;
        if (_fitsWindow) _zoom = FitZoom;
        Publish();
    }

    [RelayCommand]
    private void FitToWindow()
    {
        _fitsWindow = true;
        _zoom = FitZoom;
        _pan = default;
        Publish();
    }

    [RelayCommand]
    private void ActualSize()
    {
        _fitsWindow = false;
        _zoom = 1;
        _pan = default;
        Publish();
    }

    [RelayCommand(CanExecute = nameof(CanZoomIn))]
    private void ZoomIn() => ZoomAt(1.25);

    [RelayCommand(CanExecute = nameof(CanZoomOut))]
    private void ZoomOut() => ZoomAt(1 / 1.25);

    public void ZoomAt(double factor, Point? anchor = null)
    {
        var zoom = Math.Clamp(_zoom * factor, MinimumZoom, 8);
        var point = anchor ?? new Point(_viewport.Width / 2, _viewport.Height / 2);
        var fromCenter = point - new Point(_viewport.Width / 2, _viewport.Height / 2);
        _pan = fromCenter - (fromCenter - _pan) * (zoom / _zoom);
        _zoom = zoom;
        _fitsWindow = false;
        Publish();
    }

    public void Pan(Vector delta)
    {
        _pan += delta;
        Publish();
    }

    [RelayCommand] private void PanLeft() => Pan(new Vector(60, 0));
    [RelayCommand] private void PanRight() => Pan(new Vector(-60, 0));
    [RelayCommand] private void PanUp() => Pan(new Vector(0, 60));
    [RelayCommand] private void PanDown() => Pan(new Vector(0, -60));

    private void Publish()
    {
        var x = Math.Max(0, (ImageWidth - _viewport.Width) / 2);
        var y = Math.Max(0, (ImageHeight - _viewport.Height) / 2);
        _pan = new Vector(Math.Clamp(_pan.X, -x, x), Math.Clamp(_pan.Y, -y, y));
        OnPropertyChanged(string.Empty);
        ZoomInCommand.NotifyCanExecuteChanged();
        ZoomOutCommand.NotifyCanExecuteChanged();
    }
}
