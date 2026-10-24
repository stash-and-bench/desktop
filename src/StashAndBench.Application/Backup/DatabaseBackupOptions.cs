namespace StashAndBench.Application.Backup;

public sealed class DatabaseBackupOptions
{
    public string? FallbackBackupFolder { get; set; }

    public bool UseOneDriveWhenAvailable { get; set; } = true;
}
