using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using StashAndBench.Application.Backup;
using StashAndBench.Application.Configuration;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Infrastructure.Backup;

public sealed class SqliteDatabaseRestoreService : IDatabaseRestoreService
{
    private readonly ModelKitDatabaseOptions _databaseOptions;
    private readonly IDatabaseBackupLocationProvider _locationProvider;
    private readonly DatabaseOperationCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SqliteDatabaseRestoreService> _logger;

    public SqliteDatabaseRestoreService(
        ModelKitDatabaseOptions options,
        IDatabaseBackupLocationProvider locationProvider,
        DatabaseOperationCoordinator coordinator,
        TimeProvider timeProvider,
        ILogger<SqliteDatabaseRestoreService> logger)
    {
        _databaseOptions = options;
        _locationProvider = locationProvider;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public Task<IReadOnlyList<DatabaseBackupInfo>> GetAvailableBackupsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var locations = _locationProvider.GetLocations();
        if (!locations.CanResolveBackupDestination || !Directory.Exists(locations.BackupDestinationPath))
            return Task.FromResult<IReadOnlyList<DatabaseBackupInfo>>([]);

        return Task.FromResult<IReadOnlyList<DatabaseBackupInfo>>(Directory
            .EnumerateFiles(locations.BackupDestinationPath, "*.db", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Select(file => new DatabaseBackupInfo
            {
                FilePath = file.FullName,
                FileName = file.Name,
                CreatedAt = new DateTimeOffset(file.CreationTimeUtc, TimeSpan.Zero),
                ModifiedAt = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero),
                SizeBytes = file.Length
            })
            .OrderByDescending(backup => backup.ModifiedAt)
            .ThenBy(backup => backup.FileName, StringComparer.OrdinalIgnoreCase)
            .ToArray());
    }

    public Task<DatabaseRestoreResult> RestoreAsync(string backupFilePath, CancellationToken cancellationToken) =>
        Task.Run(() => RestoreCoreAsync(backupFilePath, cancellationToken), CancellationToken.None);

