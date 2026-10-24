namespace ModelKitManager.Desktop.Configuration;

public enum SettingsPersistenceStatus
{
    Defaults,
    Loaded,
    Recovered,
    Saved,
    AccessDenied,
    IoFailure
}

public sealed record SettingsPersistenceResult(SettingsPersistenceStatus Status, string Message)
{
    public static SettingsPersistenceResult Saved { get; } = new(SettingsPersistenceStatus.Saved, "Preferences saved successfully.");
    public bool IsSaved => Status == SettingsPersistenceStatus.Saved;
    public bool IsFailure => Status is SettingsPersistenceStatus.AccessDenied or SettingsPersistenceStatus.IoFailure;
}
