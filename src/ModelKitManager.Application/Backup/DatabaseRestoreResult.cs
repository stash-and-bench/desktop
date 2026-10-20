namespace ModelKitManager.Application.Backup;

public sealed class DatabaseRestoreResult
{
    public bool Success { get; init; }

    public string? RestoredFromPath { get; init; }

    public string? SafetyBackupPath { get; init; }

    public bool RestartRequired { get; init; }

    public bool CurrentDatabaseUnchanged { get; init; }

    public string? ErrorMessage { get; init; }

    public static DatabaseRestoreResult Succeeded(
        string restoredFromPath,
        string safetyBackupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(restoredFromPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(safetyBackupPath);

        return new DatabaseRestoreResult
        {
            Success = true,
            RestoredFromPath = restoredFromPath,
            SafetyBackupPath = safetyBackupPath,
            RestartRequired = true
        };
    }

    public static DatabaseRestoreResult Failed(
        string errorMessage,
        string? safetyBackupPath = null,
        bool currentDatabaseUnchanged = true,
        bool restartRequired = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        return new DatabaseRestoreResult
        {
            Success = false,
            SafetyBackupPath = safetyBackupPath,
            CurrentDatabaseUnchanged = currentDatabaseUnchanged,
            RestartRequired = restartRequired,
            ErrorMessage = errorMessage
        };
    }
}
