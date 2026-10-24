using StashAndBench.Application.Backup;

namespace StashAndBench.Desktop.Services;

public interface IDatabaseRestoreFileOpenService
{
    Task<DatabaseBackupInfo?> SelectBackupAsync(CancellationToken cancellationToken);
}
