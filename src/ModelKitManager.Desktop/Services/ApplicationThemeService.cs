using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace ModelKitManager.Desktop.Services;

public sealed class ApplicationThemeService : IApplicationThemeService
{
    private const string SettingsDirectoryName = "ModelKitManager";
    private const string SettingsFileName = "desktop-settings.json";

    private static readonly ApplicationThemeOption[] ThemeOptions =
    [
        new(ApplicationTheme.Light, "Light", "Light surfaces with the current green accent."),
        new(ApplicationTheme.Dark, "Dark", "Dark surfaces with a softened green accent."),
        new(ApplicationTheme.Windows, "Standard Windows colors", "Windows-style neutral surfaces and blue accent."),
        new(ApplicationTheme.Bootstrap, "Bootstrap-like colors", "Bootstrap-inspired blue accent with clean light surfaces.")
    ];

    private static readonly IReadOnlyDictionary<ApplicationTheme, ThemePalette> Palettes =
        new Dictionary<ApplicationTheme, ThemePalette>
        {
            [ApplicationTheme.Light] = new(
                ThemeVariant.Light,
                "#F4F6F5",
                "#242726",
                "#ECEFED",
                "#A9B0AD",
                "#FFFFFF",
                "#EEF2F0",
                "#D9DFDC",
                "#2F6F5E",
                "#255849",
                "#1F2422",
                "#66706B"),
            [ApplicationTheme.Dark] = new(
                ThemeVariant.Dark,
                "#151819",
                "#111314",
                "#F0F3F2",
                "#9DA5A2",
                "#202426",
                "#2B3135",
                "#3A4248",
                "#4AA38B",
                "#69C3AA",
                "#F0F3F2",
                "#A9B0AD"),
            [ApplicationTheme.Windows] = new(
                ThemeVariant.Light,
                "#F3F3F3",
                "#F3F3F3",
                "#1B1B1B",
                "#5C5C5C",
                "#FFFFFF",
                "#F7F7F7",
                "#D0D0D0",
                "#0078D4",
                "#005A9E",
                "#1B1B1B",
                "#616161"),
            [ApplicationTheme.Bootstrap] = new(
                ThemeVariant.Light,
                "#F8F9FA",
                "#212529",
                "#F8F9FA",
                "#ADB5BD",
                "#FFFFFF",
                "#F1F3F5",
                "#DEE2E6",
                "#0D6EFD",
                "#0A58CA",
                "#212529",
                "#6C757D")
        };

    private readonly string _settingsPath;

    public ApplicationThemeService()
    {
        _settingsPath = Path.Combine(GetSettingsDirectory(), SettingsFileName);
        CurrentTheme = LoadTheme();
    }

    public IReadOnlyList<ApplicationThemeOption> AvailableThemes => ThemeOptions;

    public ApplicationTheme CurrentTheme { get; private set; }

    public void ApplyConfiguredTheme()
    {
        ApplyTheme(CurrentTheme, save: false);
    }

    public void ApplyTheme(ApplicationTheme theme)
    {
        ApplyTheme(theme, save: true);
    }

    private void ApplyTheme(ApplicationTheme theme, bool save)
    {
        var palette = Palettes.TryGetValue(theme, out var configuredPalette)
            ? configuredPalette
            : Palettes[ApplicationTheme.Light];

        CurrentTheme = Palettes.ContainsKey(theme)
            ? theme
            : ApplicationTheme.Light;

        var application = Avalonia.Application.Current;
        if (application is not null)
        {
            application.RequestedThemeVariant = palette.ThemeVariant;
            ApplyPalette(application.Resources, palette);
        }

        if (save)
        {
            SaveTheme(CurrentTheme);
        }
    }

    private static void ApplyPalette(IResourceDictionary resources, ThemePalette palette)
    {
        SetBrush(resources, "AppBackgroundBrush", palette.AppBackground);
        SetBrush(resources, "NavigationBackgroundBrush", palette.NavigationBackground);
        SetBrush(resources, "NavigationForegroundBrush", palette.NavigationForeground);
        SetBrush(resources, "NavigationMutedBrush", palette.NavigationMuted);
        SetBrush(resources, "SurfaceBrush", palette.Surface);
        SetBrush(resources, "SubtleSurfaceBrush", palette.SubtleSurface);
        SetBrush(resources, "BorderBrush", palette.Border);
        SetBrush(resources, "AccentBrush", palette.Accent);
        SetBrush(resources, "AccentStrongBrush", palette.AccentStrong);
        SetBrush(resources, "TextBrush", palette.Text);
        SetBrush(resources, "MutedTextBrush", palette.MutedText);
    }

    private static void SetBrush(IResourceDictionary resources, string key, Color color)
    {
        if (resources.TryGetValue(key, out var resource) && resource is SolidColorBrush brush)
        {
            brush.Color = color;
            return;
        }

        resources[key] = new SolidColorBrush(color);
    }

    private ApplicationTheme LoadTheme()
    {
        if (!File.Exists(_settingsPath))
        {
            return ApplicationTheme.Light;
        }

        try
        {
            using var stream = File.OpenRead(_settingsPath);
            var settings = JsonSerializer.Deserialize<DesktopThemeSettings>(stream);

            return Enum.TryParse(settings?.Theme, ignoreCase: true, out ApplicationTheme theme)
                && Palettes.ContainsKey(theme)
                    ? theme
                    : ApplicationTheme.Light;
        }
        catch (IOException)
        {
            return ApplicationTheme.Light;
        }
        catch (JsonException)
        {
            return ApplicationTheme.Light;
        }
        catch (UnauthorizedAccessException)
        {
            return ApplicationTheme.Light;
        }
    }

    private void SaveTheme(ApplicationTheme theme)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath) ?? AppContext.BaseDirectory);

            using var stream = File.Create(_settingsPath);
            JsonSerializer.Serialize(
                stream,
                new DesktopThemeSettings(theme.ToString()),
                new JsonSerializerOptions { WriteIndented = true });
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string GetSettingsDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var rootPath = string.IsNullOrWhiteSpace(localAppData)
            ? AppContext.BaseDirectory
            : localAppData;

        return Path.Combine(rootPath, SettingsDirectoryName);
    }

    private sealed record DesktopThemeSettings(string Theme);

    private sealed record ThemePalette(
        ThemeVariant ThemeVariant,
        string AppBackgroundHex,
        string NavigationBackgroundHex,
        string NavigationForegroundHex,
        string NavigationMutedHex,
        string SurfaceHex,
        string SubtleSurfaceHex,
        string BorderHex,
        string AccentHex,
        string AccentStrongHex,
        string TextHex,
        string MutedTextHex)
    {
        public Color AppBackground { get; } = Color.Parse(AppBackgroundHex);

        public Color NavigationBackground { get; } = Color.Parse(NavigationBackgroundHex);

        public Color NavigationForeground { get; } = Color.Parse(NavigationForegroundHex);

        public Color NavigationMuted { get; } = Color.Parse(NavigationMutedHex);

        public Color Surface { get; } = Color.Parse(SurfaceHex);

        public Color SubtleSurface { get; } = Color.Parse(SubtleSurfaceHex);

        public Color Border { get; } = Color.Parse(BorderHex);

        public Color Accent { get; } = Color.Parse(AccentHex);

        public Color AccentStrong { get; } = Color.Parse(AccentStrongHex);

        public Color Text { get; } = Color.Parse(TextHex);

        public Color MutedText { get; } = Color.Parse(MutedTextHex);
    }
}
