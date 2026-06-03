namespace ModelKitManager.Application.Backup;

public interface IDatabaseBackupService
{
    Task<DatabaseBackupResult> BackupAsync(CancellationToken cancellationToken);
}
