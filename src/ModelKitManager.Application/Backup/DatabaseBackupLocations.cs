namespace ModelKitManager.Application.Backup;

public sealed record DatabaseBackupLocations(
    string DatabasePath,
    string BackupDestinationPath,
    bool CanResolveBackupDestination,
    string BackupDestinationDescription);
