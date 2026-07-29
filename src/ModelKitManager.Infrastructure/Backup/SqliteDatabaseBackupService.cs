using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

public sealed class SqliteDatabaseBackupService
    : IDatabaseBackupService, IDatabaseBackupLocationProvider
{
    private const string BackupFolderName = "Backups";
    private const string BackupFilePrefix = "model-kits-backup";

    private readonly IDbContextFactory<ModelKitManagerDbContext>
        _dbContextFactory;
    private readonly ModelKitDatabaseOptions _databaseOptions;
    private readonly DatabaseBackupOptions _backupOptions;
    private readonly ILogger<SqliteDatabaseBackupService> _logger;

    public SqliteDatabaseBackupService(
        IDbContextFactory<ModelKitManagerDbContext> dbContextFactory,
        ModelKitDatabaseOptions databaseOptions,
        DatabaseBackupOptions backupOptions,
        ILogger<SqliteDatabaseBackupService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _databaseOptions = databaseOptions;
        _backupOptions = backupOptions;
        _logger = logger;
    }

    public DatabaseBackupLocations GetLocations()
    {
        var destination = ResolveBackupDestination();

        return new DatabaseBackupLocations(
            _databaseOptions.DatabasePath,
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

        if (!File.Exists(_databaseOptions.DatabasePath))
        {
            return DatabaseBackupResult.Failure(
                $"Database file was not found at {_databaseOptions.DatabasePath}.");
        }

        try
        {
            Directory.CreateDirectory(locations.BackupDestinationPath);

            var backupPath = CreateAvailableBackupPath(locations.BackupDestinationPath, DateTime.Now);
            var backupSql = $"VACUUM INTO {CreateSqlStringLiteral(backupPath)}";

            await using var dbContext =
                await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlRawAsync(backupSql, cancellationToken);

            _logger.LogInformation(
                "Database backup created at {BackupPath}.",
                backupPath);
            return DatabaseBackupResult.Success(backupPath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database backup failed.");
            return DatabaseBackupResult.Failure(
                "Backup failed. No backup file was created.");
        }
    }

    private BackupDestinationResolution ResolveBackupDestination()
    {
        var oneDriveRoot = Environment.GetEnvironmentVariable("OneDrive");
        if (_backupOptions.UseOneDriveWhenAvailable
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
            var description = !_backupOptions.UseOneDriveWhenAvailable
                ? "Configured backup folder"
                : string.IsNullOrWhiteSpace(oneDriveRoot)
                    ? "Configured fallback backup folder because the OneDrive environment variable is not available"
                    : "Configured fallback backup folder because the OneDrive folder could not be found";

            return BackupDestinationResolution.Available(fallbackBackupFolder, description);
        }

        var failure = !_backupOptions.UseOneDriveWhenAvailable
            ? "No backup folder is configured."
            : string.IsNullOrWhiteSpace(oneDriveRoot)
            ? "OneDrive environment variable is not available and no fallback backup folder is configured."
            : $"OneDrive folder could not be found at {oneDriveRoot} and no fallback backup folder is configured.";

        return BackupDestinationResolution.Unavailable(failure);
    }

    private string? ResolveFallbackBackupFolder()
    {
        if (string.IsNullOrWhiteSpace(_backupOptions.FallbackBackupFolder))
        {
            return null;
        }

        var expandedPath = Environment.ExpandEnvironmentVariables(
            _backupOptions.FallbackBackupFolder.Trim());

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
