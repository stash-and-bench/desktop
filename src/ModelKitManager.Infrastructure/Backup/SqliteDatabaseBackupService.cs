using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

public sealed class SqliteDatabaseBackupService(
    IDbContextFactory<ModelKitManagerDbContext> dbContextFactory,
    ModelKitDatabaseOptions databaseOptions,
    DatabaseBackupOptions backupOptions)
    : IDatabaseBackupService, IDatabaseBackupLocationProvider
{
    private const string BackupFolderName = "Backups";
    private const string BackupFilePrefix = "model-kits-backup";

    public DatabaseBackupLocations GetLocations()
    {
        var destination = ResolveBackupDestination();

        return new DatabaseBackupLocations(
            databaseOptions.DatabasePath,
            destination.Path ?? string.Empty,
            destination.IsAvailable,
            destination.Description);
    }

    public async Task<DatabaseBackupResult> BackupAsync(CancellationToken cancellationToken)
    {
        var locations = GetLocations();

        if (!locations.CanResolveBackupDestination)
        {
            return DatabaseBackupResult.Failure(locations.BackupDestinationDescription);
        }

        if (!File.Exists(databaseOptions.DatabasePath))
        {
            return DatabaseBackupResult.Failure($"Database file was not found at {databaseOptions.DatabasePath}.");
        }

        try
        {
            Directory.CreateDirectory(locations.BackupDestinationPath);

            var backupPath = CreateAvailableBackupPath(locations.BackupDestinationPath, DateTime.Now);
            var backupSql = $"VACUUM INTO {CreateSqlStringLiteral(backupPath)}";

            await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlRawAsync(backupSql, cancellationToken);

            return DatabaseBackupResult.Success(backupPath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return DatabaseBackupResult.Failure($"Backup failed: {ex.Message}");
        }
    }

    private BackupDestinationResolution ResolveBackupDestination()
    {
        var oneDriveRoot = Environment.GetEnvironmentVariable("OneDrive");
        if (!string.IsNullOrWhiteSpace(oneDriveRoot))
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
            var description = string.IsNullOrWhiteSpace(oneDriveRoot)
                ? "Configured fallback backup folder because the OneDrive environment variable is not available"
                : "Configured fallback backup folder because the OneDrive folder could not be found";

            return BackupDestinationResolution.Available(fallbackBackupFolder, description);
        }

        var failure = string.IsNullOrWhiteSpace(oneDriveRoot)
            ? "OneDrive environment variable is not available and no fallback backup folder is configured."
            : $"OneDrive folder could not be found at {oneDriveRoot} and no fallback backup folder is configured.";

        return BackupDestinationResolution.Unavailable(failure);
    }

    private string? ResolveFallbackBackupFolder()
    {
        if (string.IsNullOrWhiteSpace(backupOptions.FallbackBackupFolder))
        {
            return null;
        }

        var expandedPath = Environment.ExpandEnvironmentVariables(backupOptions.FallbackBackupFolder.Trim());

        return string.IsNullOrWhiteSpace(expandedPath)
            ? null
            : Path.GetFullPath(expandedPath);
    }

    private static string CreateAvailableBackupPath(string backupDestinationPath, DateTime timestamp)
    {
        var timestampText = timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var baseFileName = $"{BackupFilePrefix}-{timestampText}";
        var backupPath = Path.Combine(backupDestinationPath, $"{baseFileName}.db");

        for (var suffix = 1; File.Exists(backupPath); suffix++)
        {
            backupPath = Path.Combine(backupDestinationPath, $"{baseFileName}-{suffix}.db");
        }

        return backupPath;
    }

    private static string CreateSqlStringLiteral(string value)
    {
        return $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";
    }

    private sealed record BackupDestinationResolution(string? Path, bool IsAvailable, string Description)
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