    private async Task<DatabaseRestoreResult> RestoreCoreAsync(string backupFilePath, CancellationToken cancellationToken)
    {
        string? safetyBackupPath = null;
        string? stagedPath = null;
        string? displacedPath = null;
        var databasePath = Path.GetFullPath(_databaseOptions.DatabasePath);
        byte[]? originalHash = null;
        var replacementAttempted = false;
        var replacementCompleted = false;
        var phase = "validating the backup";

        // Failures and cancellation before replacement release exclusivity. Once replacement has
        // happened (or its outcome is uncertain), this process must never reopen the database.
        using var exclusive = await _coordinator.BeginRestoreAsync(cancellationToken);
        try
        {
            var backupPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(backupFilePath.Trim()));
            if (StringComparer.OrdinalIgnoreCase.Equals(backupPath, databasePath))
                return DatabaseRestoreResult.Failed("Selected backup file is the active database file.");
            if (!File.Exists(backupPath))
                return DatabaseRestoreResult.Failed($"Backup file was not found at {backupPath}.");
            if (!".db".Equals(Path.GetExtension(backupPath), StringComparison.OrdinalIgnoreCase))
                return DatabaseRestoreResult.Failed("Selected backup file must have a .db extension.");
            if (!await HasSqliteHeaderAsync(backupPath, cancellationToken))
                return DatabaseRestoreResult.Failed("Selected backup file does not look like a SQLite database.");
            if (!File.Exists(databasePath))
                return DatabaseRestoreResult.Failed($"Active database file was not found at {databasePath}.");

            stagedPath = Path.Combine(Path.GetDirectoryName(databasePath)!, $"{ApplicationPaths.FileNameStem}-restore-{Guid.NewGuid():N}.db");
            try
            {
                // SQLite's backup API takes a consistent snapshot, including committed WAL data.
                await using (var source = CreateConnection(backupPath, SqliteOpenMode.ReadOnly))
                await using (var staged = CreateConnection(stagedPath, SqliteOpenMode.ReadWriteCreate))
                {
                    await source.OpenAsync(cancellationToken);
                    await staged.OpenAsync(cancellationToken);
                    source.BackupDatabase(staged);
                }
                await new RestoreCompatibilityValidator(_timeProvider).ValidateAndUpgradeAsync(stagedPath, cancellationToken);
                await CheckpointAsync(stagedPath, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Restore source {BackupPath} is incompatible or could not be staged.", backupPath);
                return DatabaseRestoreResult.Failed("Selected backup is not compatible with Stash & Bench or could not be read. The current database was left unchanged.");
            }

            phase = "creating the safety backup";
            safetyBackupPath = await CreateSafetyBackupAsync(databasePath, cancellationToken);
            _coordinator.SetSafetyBackup(safetyBackupPath);

            // SQLite reports a busy checkpoint as a result row, not an exception. Never
            // delete WAL files unless every frame was checkpointed.
            phase = "checkpointing the active database";
            await CheckpointAsync(databasePath, cancellationToken);
            SqliteConnection.ClearAllPools();
            phase = "preparing database replacement";
            File.Delete(databasePath + "-wal");
            File.Delete(databasePath + "-shm");
            originalHash = await HashAsync(databasePath, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            displacedPath = Path.Combine(Path.GetDirectoryName(databasePath)!, $"{ApplicationPaths.FileNameStem}-displaced-{Guid.NewGuid():N}.db");
            replacementAttempted = true;
            phase = "replacing the active database";
            // From here cancellation cannot turn a committed replacement into a canceled result.
            File.Replace(stagedPath, databasePath, displacedPath, ignoreMetadataErrors: true);
            replacementCompleted = true;
            _coordinator.RequireRestart();

            _logger.LogInformation("Restored {BackupPath}. Safety backup retained at {SafetyBackupPath}.", backupPath, safetyBackupPath);
            return DatabaseRestoreResult.Succeeded(backupPath, safetyBackupPath);
        }
        catch (OperationCanceledException) when (!replacementAttempted)
        {
            _logger.LogInformation("Restore canceled before replacement. Safety backup: {SafetyBackupPath}.", safetyBackupPath);
            throw;
        }
        catch (Exception ex)
        {
            var unchanged = !replacementAttempted || (!replacementCompleted && await MatchesHashAsync(databasePath, originalHash));
            if (!unchanged) _coordinator.RequireRestart();
            _logger.LogError(ex, "Restore failed. Current database unchanged: {Unchanged}. Safety backup: {SafetyBackupPath}. Displaced file: {DisplacedPath}.",
                unchanged, safetyBackupPath, displacedPath);
            return DatabaseRestoreResult.Failed(
                unchanged
                    ? $"Restore failed while {phase}. The current database was left unchanged. A database or file may be locked, or the destination may be unavailable. Close other database tools before retrying."
                    : "Database replacement could not be verified. Close the application before recovery. Preserve the safety backup and use it to recover the catalog if needed.",
                safetyBackupPath, unchanged, restartRequired: !unchanged);
        }
        finally
        {
            if (stagedPath is not null)
            {
                TryDelete(stagedPath);
                TryDelete(stagedPath + "-wal");
                TryDelete(stagedPath + "-shm");
            }
            // Keep the displaced file on uncertain failure as additional recovery evidence.
            if (replacementCompleted && displacedPath is not null)
                TryDelete(displacedPath);
        }
    }

    private async Task<string> CreateSafetyBackupAsync(string databasePath, CancellationToken cancellationToken)
    {
        var locations = _locationProvider.GetLocations();
        if (!locations.CanResolveBackupDestination)
            throw new InvalidOperationException($"Cannot create a safety backup: {locations.BackupDestinationDescription}");
        Directory.CreateDirectory(locations.BackupDestinationPath);
        var timestamp = _timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var path = Path.Combine(locations.BackupDestinationPath, $"{ApplicationPaths.FileNameStem}-before-restore-{timestamp}-{Guid.NewGuid():N}.db");
        try
        {
            await using var connection = CreateConnection(databasePath, SqliteOpenMode.ReadWrite);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = $"VACUUM INTO '{path.Replace("'", "''", StringComparison.Ordinal)}';";
            await command.ExecuteNonQueryAsync(cancellationToken);
            return path;
        }
        catch
        {
            TryDelete(path); // Only incomplete backups are disposable.
            throw;
        }
    }

    private static async Task CheckpointAsync(string path, CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection(path, SqliteOpenMode.ReadWrite);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)
                || reader.GetInt32(0) != 0 || reader.GetInt64(1) != reader.GetInt64(2))
                throw new IOException("SQLite could not completely checkpoint the database. Its WAL files were preserved.");
        }
        // A writer with no committed WAL frames can still yield an apparently complete
        // checkpoint. Verify that it is possible to obtain SQLite's exclusive write lock.
        command.CommandText = "BEGIN EXCLUSIVE; ROLLBACK;";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static SqliteConnection CreateConnection(string path, SqliteOpenMode mode) => new(
        new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, Mode = mode, DefaultTimeout = 1 }.ToString());

    private static async Task<bool> HasSqliteHeaderAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var header = new byte[SqliteHeader.Length];
        return await stream.ReadAsync(header, cancellationToken) == header.Length && header.SequenceEqual(SqliteHeader);
    }

    private static async Task<byte[]> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return await SHA256.HashDataAsync(stream, cancellationToken);
    }

    private static async Task<bool> MatchesHashAsync(string path, byte[]? hash)
    {
        try
        {
            if (hash is null) return false;
            var current = await HashAsync(path, CancellationToken.None);
            return hash.SequenceEqual(current);
        }
        catch (Exception) { return false; }
    }

    private void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { _logger.LogWarning(ex, "Could not remove temporary restore file {Path}.", path); }
    }
}
