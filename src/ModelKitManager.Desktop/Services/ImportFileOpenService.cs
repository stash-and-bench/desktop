using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace ModelKitManager.Desktop.Services;

public sealed class ImportFileOpenService : IImportFileOpenService
{
    public async Task<ImportFileSelection?> SelectScalematesCsvAsync(CancellationToken cancellationToken)
    {
        var owner = GetMainWindow();
        if (owner?.StorageProvider.CanOpen != true)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Scalemates stash export",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("CSV file")
                {
                    Patterns = ["*.csv"],
                    MimeTypes = ["text/csv"]
                }
            ]
        });

        var file = files.FirstOrDefault();
        if (file is null)
        {
            return null;
        }

        await using var source = await file.OpenReadAsync();
        await using var destination = new MemoryStream();
        await source.CopyToAsync(destination, cancellationToken);

        return new ImportFileSelection(
            file.Name,
            file.TryGetLocalPath() ?? file.Name,
            destination.ToArray());
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
