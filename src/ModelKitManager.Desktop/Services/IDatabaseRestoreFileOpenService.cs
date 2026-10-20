using ModelKitManager.Application.Backup;

namespace ModelKitManager.Desktop.Services;

public interface IDatabaseRestoreFileOpenService
{
    Task<DatabaseBackupInfo?> SelectBackupAsync(CancellationToken cancellationToken);
}
