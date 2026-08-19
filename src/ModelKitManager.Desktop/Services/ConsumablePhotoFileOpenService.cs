using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace ModelKitManager.Desktop.Services;

public sealed class ConsumablePhotoFileOpenService
    : IConsumablePhotoFileOpenService
{
    private static readonly FilePickerFileType SupportedImages =
        new("JPEG, PNG, or WebP image")
        {
            Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"],
            MimeTypes = ["image/jpeg", "image/png", "image/webp"]
        };

    public async Task<ConsumablePhotoFileSelection?> SelectAsync(
        CancellationToken cancellationToken = default)
    {
        var owner = GetMainWindow();
        if (owner?.StorageProvider.CanOpen != true)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Select consumable photo",
                AllowMultiple = false,
                FileTypeFilter = [SupportedImages]
            });
        var file = files.FirstOrDefault();
        if (file is null)
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var stream = await file.OpenReadAsync();
        return new ConsumablePhotoFileSelection(file.Name, stream);
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
    }
}
