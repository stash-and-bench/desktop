namespace ModelKitManager.Application.Backup;

public interface IDatabaseBackupLocationProvider
{
    DatabaseBackupLocations GetLocations();
}
