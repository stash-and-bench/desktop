namespace ModelKitManager.Application.Backup;

public sealed class DatabaseBackupInfo
{
    public string FilePath { get; init; } = string.Empty;

    public string FileName { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ModifiedAt { get; init; }

    public long SizeBytes { get; init; }
}
