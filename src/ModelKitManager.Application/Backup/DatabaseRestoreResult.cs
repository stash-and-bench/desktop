namespace ModelKitManager.Application.Backup;

public sealed class DatabaseRestoreResult
{
    public bool Success { get; init; }

    public string? RestoredFromPath { get; init; }

    public string? SafetyBackupPath { get; init; }

    public bool RestartRecommended { get; init; }

    public string? ErrorMessage { get; init; }

    public static DatabaseRestoreResult Succeeded(
        string restoredFromPath,
        string safetyBackupPath,
        bool restartRecommended)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(restoredFromPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(safetyBackupPath);

        return new DatabaseRestoreResult
        {
            Success = true,
            RestoredFromPath = restoredFromPath,
            SafetyBackupPath = safetyBackupPath,
            RestartRecommended = restartRecommended
        };
    }

    public static DatabaseRestoreResult Failed(
        string errorMessage,
        string? safetyBackupPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        return new DatabaseRestoreResult
        {
            Success = false,
            SafetyBackupPath = safetyBackupPath,
            ErrorMessage = errorMessage
        };
    }
}
