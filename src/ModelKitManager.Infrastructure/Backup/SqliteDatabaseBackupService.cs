using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

public sealed class SqliteDatabaseBackupService
    : IDatabaseBackupService, IDatabaseBackupLocationProvider
{
    private const string BackupFilePrefix = "model-kits-backup";

    private readonly IDbContextFactory<ModelKitManagerDbContext>
        _dbContextFactory;
    private readonly ModelKitDatabaseOptions _databaseOptions;
    private readonly DatabaseBackupDestinationResolver _destinationResolver;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SqliteDatabaseBackupService> _logger;

    public SqliteDatabaseBackupService(
        IDbContextFactory<ModelKitManagerDbContext> dbContextFactory,
        ModelKitDatabaseOptions options,
        DatabaseBackupDestinationResolver destinationResolver,
        ILogger<SqliteDatabaseBackupService> logger,
        TimeProvider timeProvider)
    {
        _dbContextFactory = dbContextFactory;
        _databaseOptions = options;
        _destinationResolver = destinationResolver;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public DatabaseBackupLocations GetLocations()
    {
        var destination = _destinationResolver.Resolve();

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

            var backupPath = CreateAvailableBackupPath(locations.BackupDestinationPath, _timeProvider.GetLocalNow().DateTime);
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
}
