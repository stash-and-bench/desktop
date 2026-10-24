namespace StashAndBench.Application.Backup;

public interface IDatabaseBackupLocationProvider
{
    DatabaseBackupLocations GetLocations();
}
