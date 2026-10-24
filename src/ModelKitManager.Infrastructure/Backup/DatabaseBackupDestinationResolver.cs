using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

public sealed class DatabaseBackupDestinationResolver
{
    private const string BackupFolderName = "Backups";
    private readonly DatabaseBackupOptions _options;

    public DatabaseBackupDestinationResolver(DatabaseBackupOptions options)
    {
        _options = options;
    }

    internal BackupDestinationResolution Resolve()
    {
        var oneDriveRoot = Environment.GetEnvironmentVariable("OneDrive");
        if (_options.UseOneDriveWhenAvailable
            && !string.IsNullOrWhiteSpace(oneDriveRoot))
        {
            var expandedOneDriveRoot = Environment.ExpandEnvironmentVariables(oneDriveRoot.Trim());
            if (Directory.Exists(expandedOneDriveRoot))
            {
                return BackupDestinationResolution.Available(
                    Path.Combine(expandedOneDriveRoot, ModelKitManagerDatabase.ApplicationFolderName, BackupFolderName),
                    "OneDrive backup folder");
            }
        }

        var fallbackBackupFolder = ResolveFallbackBackupFolder();
        if (!string.IsNullOrWhiteSpace(fallbackBackupFolder))
        {
            var description = !_options.UseOneDriveWhenAvailable
                ? "Configured backup folder"
                : string.IsNullOrWhiteSpace(oneDriveRoot)
                    ? "Configured fallback backup folder because the OneDrive environment variable is not available"
                    : "Configured fallback backup folder because the OneDrive folder could not be found";

            return BackupDestinationResolution.Available(fallbackBackupFolder, description);
        }

        var failure = !_options.UseOneDriveWhenAvailable
            ? "No backup folder is configured."
            : string.IsNullOrWhiteSpace(oneDriveRoot)
            ? "OneDrive environment variable is not available and no fallback backup folder is configured."
            : $"OneDrive folder could not be found at {oneDriveRoot} and no fallback backup folder is configured.";

        return BackupDestinationResolution.Unavailable(failure);
    }

    private string? ResolveFallbackBackupFolder()
    {
        if (string.IsNullOrWhiteSpace(_options.FallbackBackupFolder))
        {
            return null;
        }

        var expandedPath = Environment.ExpandEnvironmentVariables(
            _options.FallbackBackupFolder.Trim());

        return string.IsNullOrWhiteSpace(expandedPath)
            ? null
            : Path.GetFullPath(expandedPath);
    }

    internal sealed record BackupDestinationResolution(string? Path, bool IsAvailable, string Description)
    {
        public static BackupDestinationResolution Available(string path, string description)
        {
            return new BackupDestinationResolution(path, true, description);
        }

        public static BackupDestinationResolution Unavailable(string description)
        {
            return new BackupDestinationResolution(null, false, description);
        }
    }
}
