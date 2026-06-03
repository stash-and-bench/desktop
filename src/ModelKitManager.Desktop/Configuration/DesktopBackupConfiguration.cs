using System.Text.Json;
using ModelKitManager.Application.Backup;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopBackupConfiguration
{
    private const string SettingsFileName = "appsettings.json";
    private const string BackupSectionName = "Backup";

    public static DatabaseBackupOptions Load()
    {
        var options = new DatabaseBackupOptions
        {
            FallbackBackupFolder = GetDefaultFallbackBackupFolder()
        };
        var settingsPath = Path.Combine(AppContext.BaseDirectory, SettingsFileName);

        if (File.Exists(settingsPath))
        {
            ApplySettingsFile(options, settingsPath);
        }

        return options;
    }

    private static void ApplySettingsFile(DatabaseBackupOptions options, string settingsPath)
    {
        using var stream = File.OpenRead(settingsPath);
        using var document = JsonDocument.Parse(stream);

        if (!document.RootElement.TryGetProperty(BackupSectionName, out var backupSection)
            || backupSection.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (TryGetString(backupSection, nameof(DatabaseBackupOptions.FallbackBackupFolder), out var fallbackBackupFolder))
        {
            options.FallbackBackupFolder = fallbackBackupFolder;
        }
    }

    private static string GetDefaultFallbackBackupFolder()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var rootPath = string.IsNullOrWhiteSpace(localAppData)
            ? AppContext.BaseDirectory
            : localAppData;

        return Path.Combine(rootPath, "ModelKitManager", "Backups");
    }

    private static bool TryGetString(
        JsonElement section,
        string propertyName,
        out string value)
    {
        value = string.Empty;

        if (!section.TryGetProperty(propertyName, out var property)
            || property.ValueKind is not JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }
}
