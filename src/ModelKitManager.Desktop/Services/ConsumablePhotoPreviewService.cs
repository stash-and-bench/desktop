using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using ModelKitManager.Desktop.Views;

namespace ModelKitManager.Desktop.Services;

public sealed class ConsumablePhotoPreviewService
    : IConsumablePhotoPreviewService
{
    private readonly IConsumablePhotoBitmapService _bitmaps;

    public ConsumablePhotoPreviewService(
        IConsumablePhotoBitmapService bitmaps)
    {
        _bitmaps = bitmaps;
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

        try
        {
            var window = new ConsumablePhotoPreviewWindow(title, image);
            var owner = GetMainWindow();
            if (owner is null)
            {
                var closed = new TaskCompletionSource(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                window.Closed += (_, _) => closed.TrySetResult();
                window.Show();
                await closed.Task.WaitAsync(cancellationToken);
                return true;
            }

            await window.ShowDialog(owner);
            cancellationToken.ThrowIfCancellationRequested();
            return true;
        }
        finally
        {
            (image as IDisposable)?.Dispose();
        }
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
    }
}
