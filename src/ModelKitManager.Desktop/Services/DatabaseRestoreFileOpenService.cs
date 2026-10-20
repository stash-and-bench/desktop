using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using ModelKitManager.Application.Backup;

namespace ModelKitManager.Desktop.Services;

public sealed class DatabaseRestoreFileOpenService : IDatabaseRestoreFileOpenService
{
    public async Task<DatabaseBackupInfo?> SelectBackupAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var owner = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner?.StorageProvider.CanOpen != true) return null;
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select database backup to restore",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("SQLite database backup") { Patterns = ["*.db"] }]
        });
        cancellationToken.ThrowIfCancellationRequested();
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path is null) return null;
        var file = new FileInfo(path);
        return new DatabaseBackupInfo
        {
            FilePath = file.FullName,
            FileName = file.Name,
            CreatedAt = new DateTimeOffset(file.CreationTimeUtc, TimeSpan.Zero),
            ModifiedAt = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero),
            SizeBytes = file.Length
        };
    }
}
