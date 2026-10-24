using System.Text.Json;
using ModelKitManager.Application.ConsumablePhotos;

namespace ModelKitManager.Desktop.Configuration;

internal static class DesktopConsumablePhotoConfiguration
{
    public static ConsumablePhotoOptions Load(string? settingsPath = null)
    {
        var options = new ConsumablePhotoOptions();
        settingsPath ??= Path.Combine(
            AppContext.BaseDirectory,
            ConfigurationNames.SettingsFileName);

        if (File.Exists(settingsPath))
        {
            ApplySettingsFile(options, settingsPath);
        }

        ConsumablePhotoOptionsValidator.Validate(options);
        return options;
    }

    private static void ApplySettingsFile(
        ConsumablePhotoOptions options,
        string settingsPath)
    {
        using var stream = File.OpenRead(settingsPath);
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty(
                ConfigurationNames.Sections.ConsumablePhotos,
                out var section)
            || section.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        ApplyInt(
            section,
            nameof(options.MaximumSourceFileSizeBytes),
            value => options.MaximumSourceFileSizeBytes = value);
        ApplyLong(
            section,
            nameof(options.MaximumSourcePixelCount),
            value => options.MaximumSourcePixelCount = value);
        ApplyInt(
            section,
            nameof(options.MaximumStoredImageDimension),
            value => options.MaximumStoredImageDimension = value);
        ApplyInt(
            section,
            nameof(options.MaximumStoredImageSizeBytes),
            value => options.MaximumStoredImageSizeBytes = value);
        ApplyInt(
            section,
            nameof(options.ThumbnailMaximumDimension),
            value => options.ThumbnailMaximumDimension = value);
        ApplyInt(
            section,
            nameof(options.MaximumThumbnailSizeBytes),
            value => options.MaximumThumbnailSizeBytes = value);
    }

    private static void ApplyInt(
        JsonElement section,
        string propertyName,
        Action<int> apply)
    {
        if (section.TryGetProperty(propertyName, out var property)
            && property.TryGetInt32(out var value))
        {
            apply(value);
        }
    }

    private static void ApplyLong(
        JsonElement section,
        string propertyName,
        Action<long> apply)
    {
        if (section.TryGetProperty(propertyName, out var property)
            && property.TryGetInt64(out var value))
        {
            apply(value);
        }
    }
}
