using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using StashAndBench.Application.Configuration;

namespace StashAndBench.Desktop.Services;

public sealed class ExportFileSaveService : IExportFileSaveService
{
    private readonly Func<IStorageProvider?> _getStorageProvider;
    private readonly Func<string> _getExportsDirectory;
    private readonly LocalExportFileOperations _files;

    public ExportFileSaveService()
        : this(() => GetMainWindow()?.StorageProvider, GetDefaultExportsDirectory)
    {
    }

    internal ExportFileSaveService(
        Func<IStorageProvider?> getStorageProvider,
        Func<string> getExportsDirectory,
        LocalExportFileOperations? files = null)
    {
        _getStorageProvider = getStorageProvider;
        _getExportsDirectory = getExportsDirectory;
        _files = files ?? new LocalExportFileOperations();
    }

    public async Task<ExportFileSaveResult> SaveAsync(
        byte[] contents,
        string suggestedFileName,
        ExportFileKind fileKind,
        IProgress<ExportSaveProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentException.ThrowIfNullOrWhiteSpace(suggestedFileName);
        if (Path.GetFileName(suggestedFileName) != suggestedFileName)
        {
            throw new ArgumentException("The suggested name must be a file name, not a path.", nameof(suggestedFileName));
        }
        cancellationToken.ThrowIfCancellationRequested();
        var fileType = CreateFileType(fileKind);

        var storageProvider = _getStorageProvider();
        if (storageProvider?.CanSave == true)
        {
            progress?.Report(new(ExportSaveStage.SelectingDestination));
            string? localPath;
            using (var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save model kit export",
                SuggestedFileName = suggestedFileName,
                SuggestedFileType = fileType,
                FileTypeChoices = [fileType],
                DefaultExtension = GetDefaultExtension(fileKind),
                ShowOverwritePrompt = true
            }))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (file is null)
                {
                    return ExportFileSaveResult.Canceled;
                }

                localPath = file.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(localPath))
                {
                    // IStorageFile only guarantees a writable stream, not atomic replacement.
                    // Opening that stream may truncate an existing export, so refuse it untouched.
                    return ExportFileSaveResult.Unsupported(file.Name);
                }
            }

            return await Task.Run(() => SaveLocalAsync(
                contents, localPath, overwrite: true, progress, cancellationToken));
        }

        return await Task.Run(() => SaveLocalAsync(
            contents, Path.Combine(_getExportsDirectory(), suggestedFileName),
            overwrite: false, progress, cancellationToken));
    }

    private async Task<ExportFileSaveResult> SaveLocalAsync(
        byte[] contents,
        string destinationPath,
        bool overwrite,
        IProgress<ExportSaveProgress>? progress,
        CancellationToken cancellationToken)
    {
        destinationPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(destinationPath)!;
        var temporaryPath = Path.Combine(directory, $".{ApplicationPaths.FileNameStem}-export-{Guid.NewGuid():N}.tmp");
        var ownsTemporaryFile = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!overwrite)
            {
                Directory.CreateDirectory(directory);
            }

            await using (var stream = _files.CreateTemporaryFile(temporaryPath))
            {
                ownsTemporaryFile = true;
                progress?.Report(new(ExportSaveStage.Writing, 0, contents.LongLength));
                const int chunkSize = 64 * 1024;
                for (var offset = 0; offset < contents.Length;)
                {
                    var count = Math.Min(chunkSize, contents.Length - offset);
                    await stream.WriteAsync(contents.AsMemory(offset, count), cancellationToken);
                    offset += count;
                    progress?.Report(new(ExportSaveStage.Writing, offset, contents.LongLength));
                }

                progress?.Report(new(ExportSaveStage.Flushing));
                await stream.FlushAsync(cancellationToken);
                _files.FlushToDisk(stream);
            }

            progress?.Report(new(ExportSaveStage.Committing));
            var originalPath = destinationPath;
            for (var suffix = 0; ; suffix++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (suffix > 0)
                {
                    destinationPath = Path.Combine(directory,
                        $"{Path.GetFileNameWithoutExtension(originalPath)} ({suffix}){Path.GetExtension(originalPath)}");
                }

                try
                {
                    _files.Commit(temporaryPath, destinationPath, overwrite);
                    ownsTemporaryFile = false;
                    // Commit is the cancellation boundary. A late cancel cannot undo a saved export.
                    return ExportFileSaveResult.Success(destinationPath);
                }
                catch (IOException) when (!overwrite && (File.Exists(destinationPath) || Directory.Exists(destinationPath)))
                {
                    // The no-overwrite rename also handles another export winning the same name.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new ExportFileSaveException(destinationPath, ex);
        }
        finally
        {
            if (ownsTemporaryFile)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Cleanup must not mask the failure/cancel outcome.
                    Trace.TraceWarning("Could not remove export temporary file {0}: {1}", temporaryPath, ex);
                }
            }
        }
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

    internal static string GetDefaultExportsDirectory()
    {
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var rootPath = string.IsNullOrWhiteSpace(documentsPath)
            ? AppContext.BaseDirectory
            : documentsPath;

        return Path.Combine(rootPath, "Stash & Bench Exports");
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
