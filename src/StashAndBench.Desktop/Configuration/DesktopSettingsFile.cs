using StashAndBench.Application.Configuration;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.Configuration;

internal static class DesktopSettingsFile
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal static DesktopSettingsReadResult Load(string settingsPath, DesktopSettingsFileOperations files)
    {
        try
        {
            using var stream = files.OpenRead(settingsPath);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return Recovered(new());

            var invalid = false;
            var theme = ReadString(document.RootElement, ConfigurationNames.Values.Theme, ref invalid);
            if (theme is not null)
            {
                if (Enum.TryParse<ApplicationTheme>(theme, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
                    theme = parsed.ToString();
                else { theme = null; invalid = true; }
            }

            var currency = ReadString(document.RootElement, ConfigurationNames.Values.LocalCurrency, ref invalid);
            if (currency is not null)
            {
                if (CurrencyCode.TryCreate(currency, out var parsed) && ExchangeRateSource.SupportedCurrencyCodes.Contains(parsed.Value))
                    currency = parsed.Value;
                else { currency = null; invalid = true; }
            }

            double? nameColumnWidth = null;
            if (document.RootElement.TryGetProperty(ConfigurationNames.Values.KitNameColumnWidth, out var width)
                && width.ValueKind != JsonValueKind.Null)
            {
                if (width.ValueKind == JsonValueKind.Number && width.TryGetDouble(out var number) && double.IsFinite(number))
                {
                    nameColumnWidth = KitListLayout.NormalizeNameColumnWidth(number);
                    invalid |= nameColumnWidth != number;
                }
                else invalid = true;
            }

            ExchangeRates? exchangeRates = null;
            if (document.RootElement.TryGetProperty(ConfigurationNames.Values.ExchangeRates, out var cache)
                && cache.ValueKind != JsonValueKind.Null)
            {
                try
                {
                    exchangeRates = cache.Deserialize<ExchangeRates>();
                    if (exchangeRates is null || !exchangeRates.IsValid()) { exchangeRates = null; invalid = true; }
                }
                catch (JsonException) { invalid = true; }
            }

            var settings = new DesktopSettings { Theme = theme, LocalCurrency = currency, KitNameColumnWidth = nameColumnWidth, ExchangeRates = exchangeRates };
            return invalid ? Recovered(settings) : new(settings,
                new(SettingsPersistenceStatus.Loaded, "Saved preferences loaded."));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(new(), new(SettingsPersistenceStatus.Defaults, "Using default preferences. Changes are saved automatically."));
        }
        catch (JsonException)
        {
            return Recovered(new());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Could not read desktop settings: {0}", ex);
            return new(new(), Failure(ex, reading: true));
        }
    }

    internal static SettingsPersistenceResult Save(DesktopSettings settings, string settingsPath, DesktopSettingsFileOperations files)
    {
        // Serialize before touching storage. The destination is never opened for writing.
        var contents = JsonSerializer.SerializeToUtf8Bytes(settings, SerializerOptions);
        var directory = Path.GetDirectoryName(settingsPath)!;
        var temporaryPath = Path.Combine(directory, $".desktop-settings-{Guid.NewGuid():N}.tmp");
        var ownsTemporaryFile = false;
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = files.CreateTemporaryFile(temporaryPath))
            {
                ownsTemporaryFile = true;
                files.WriteContents(stream, contents);
                files.FlushToDisk(stream);
            }

            // Same-directory rename is the commit boundary. Never delete or copy over the destination.
            files.Commit(temporaryPath, settingsPath);
            ownsTemporaryFile = false;
            return SettingsPersistenceResult.Saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Trace.TraceWarning("Could not save desktop settings: {0}", ex);
            return Failure(ex, reading: false);
        }
        finally
        {
            if (ownsTemporaryFile)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning("Could not remove desktop settings temporary file: {0}", ex);
                }
            }
        }
    }

    internal static string GetSettingsPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var rootPath = string.IsNullOrWhiteSpace(localAppData)
            ? AppContext.BaseDirectory
            : localAppData;

        return Path.Combine(rootPath, ApplicationPaths.ApplicationFolderName, "desktop-settings.json");
    }

    private static string? ReadString(JsonElement root, string name, ref bool invalid)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.String) return value.GetString();
        invalid = true;
        return null;
    }

    private static DesktopSettingsReadResult Recovered(DesktopSettings settings) => new(settings,
        new(SettingsPersistenceStatus.Recovered, "Some saved preferences were invalid. Valid preferences were recovered; defaults are used for the rest. Select a preference to save corrected settings."));

    private static SettingsPersistenceResult Failure(Exception exception, bool reading) => new(
        exception is UnauthorizedAccessException ? SettingsPersistenceStatus.AccessDenied : SettingsPersistenceStatus.IoFailure,
        reading
            ? "Saved preferences could not be read. Check access to the settings location, then retry."
            : "Preferences are applied for this session but could not be saved. Check access and available disk space, then retry.");
}

internal sealed record DesktopSettings
{
    public string? Theme { get; init; }

    public string? LocalCurrency { get; init; }

    public double? KitNameColumnWidth { get; init; }

    public ExchangeRates? ExchangeRates { get; init; }
}

internal sealed record DesktopSettingsReadResult(DesktopSettings Settings, SettingsPersistenceResult Result);

// Small filesystem seam for deterministic interrupted-write and access-failure verification.
internal class DesktopSettingsFileOperations
{
    public virtual Stream OpenRead(string path) => File.OpenRead(path);
    public virtual Stream CreateTemporaryFile(string path) => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    public virtual void WriteContents(Stream stream, byte[] contents) => stream.Write(contents);
    public virtual void FlushToDisk(Stream stream) => ((FileStream)stream).Flush(flushToDisk: true);
    public virtual void Commit(string temporaryPath, string destinationPath) => File.Move(temporaryPath, destinationPath, overwrite: true);
}
