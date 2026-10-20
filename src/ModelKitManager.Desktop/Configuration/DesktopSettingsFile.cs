using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopSettingsFile
{
    private const string SettingsDirectoryName = "ModelKitManager";
    private const string SettingsFileName = "desktop-settings.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static DesktopSettings Load(string? settingsPath = null)
    {
        settingsPath ??= GetSettingsPath();
        if (!File.Exists(settingsPath))
        {
            return new DesktopSettings();
        }

        try
        {
            using var stream = File.OpenRead(settingsPath);
            return JsonSerializer.Deserialize<DesktopSettings>(stream) ?? new DesktopSettings();
        }
        catch (IOException)
        {
            return new DesktopSettings();
        }
        catch (JsonException)
        {
            return new DesktopSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new DesktopSettings();
        }
    }

    public static void Save(DesktopSettings settings, string? settingsPath = null)
    {
        try
        {
            settingsPath ??= GetSettingsPath();
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath) ?? AppContext.BaseDirectory);

            using var stream = File.Create(settingsPath);
            JsonSerializer.Serialize(stream, settings, SerializerOptions);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string GetSettingsPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var rootPath = string.IsNullOrWhiteSpace(localAppData)
            ? AppContext.BaseDirectory
            : localAppData;

        return Path.Combine(rootPath, SettingsDirectoryName, SettingsFileName);
    }
}

internal sealed record DesktopSettings
{
    public string? Theme { get; init; }

    public string? LocalCurrency { get; init; }
}
