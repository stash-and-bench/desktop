namespace ModelKitManager.Application.Backup;

/// <summary>Application-wide database availability. Only a new process clears RestartRequired.</summary>
public interface IDatabaseOperationState
{
    bool IsRestoring { get; }
    bool RestartRequired { get; }
    string? SafetyBackupPath { get; }
    event EventHandler? Changed;
}
