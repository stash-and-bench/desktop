using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

public sealed class SqliteDatabaseRestoreService(
    ModelKitDatabaseOptions databaseOptions,
    IDatabaseBackupLocationProvider locationProvider,
    ILogger<SqliteDatabaseRestoreService> logger)
    : IDatabaseRestoreService
{
    private const string DatabaseExtension = ".db";
    private const string SafetyBackupFilePrefix = "model-kits-before-restore";
    private const string TempRestoreFilePrefix = "model-kits-restore";

    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    private static readonly string[] ExpectedTables =
    [
        "ModelKits",
        "Manufacturers",
        "Scales",
        "Sellers",
        "KitKinds"
    ];

    public Task<IReadOnlyList<DatabaseBackupInfo>> GetAvailableBackupsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var locations = locationProvider.GetLocations();
        logger.LogInformation(
            "Discovering database backups in {BackupDestinationPath}. Available: {CanResolveBackupDestination}",
            locations.BackupDestinationPath,
            locations.CanResolveBackupDestination);

        if (!locations.CanResolveBackupDestination || !Directory.Exists(locations.BackupDestinationPath))
        {
            return Task.FromResult<IReadOnlyList<DatabaseBackupInfo>>([]);
        }

        var backups = Directory
            .EnumerateFiles(locations.BackupDestinationPath, "*.db", SearchOption.TopDirectoryOnly)
            .Select(CreateBackupInfo)
            .OrderByDescending(backup => backup.ModifiedAt)
            .ThenBy(backup => backup.FileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        logger.LogInformation("Discovered {BackupCount} database backup files.", backups.Length);

        return Task.FromResult<IReadOnlyList<DatabaseBackupInfo>>(backups);
    }

    public async Task<DatabaseRestoreResult> RestoreAsync(
        string backupFilePath,
        CancellationToken cancellationToken)
    {
        string? safetyBackupPath = null;

        try
        {
            var backupPath = ResolveFullPath(backupFilePath);
            var databasePath = ResolveFullPath(databaseOptions.DatabasePath);

            logger.LogInformation("Starting database restore from {BackupFilePath}.", backupPath);

            var validationResult = await ValidateRestoreSourceAsync(
                backupPath,
                databasePath,
                cancellationToken);

            if (!validationResult.IsValid)
            {
                logger.LogWarning("Database restore validation failed: {ValidationMessage}", validationResult.Message);
                return DatabaseRestoreResult.Failed(validationResult.Message);
            }

            if (!File.Exists(databasePath))
            {
                return DatabaseRestoreResult.Failed($"Active database file was not found at {databasePath}.");
            }

            safetyBackupPath = await CreateSafetyBackupAsync(databasePath, cancellationToken);
            await CheckpointActiveDatabaseAsync(databasePath, cancellationToken);

            ReplaceActiveDatabase(backupPath, databasePath);

            logger.LogInformation(
                "Database restore succeeded from {BackupFilePath}. Safety backup: {SafetyBackupPath}",
                backupPath,
                safetyBackupPath);

            return DatabaseRestoreResult.Succeeded(
                backupPath,
                safetyBackupPath,
                restartRecommended: true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SqliteException ex) when (IsDatabaseLocked(ex))
        {
            logger.LogWarning(ex, "Database restore could not continue because the database is locked.");
            return DatabaseRestoreResult.Failed(
                "Restore cannot proceed because the database is currently in use. Close other operations or restart the app, then try again.",
                safetyBackupPath);
        }
        catch (IOException ex) when (IsLikelyDatabaseLock(ex))
        {
            logger.LogWarning(ex, "Database restore could not replace the active database because the file is locked.");
            return DatabaseRestoreResult.Failed(
                "Restore cannot proceed because the database file is currently in use. Close other operations or restart the app, then try again.",
                safetyBackupPath);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Database restore failed.");
            return DatabaseRestoreResult.Failed(
                "Restore failed and the current database was left unchanged.",
                safetyBackupPath);
        }
    }

    private async Task<RestoreSourceValidationResult> ValidateRestoreSourceAsync(
        string backupPath,
        string databasePath,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Validating database backup {BackupFilePath}.", backupPath);

        if (!File.Exists(backupPath))
        {
            return RestoreSourceValidationResult.Invalid($"Backup file was not found at {backupPath}.");
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(backupPath, databasePath))
        {
            return RestoreSourceValidationResult.Invalid("Selected backup file is the active database file.");
        }

        if (!DatabaseExtension.Equals(Path.GetExtension(backupPath), StringComparison.OrdinalIgnoreCase))
        {
            return RestoreSourceValidationResult.Invalid("Selected backup file must have a .db extension.");
        }

        if (!await HasSqliteHeaderAsync(backupPath, cancellationToken))
        {
            return RestoreSourceValidationResult.Invalid("Selected backup file does not look like a SQLite database.");
        }

        await using var connection = CreateSqliteConnection(backupPath, readOnly: true);
        await connection.OpenAsync(cancellationToken);

        var integrityCheckResult = await ExecuteScalarStringAsync(
            connection,
            "PRAGMA integrity_check;",
            cancellationToken);

        logger.LogInformation(
            "SQLite integrity check for {BackupFilePath} returned {IntegrityCheckResult}.",
            backupPath,
            integrityCheckResult);

        if (!"ok".Equals(integrityCheckResult, StringComparison.OrdinalIgnoreCase))
        {
            return RestoreSourceValidationResult.Invalid(
                $"Selected backup failed SQLite integrity check: {integrityCheckResult}.");
        }

        var missingTables = await GetMissingExpectedTablesAsync(connection, cancellationToken);
        if (missingTables.Count > 0)
        {
            logger.LogWarning(
                "Database backup {BackupFilePath} is missing expected tables: {MissingTables}.",
                backupPath,
                string.Join(", ", missingTables));
            return RestoreSourceValidationResult.Invalid(
                "Selected backup is not compatible with Model Kit Manager.");
        }

        return RestoreSourceValidationResult.Valid();
    }

    private async Task<string> CreateSafetyBackupAsync(
        string databasePath,
        CancellationToken cancellationToken)
    {
        var locations = locationProvider.GetLocations();
        if (!locations.CanResolveBackupDestination)
        {
            throw new InvalidOperationException(
                $"Restore cannot create a safety backup: {locations.BackupDestinationDescription}");
        }

        Directory.CreateDirectory(locations.BackupDestinationPath);

        var safetyBackupPath = CreateAvailableSafetyBackupPath(locations.BackupDestinationPath, DateTime.Now);
        logger.LogInformation("Creating safety backup at {SafetyBackupPath}.", safetyBackupPath);

        await using var connection = CreateSqliteConnection(databasePath, readOnly: false);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"VACUUM INTO {CreateSqlStringLiteral(safetyBackupPath)}";
        await command.ExecuteNonQueryAsync(cancellationToken);

        logger.LogInformation("Safety backup created at {SafetyBackupPath}.", safetyBackupPath);

        return safetyBackupPath;
    }

    private static async Task CheckpointActiveDatabaseAsync(
        string databasePath,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateSqliteConnection(databasePath, readOnly: false);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void ReplaceActiveDatabase(
        string backupPath,
        string databasePath)
    {
        var databaseDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("The configured database path must include a directory.");
        var tempRestorePath = CreateAvailableTempRestorePath(databaseDirectory);

        try
        {
            File.Copy(backupPath, tempRestorePath, overwrite: false);
            SqliteConnection.ClearAllPools();
            File.Replace(tempRestorePath, databasePath, null, ignoreMetadataErrors: true);
            DeleteSqliteSidecarFiles(databasePath);
        }
        finally
        {
            TryDelete(tempRestorePath);
        }
    }

    private static async Task<bool> HasSqliteHeaderAsync(
        string backupPath,
        CancellationToken cancellationToken)
    {
        await using var stream = File.Open(
            backupPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);

        if (stream.Length < SqliteHeader.Length)
        {
            return false;
        }

        var buffer = new byte[SqliteHeader.Length];
        var bytesRead = await stream.ReadAsync(buffer, cancellationToken);

        return bytesRead == SqliteHeader.Length && buffer.SequenceEqual(SqliteHeader);
    }

    private static async Task<IReadOnlyList<string>> GetMissingExpectedTablesAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            existingTables.Add(reader.GetString(0));
        }

        return ExpectedTables
            .Where(expectedTable => !existingTables.Contains(expectedTable))
            .ToArray();
    }

    private static async Task<string> ExecuteScalarStringAsync(
        SqliteConnection connection,
        string commandText,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return Convert.ToString(result, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static SqliteConnection CreateSqliteConnection(string databasePath, bool readOnly)
    {
        var connectionStringBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite
        };

        return new SqliteConnection(connectionStringBuilder.ToString());
    }

    private static string ResolveFullPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim()));
    }

    private static DatabaseBackupInfo CreateBackupInfo(string filePath)
    {
        var fileInfo = new FileInfo(filePath);

        return new DatabaseBackupInfo
        {
            FilePath = fileInfo.FullName,
            FileName = fileInfo.Name,
            CreatedAt = new DateTimeOffset(fileInfo.CreationTimeUtc, TimeSpan.Zero),
            ModifiedAt = new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero),
            SizeBytes = fileInfo.Length
        };
    }

    private static string CreateAvailableSafetyBackupPath(string backupDestinationPath, DateTime timestamp)
    {
        var timestampText = timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var baseFileName = $"{SafetyBackupFilePrefix}-{timestampText}";
        var safetyBackupPath = Path.Combine(backupDestinationPath, $"{baseFileName}.db");

        for (var suffix = 1; File.Exists(safetyBackupPath); suffix++)
        {
            safetyBackupPath = Path.Combine(backupDestinationPath, $"{baseFileName}-{suffix}.db");
        }

        return safetyBackupPath;
    }

    private static string CreateAvailableTempRestorePath(string databaseDirectory)
    {
        var timestampText = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var baseFileName = $"{TempRestoreFilePrefix}-{timestampText}";
        var tempRestorePath = Path.Combine(databaseDirectory, $"{baseFileName}.tmp");

        for (var suffix = 1; File.Exists(tempRestorePath); suffix++)
        {
            tempRestorePath = Path.Combine(databaseDirectory, $"{baseFileName}-{suffix}.tmp");
        }

        return tempRestorePath;
    }

    private static void DeleteSqliteSidecarFiles(string databasePath)
    {
        TryDelete($"{databasePath}-wal");
        TryDelete($"{databasePath}-shm");
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string CreateSqlStringLiteral(string value)
    {
        return $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";
    }

    private static bool IsDatabaseLocked(SqliteException exception)
    {
        return exception.SqliteErrorCode is 5 or 6;
    }

    private static bool IsLikelyDatabaseLock(IOException exception)
    {
        return exception.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("used by another process", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("locked", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record RestoreSourceValidationResult(bool IsValid, string Message)
    {
        public static RestoreSourceValidationResult Valid()
        {
            return new RestoreSourceValidationResult(true, string.Empty);
        }

        public static RestoreSourceValidationResult Invalid(string message)
        {
            return new RestoreSourceValidationResult(false, message);
        }
    }
}
