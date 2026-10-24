using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using ModelKitManager.Desktop.Views;

namespace ModelKitManager.Desktop.Services;

public sealed class ConsumablePhotoPreviewService
    : IConsumablePhotoPreviewService
{
    private readonly IConsumablePhotoBitmapService _bitmaps;
    private readonly Func<Window, Task> _showWindow;

    public ConsumablePhotoPreviewService(
        IConsumablePhotoBitmapService bitmaps)
        : this(bitmaps, ShowWindowAsync) { }

    internal ConsumablePhotoPreviewService(IConsumablePhotoBitmapService bitmaps, Func<Window, Task> showWindow)
    {
        _bitmaps = bitmaps;
        _showWindow = showWindow;
    }

    public async Task<bool> ShowAsync(
        string title,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_bitmaps.TryCreate(content, out var image) || image is null)
        {
            return false;
        }

        ConsumablePhotoPreviewWindow? window = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            window = new ConsumablePhotoPreviewWindow(title, image);
            var closed = _showWindow(window);
            using var registration = cancellationToken.Register(() =>
            {
                if (Dispatcher.UIThread.CheckAccess()) window.Close();
                else Dispatcher.UIThread.Post(window.Close);
            });
            // Closing must finish before the bitmap is released, even on cancellation.
            await closed;
            cancellationToken.ThrowIfCancellationRequested();
            return true;
        }
        finally
        {
            window?.Close();
            window?.ReleaseImage();
            (image as IDisposable)?.Dispose();
        }
    }

    private static Task ShowWindowAsync(Window window)
    {
        if (GetMainWindow() is { } owner) return window.ShowDialog(owner);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        return closed.Task;
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
    }
}
