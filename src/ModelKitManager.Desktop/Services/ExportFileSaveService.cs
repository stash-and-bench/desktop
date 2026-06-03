using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace ModelKitManager.Desktop.Services;

public sealed class ExportFileSaveService : IExportFileSaveService
{
    public async Task<ExportFileSaveResult> SaveAsync(
        byte[] contents,
        string suggestedFileName,
        ExportFileKind fileKind,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentException.ThrowIfNullOrWhiteSpace(suggestedFileName);

        var owner = GetMainWindow();
        if (owner?.StorageProvider.CanSave == true)
        {
            return await SaveWithPickerAsync(owner.StorageProvider, contents, suggestedFileName, fileKind, cancellationToken);
        }

        return await SaveToDefaultExportsDirectoryAsync(contents, suggestedFileName, cancellationToken);
    }

    private static async Task<ExportFileSaveResult> SaveWithPickerAsync(
        IStorageProvider storageProvider,
        byte[] contents,
        string suggestedFileName,
        ExportFileKind fileKind,
        CancellationToken cancellationToken)
    {
        var fileType = CreateFileType(fileKind);
        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save model kit export",
            SuggestedFileName = suggestedFileName,
            SuggestedFileType = fileType,
            FileTypeChoices = [fileType],
            DefaultExtension = GetDefaultExtension(fileKind),
            ShowOverwritePrompt = true
        });

        if (file is null)
        {
            return ExportFileSaveResult.Canceled;
        }

        await using var stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
        {
            stream.SetLength(0);
        }

        await stream.WriteAsync(contents, cancellationToken);

        return ExportFileSaveResult.Success(file.TryGetLocalPath() ?? file.Name);
    }

    private static async Task<ExportFileSaveResult> SaveToDefaultExportsDirectoryAsync(
        byte[] contents,
        string suggestedFileName,
        CancellationToken cancellationToken)
    {
        var exportsDirectory = GetDefaultExportsDirectory();
        Directory.CreateDirectory(exportsDirectory);

        var path = Path.Combine(exportsDirectory, suggestedFileName);
        await File.WriteAllBytesAsync(path, contents, cancellationToken);

        return ExportFileSaveResult.Success(path);
    }

    private static FilePickerFileType CreateFileType(ExportFileKind fileKind)
    {
        return fileKind switch
        {
            ExportFileKind.Excel => new FilePickerFileType("Excel workbook")
            {
                Patterns = ["*.xlsx"],
                MimeTypes = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"]
            },
            ExportFileKind.Csv => new FilePickerFileType("CSV file")
            {
                Patterns = ["*.csv"],
                MimeTypes = ["text/csv"]
            },
            _ => throw new ArgumentOutOfRangeException(nameof(fileKind), fileKind, null)
        };
    }

    private static string GetDefaultExtension(ExportFileKind fileKind)
    {
        return fileKind switch
        {
            ExportFileKind.Excel => "xlsx",
            ExportFileKind.Csv => "csv",
            _ => throw new ArgumentOutOfRangeException(nameof(fileKind), fileKind, null)
        };
    }

    private static string GetDefaultExportsDirectory()
    {
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var rootPath = string.IsNullOrWhiteSpace(documentsPath)
            ? AppContext.BaseDirectory
            : documentsPath;

        return Path.Combine(rootPath, "Model Kit Manager Exports");
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
