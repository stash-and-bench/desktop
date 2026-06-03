namespace ModelKitManager.Application.Backup;

public interface IDatabaseRestoreService
{
    Task<IReadOnlyList<DatabaseBackupInfo>> GetAvailableBackupsAsync(
        CancellationToken cancellationToken);

    Task<DatabaseRestoreResult> RestoreAsync(
        string backupFilePath,
        CancellationToken cancellationToken);
}
