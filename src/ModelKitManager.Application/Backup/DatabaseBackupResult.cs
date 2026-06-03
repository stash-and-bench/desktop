namespace ModelKitManager.Application.Backup;

public sealed record DatabaseBackupResult(bool Succeeded, string Message, string? BackupPath)
{
    public static DatabaseBackupResult Success(string backupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);

        return new DatabaseBackupResult(true, $"Backup created at {backupPath}", backupPath);
    }

    public static DatabaseBackupResult Failure(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new DatabaseBackupResult(false, message, null);
    }
}
