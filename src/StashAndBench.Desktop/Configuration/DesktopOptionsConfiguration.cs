using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using StashAndBench.Application.Configuration;

namespace StashAndBench.Desktop.Configuration;

internal static class DesktopOptionsConfiguration
{
    internal static IConfiguration Load(string path)
    {
        var values = new Dictionary<string, string?>
        {
            [$"{ConfigurationNames.Sections.Backup}:{ConfigurationNames.Values.FallbackBackupFolder}"] =
                GetDefaultFallbackBackupFolder()
        };
        if (File.Exists(path))
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            // Keep the original, case-sensitive JSON names and token handling.
            // A general JSON provider would also accept previously ignored settings.
            ReadStrings(document.RootElement, ConfigurationNames.Sections.Backup,
                [ConfigurationNames.Values.FallbackBackupFolder], values);
            ReadStrings(document.RootElement, ConfigurationNames.Sections.Currency,
                [ConfigurationNames.Values.LocalCurrency, ConfigurationNames.Values.DefaultOriginalCurrency,
                 ConfigurationNames.Values.ExchangeRateApiBaseUrl], values);
            if (TryGetSection(document.RootElement, ConfigurationNames.Sections.Currency, out var currency)
                && currency.TryGetProperty(ConfigurationNames.Values.BaseCurrencies, out var currencies)
                && currencies.ValueKind == JsonValueKind.Array)
            {
                var key = $"{ConfigurationNames.Sections.Currency}:{ConfigurationNames.Values.BaseCurrencies}";
                // An empty array must still replace the defaults and fail validation.
                values[key] = string.Empty;
                var index = 0;
                foreach (var item in currencies.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String))
                    values[$"{key}:{index++}"] = item.GetString() ?? string.Empty;
            }
            if (TryGetSection(document.RootElement, ConfigurationNames.Sections.ConsumablePhotos, out var photos))
            {
                foreach (var name in new[]
                {
                    ConfigurationNames.Values.MaximumSourceFileSizeBytes,
                    ConfigurationNames.Values.MaximumStoredImageDimension,
                    ConfigurationNames.Values.MaximumStoredImageSizeBytes,
                    ConfigurationNames.Values.ThumbnailMaximumDimension,
                    ConfigurationNames.Values.MaximumThumbnailSizeBytes
                })
                {
                    if (photos.TryGetProperty(name, out var property) && property.TryGetInt32(out var value))
                        values[$"{ConfigurationNames.Sections.ConsumablePhotos}:{name}"] = value.ToString(CultureInfo.InvariantCulture);
                }
                if (photos.TryGetProperty(ConfigurationNames.Values.MaximumSourcePixelCount, out var pixels)
                    && pixels.TryGetInt64(out var pixelCount))
                    values[$"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumSourcePixelCount}"] =
                        pixelCount.ToString(CultureInfo.InvariantCulture);
            }
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static void ReadStrings(JsonElement root, string sectionName, string[] names,
        Dictionary<string, string?> values)
    {
        if (!TryGetSection(root, sectionName, out var section)) return;
        foreach (var name in names)
            if (section.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
                values[$"{sectionName}:{name}"] = property.GetString() ?? string.Empty;
    }

    private static bool TryGetSection(JsonElement root, string name, out JsonElement section) =>
        root.TryGetProperty(name, out section) && section.ValueKind == JsonValueKind.Object;

    private static string GetDefaultFallbackBackupFolder()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var rootPath = string.IsNullOrWhiteSpace(localAppData) ? AppContext.BaseDirectory : localAppData;
        return Path.Combine(rootPath, ApplicationPaths.ApplicationFolderName, ApplicationPaths.BackupFolderName);
    }
}
