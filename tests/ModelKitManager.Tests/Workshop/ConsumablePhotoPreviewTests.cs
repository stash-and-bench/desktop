using Avalonia;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumablePhotoPreviewTests
{
    [Fact]
    public void LargeImage_FitsOnResize_ActualSizeAccountsForDisplayScaling_AndPanIsBounded()
    {
        var preview = new ConsumablePhotoPreviewViewModel(new Size(1920, 1080));
        preview.SetViewport(new Size(800, 600), 1);
        Assert.Equal(800, preview.ImageWidth);
        Assert.Equal(450, preview.ImageHeight);
        Assert.Equal(75, preview.ImageTop);
        preview.SetViewport(new Size(400, 300), 1);
        Assert.Equal(400, preview.ImageWidth);

        preview.ActualSizeCommand.Execute(null);
        preview.SetViewport(new Size(400, 300), 2);
        Assert.Equal(960, preview.ImageWidth);
        Assert.Equal(540, preview.ImageHeight);
        preview.Pan(new Vector(-10000, -10000));
        Assert.Equal(400 - 960, preview.ImageLeft);
        Assert.Equal(300 - 540, preview.ImageTop);
        preview.Pan(new Vector(10000, 10000));
        Assert.Equal(0, preview.ImageLeft);
        Assert.Equal(0, preview.ImageTop);
        preview.FitToWindowCommand.Execute(null);
        Assert.Equal(400, preview.ImageWidth);
        Assert.False(preview.CanPanHorizontally);
    }

    [Fact]
    public void Zoom_KeepsThePointUnderThePointer_AndRespectsLimits()
    {
        var preview = new ConsumablePhotoPreviewViewModel(new Size(1920, 1080));
        preview.SetViewport(new Size(800, 600), 1);
        preview.ActualSizeCommand.Execute(null);
        var anchor = new Point(300, 250);
        var x = (anchor.X - preview.ImageLeft) / preview.ImageWidth;
        var y = (anchor.Y - preview.ImageTop) / preview.ImageHeight;
        preview.ZoomAt(1.25, anchor);
        Assert.Equal(x, (anchor.X - preview.ImageLeft) / preview.ImageWidth, 8);
        Assert.Equal(y, (anchor.Y - preview.ImageTop) / preview.ImageHeight, 8);
        preview.ZoomAt(10000);
        Assert.False(preview.CanZoomIn);
        preview.ZoomAt(.000001);
        Assert.False(preview.CanZoomOut);
        Assert.False(preview.CanPanHorizontally);
        Assert.False(preview.CanPanVertically);
    }

    [Fact]
    public void SmallImage_IsNotEnlargedByFit_AndCanStillZoom()
    {
        var preview = new ConsumablePhotoPreviewViewModel(new Size(40, 30));
        preview.SetViewport(new Size(800, 600), 1);
        Assert.Equal(40, preview.ImageWidth);
        Assert.Equal(380, preview.ImageLeft);
        preview.Pan(new Vector(100, 100));
        Assert.Equal(380, preview.ImageLeft);
        preview.ZoomInCommand.Execute(null);
        Assert.Equal(50, preview.ImageWidth);
        preview.SetViewport(new Size(900, 700), 1);
        Assert.Equal(50, preview.ImageWidth);
    }
}
