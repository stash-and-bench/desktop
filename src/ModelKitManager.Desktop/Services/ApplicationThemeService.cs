using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using ModelKitManager.Desktop.Configuration;

namespace ModelKitManager.Desktop.Services;

public sealed partial class ApplicationThemeService : IApplicationThemeService
{
    private static readonly string[] BootstrapDarkOverrideKeys =
    [
        "AppBackgroundBrush",
        "NavigationBackgroundBrush",
        "NavigationForegroundBrush",
        "NavigationMutedBrush",
        "NavigationSelectionBrush",
        "AppLeftPaneGradientStartColor",
        "AppLeftPaneGradientMiddleColor",
        "AppLeftPaneGradientEndColor",
        "AppMainPaneGradientStartColor",
        "AppMainPaneGradientMiddleColor",
        "AppMainPaneGradientEndColor",
        "SurfaceBrush",
        "SubtleSurfaceBrush",
        "TertiarySurfaceBrush",
        "ElevatedSurfaceBrush",
        "InputBackgroundBrush",
        "DialogBackgroundBrush",
        "InlineCodeBackgroundBrush",
        "TextBrush",
        "MutedTextBrush",
        "TertiaryTextBrush",
        "EmphasizedTextBrush",
        "DisabledTextBrush",
        "LinkBrush",
        "LinkHoverBrush",
        "BorderBrush",
        "TranslucentBorderBrush",
        "StrongBorderBrush",
        "FocusBrush",
        "FocusRingBrush",
        "AccentBrush",
        "AccentHoverBrush",
        "AccentPressedBrush",
        "AccentStrongBrush",
        "AccentForegroundBrush",
        "SecondaryAccentBrush",
        "SecondaryAccentHoverBrush",
        "SecondaryAccentPressedBrush",
        "SecondaryEmphasisBrush",
        "SuccessBrush",
        "SuccessHoverBrush",
        "SuccessPressedBrush",
        "SuccessEmphasisBrush",
        "InfoBrush",
        "InfoEmphasisBrush",
        "WarningBrush",
        "WarningEmphasisBrush",
        "WarningForegroundBrush",
        "ErrorBrush",
        "ErrorHoverBrush",
        "ErrorPressedBrush",
        "DangerEmphasisBrush",
        "SelectionBrush",
        "SelectionBorderBrush",
        "SelectionTextBrush",
        "ValidationSuccessBrush",
        "ValidationErrorBrush",
        "PrimarySubtleBrush",
        "PrimarySubtleBorderBrush",
        "SecondarySubtleBrush",
        "SecondarySubtleBorderBrush",
        "SuccessSubtleBrush",
        "SuccessSubtleBorderBrush",
        "InfoSubtleBrush",
        "InfoSubtleBorderBrush",
        "WarningSubtleBrush",
        "WarningSubtleBorderBrush",
        "DangerSubtleBrush",
        "DangerSubtleBorderBrush",
        "PagePadding",
        "CardPadding",
        "CompactCardPadding",
        "ControlPadding",
        "CompactControlPadding",
        "DialogBorderThickness",
        "ControlCornerRadius",
        "CardCornerRadius",
        "DialogCornerRadius",
        "ControlMinHeight"
    ];

    private static readonly ApplicationThemeOption[] ThemeOptions =
    [
        new(ApplicationTheme.Light, "Light", "Light surfaces with the current green accent."),
        new(ApplicationTheme.Dark, "Dark", "Dark surfaces with a softened green accent."),
        new(ApplicationTheme.Windows, "Standard Windows colors", "Windows-style neutral surfaces and blue accent."),
        new(ApplicationTheme.Bootstrap, "Bootstrap-like colors", "Bootstrap-inspired blue accent with clean light surfaces."),
        new(ApplicationTheme.BootstrapDark, "Bootstrap Dark", "Compact dark surfaces inspired by Bootstrap 5.3 dark color mode."),
        new(ApplicationTheme.ScarletLinen, "Scarlet Linen", "Light · Warm paper, scarlet accents, and quiet ink blue. A welcoming workbench."),
        new(ApplicationTheme.JadeCircuit, "Jade Circuit", "Dark · Deep evergreen and graphite with jade and soft lilac. Precise and restful."),
        new(ApplicationTheme.PorcelainSky, "Porcelain Sky", "Light · Cool porcelain, mist blue, and a touch of garnet. Airy and composed."),
        new(ApplicationTheme.OchreCarbon, "Ochre Carbon", "Dark · Warm carbon, golden ochre, and muted sage. Grounded and industrial."),
        new(ApplicationTheme.CrimsonOrbit, "Crimson Orbit", "Dark · Blue-black surfaces, luminous coral, and icy cyan. Crisp and energetic."),
        new(ApplicationTheme.IvorySignal, "Ivory Signal", "Light · Soft ivory, deep cobalt, and brick red. Clear and quietly classic."),
        new(ApplicationTheme.MidnightHarbor, "Midnight Harbor", "Dark · Layered navy with clear azure and warm gold. Calm after hours."),
        new(ApplicationTheme.CopperField, "Copper Field", "Light · Parchment and pale stone with burnt copper and olive. Warm and tactile.")
    ];

    private static readonly IReadOnlyDictionary<ApplicationTheme, ThemePalette> Palettes =
        new Dictionary<ApplicationTheme, ThemePalette>
        {
            [ApplicationTheme.Light] = new ThemePalette
            {
                ThemeVariant = ThemeVariant.Light,
                AppBackground = Parse("#F5F5F5"),
                NavigationBackground = Parse("#F0F0F0"),
                NavigationForeground = Parse("#202020"),
                NavigationMuted = Parse("#616161"),
                NavigationSelection = Parse("#E2EAE7"),
                LeftPaneGradientStart = Parse("#F1F5F3"),
                LeftPaneGradientMiddle = Parse("#EFF2F1"),
                LeftPaneGradientEnd = Parse("#EBEEED"),
                MainPaneGradientStart = Parse("#F8F9F9"),
                MainPaneGradientMiddle = Parse("#F5F6F6"),
                MainPaneGradientEnd = Parse("#F2F4F3"),
                Surface = Parse("#FFFFFF"),
                SubtleSurface = Parse("#F8F8F8"),
                ElevatedSurface = Parse("#FFFFFF"),
                Border = Parse("#E0E0E0"),
                StrongBorder = Parse("#C7C7C7"),
                Text = Parse("#1B1B1B"),
                MutedText = Parse("#5F5F5F"),
                DisabledText = Parse("#929292"),
                Accent = Parse("#2F6F5E"),
                AccentHover = Parse("#285F50"),
                AccentPressed = Parse("#204C40"),
                AccentStrong = Parse("#255849"),
                AccentForeground = Parse("#FFFFFF"),
                Success = Parse("#0F7B4D"),
                Warning = Parse("#9A6700"),
                Error = Parse("#B42318"),
                ErrorHover = Parse("#FDE7E5"),
                Selection = Parse("#DCEBE6"),
                Focus = Parse("#0F6CBD")
            },
            [ApplicationTheme.Dark] = new ThemePalette
            {
                ThemeVariant = ThemeVariant.Dark,
                AppBackground = Parse("#202020"),
                NavigationBackground = Parse("#191919"),
                NavigationForeground = Parse("#F4F4F4"),
                NavigationMuted = Parse("#B7B7B7"),
                NavigationSelection = Parse("#30473F"),
                LeftPaneGradientStart = Parse("#222725"),
                LeftPaneGradientMiddle = Parse("#1E2321"),
                LeftPaneGradientEnd = Parse("#1B1F1E"),
                MainPaneGradientStart = Parse("#232524"),
                MainPaneGradientMiddle = Parse("#202221"),
                MainPaneGradientEnd = Parse("#1D1F1E"),
                Surface = Parse("#2B2B2B"),
                SubtleSurface = Parse("#252525"),
                ElevatedSurface = Parse("#303030"),
                Border = Parse("#404040"),
                StrongBorder = Parse("#575757"),
                Text = Parse("#F5F5F5"),
                MutedText = Parse("#C2C2C2"),
                DisabledText = Parse("#8A8A8A"),
                Accent = Parse("#4AA38B"),
                AccentHover = Parse("#5CB49D"),
                AccentPressed = Parse("#3A826F"),
                AccentStrong = Parse("#79C7B2"),
                AccentForeground = Parse("#FFFFFF"),
                Success = Parse("#55B889"),
                Warning = Parse("#F2C661"),
                Error = Parse("#FF8A80"),
                ErrorHover = Parse("#50302D"),
                Selection = Parse("#344C45"),
                Focus = Parse("#76B9ED")
            },
            [ApplicationTheme.Windows] = new ThemePalette
            {
                ThemeVariant = ThemeVariant.Light,
                AppBackground = Parse("#F3F3F3"),
                NavigationBackground = Parse("#EFEFEF"),
                NavigationForeground = Parse("#1B1B1B"),
                NavigationMuted = Parse("#5C5C5C"),
                NavigationSelection = Parse("#DCEAF7"),
                LeftPaneGradientStart = Parse("#F3F6F9"),
                LeftPaneGradientMiddle = Parse("#EFF2F5"),
                LeftPaneGradientEnd = Parse("#EAEEF2"),
                MainPaneGradientStart = Parse("#F7F8FA"),
                MainPaneGradientMiddle = Parse("#F4F5F7"),
                MainPaneGradientEnd = Parse("#F1F3F5"),
                Surface = Parse("#FFFFFF"),
                SubtleSurface = Parse("#F7F7F7"),
                ElevatedSurface = Parse("#FFFFFF"),
                Border = Parse("#E1E1E1"),
                StrongBorder = Parse("#C5C5C5"),
                Text = Parse("#1B1B1B"),
                MutedText = Parse("#616161"),
                DisabledText = Parse("#929292"),
                Accent = Parse("#0067C0"),
                AccentHover = Parse("#005A9E"),
                AccentPressed = Parse("#004578"),
                AccentStrong = Parse("#005A9E"),
                AccentForeground = Parse("#FFFFFF"),
                Success = Parse("#107C10"),
                Warning = Parse("#8A5D00"),
                Error = Parse("#C42B1C"),
                ErrorHover = Parse("#FDE7E5"),
                Selection = Parse("#E1EFFA"),
                Focus = Parse("#005FB8")
            },
            [ApplicationTheme.Bootstrap] = new ThemePalette
            {
                ThemeVariant = ThemeVariant.Light,
                AppBackground = Parse("#F8F9FA"),
                NavigationBackground = Parse("#F1F3F5"),
                NavigationForeground = Parse("#212529"),
                NavigationMuted = Parse("#626B74"),
                NavigationSelection = Parse("#E2EAF5"),
                LeftPaneGradientStart = Parse("#F4F6F9"),
                LeftPaneGradientMiddle = Parse("#F0F3F6"),
                LeftPaneGradientEnd = Parse("#ECEFF3"),
                MainPaneGradientStart = Parse("#FAFAFB"),
                MainPaneGradientMiddle = Parse("#F7F8F9"),
                MainPaneGradientEnd = Parse("#F4F5F6"),
                Surface = Parse("#FFFFFF"),
                SubtleSurface = Parse("#F8F9FA"),
                ElevatedSurface = Parse("#FFFFFF"),
                Border = Parse("#DEE2E6"),
                StrongBorder = Parse("#ADB5BD"),
                Text = Parse("#212529"),
                MutedText = Parse("#626B74"),
                DisabledText = Parse("#9CA2A8"),
                Accent = Parse("#0D6EFD"),
                AccentHover = Parse("#0B5ED7"),
                AccentPressed = Parse("#0A58CA"),
                AccentStrong = Parse("#0A58CA"),
                AccentForeground = Parse("#FFFFFF"),
                Success = Parse("#198754"),
                Warning = Parse("#997404"),
                Error = Parse("#B02A37"),
                ErrorHover = Parse("#F8D7DA"),
                Selection = Parse("#E7F1FF"),
                Focus = Parse("#0D6EFD")
            },
            [ApplicationTheme.ScarletLinen] = CreateCollectionPalette(ApplicationTheme.ScarletLinen),
            [ApplicationTheme.JadeCircuit] = CreateCollectionPalette(ApplicationTheme.JadeCircuit),
            [ApplicationTheme.PorcelainSky] = CreateCollectionPalette(ApplicationTheme.PorcelainSky),
            [ApplicationTheme.OchreCarbon] = CreateCollectionPalette(ApplicationTheme.OchreCarbon),
            [ApplicationTheme.CrimsonOrbit] = CreateCollectionPalette(ApplicationTheme.CrimsonOrbit),
            [ApplicationTheme.IvorySignal] = CreateCollectionPalette(ApplicationTheme.IvorySignal),
            [ApplicationTheme.MidnightHarbor] = CreateCollectionPalette(ApplicationTheme.MidnightHarbor),
            [ApplicationTheme.CopperField] = CreateCollectionPalette(ApplicationTheme.CopperField),
            [ApplicationTheme.BootstrapDark] = new ThemePalette
            {
                ThemeVariant = AppThemeVariants.BootstrapDark,
                ApplySemanticBrushes = false
            }
        };

    private readonly DesktopSettingsStore _settings;

    public ApplicationThemeService(string? settingsPath = null) : this(new DesktopSettingsStore(settingsPath)) { }

    public ApplicationThemeService(DesktopSettingsStore settings)
    {
        _settings = settings;
        CurrentTheme = settings.ConfiguredTheme;
        _settings.Reloaded += (_, _) => ApplyThemeResources(_settings.ConfiguredTheme);
    }

    public IReadOnlyList<ApplicationThemeOption> AvailableThemes => ThemeOptions;

    public ApplicationTheme CurrentTheme { get; private set; }

    public void ApplyConfiguredTheme()
    {
        ApplyThemeResources(CurrentTheme);
    }

    public SettingsPersistenceResult ApplyTheme(ApplicationTheme theme)
    {
        ApplyThemeResources(theme);
        return _settings.SaveTheme(CurrentTheme);
    }

    private void ApplyThemeResources(ApplicationTheme theme)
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
            ThemeControlResources.Remove(application.Resources);
            RemoveBootstrapDarkOverrides(application.Resources);

            if (palette.ApplySemanticBrushes)
            {
                ApplyPalette(application.Resources, palette);
                if (palette.CoordinateFluentControls)
                {
                    ApplyCollectionSemantics(application.Resources, palette);
                    ThemeControlResources.Apply(application.Resources);
                }
            }
            else
            {
                ApplyBootstrapDarkOverrides(application.Resources);
            }

            application.RequestedThemeVariant = palette.ThemeVariant;
        }
    }

    private static void ApplyPalette(IResourceDictionary resources, ThemePalette palette)
    {
        SetBrush(resources, "AppBackgroundBrush", palette.AppBackground);
        SetBrush(resources, "NavigationBackgroundBrush", palette.NavigationBackground);
        SetBrush(resources, "NavigationForegroundBrush", palette.NavigationForeground);
        SetBrush(resources, "NavigationMutedBrush", palette.NavigationMuted);
        SetBrush(resources, "NavigationSelectionBrush", palette.NavigationSelection);
        SetColor(resources, "AppLeftPaneGradientStartColor", palette.LeftPaneGradientStart);
        SetColor(resources, "AppLeftPaneGradientMiddleColor", palette.LeftPaneGradientMiddle);
        SetColor(resources, "AppLeftPaneGradientEndColor", palette.LeftPaneGradientEnd);
        SetColor(resources, "AppMainPaneGradientStartColor", palette.MainPaneGradientStart);
        SetColor(resources, "AppMainPaneGradientMiddleColor", palette.MainPaneGradientMiddle);
        SetColor(resources, "AppMainPaneGradientEndColor", palette.MainPaneGradientEnd);
        SetBrush(resources, "SurfaceBrush", palette.Surface);
        SetBrush(resources, "SubtleSurfaceBrush", palette.SubtleSurface);
        SetBrush(resources, "TertiarySurfaceBrush", palette.SubtleSurface);
        SetBrush(resources, "ElevatedSurfaceBrush", palette.ElevatedSurface);
        SetBrush(resources, "InputBackgroundBrush", palette.Surface);
        SetBrush(resources, "DialogBackgroundBrush", palette.AppBackground);
        SetBrush(resources, "InlineCodeBackgroundBrush", WithAlpha(palette.MutedText, 0x1C));
        SetBrush(resources, "BorderBrush", palette.Border);
        SetBrush(resources, "TranslucentBorderBrush", WithAlpha(palette.StrongBorder, 0x66));
        SetBrush(resources, "StrongBorderBrush", palette.StrongBorder);
        SetBrush(resources, "AccentBrush", palette.Accent);
        SetBrush(resources, "AccentHoverBrush", palette.AccentHover);
        SetBrush(resources, "AccentPressedBrush", palette.AccentPressed);
        SetBrush(resources, "AccentStrongBrush", palette.AccentStrong);
        SetBrush(resources, "AccentForegroundBrush", palette.AccentForeground);
        SetBrush(resources, "TextBrush", palette.Text);
        SetBrush(resources, "MutedTextBrush", palette.MutedText);
        SetBrush(resources, "TertiaryTextBrush", WithAlpha(palette.MutedText, 0xBF));
        SetBrush(resources, "EmphasizedTextBrush", palette.Text);
        SetBrush(resources, "DisabledTextBrush", palette.DisabledText);
        SetBrush(resources, "LinkBrush", palette.AccentStrong);
        SetBrush(resources, "LinkHoverBrush", palette.AccentHover);
        SetBrush(resources, "SecondaryAccentBrush", palette.MutedText);
        SetBrush(resources, "SecondaryAccentHoverBrush", palette.StrongBorder);
        SetBrush(resources, "SecondaryAccentPressedBrush", palette.DisabledText);
        SetBrush(resources, "SecondaryEmphasisBrush", palette.MutedText);
        SetBrush(resources, "SuccessBrush", palette.Success);
        SetBrush(resources, "SuccessHoverBrush", palette.Success);
        SetBrush(resources, "SuccessPressedBrush", palette.Success);
        SetBrush(resources, "SuccessEmphasisBrush", palette.Success);
        SetBrush(resources, "InfoBrush", palette.Focus);
        SetBrush(resources, "InfoEmphasisBrush", palette.Focus);
        SetBrush(resources, "WarningBrush", palette.Warning);
        SetBrush(resources, "WarningEmphasisBrush", palette.Warning);
        SetBrush(resources, "WarningForegroundBrush", palette.Text);
        SetBrush(resources, "ErrorBrush", palette.Error);
        SetBrush(resources, "ErrorHoverBrush", palette.ErrorHover);
        SetBrush(resources, "ErrorPressedBrush", palette.Error);
        SetBrush(resources, "DangerEmphasisBrush", palette.Error);
        SetBrush(resources, "SelectionBrush", palette.Selection);
        SetBrush(resources, "SelectionBorderBrush", palette.Accent);
        SetBrush(resources, "SelectionTextBrush", palette.Text);
        SetBrush(resources, "FocusBrush", palette.Focus);
        SetBrush(resources, "FocusRingBrush", WithAlpha(palette.Focus, 0x40));
        SetBrush(resources, "ValidationSuccessBrush", palette.Success);
        SetBrush(resources, "ValidationErrorBrush", palette.Error);
        SetBrush(resources, "PrimarySubtleBrush", palette.Selection);
        SetBrush(resources, "PrimarySubtleBorderBrush", palette.Accent);
        SetBrush(resources, "SecondarySubtleBrush", WithAlpha(palette.MutedText, 0x20));
        SetBrush(resources, "SecondarySubtleBorderBrush", palette.MutedText);
        SetBrush(resources, "SuccessSubtleBrush", WithAlpha(palette.Success, 0x20));
        SetBrush(resources, "SuccessSubtleBorderBrush", palette.Success);
        SetBrush(resources, "InfoSubtleBrush", WithAlpha(palette.Focus, 0x20));
        SetBrush(resources, "InfoSubtleBorderBrush", palette.Focus);
        SetBrush(resources, "WarningSubtleBrush", WithAlpha(palette.Warning, 0x20));
        SetBrush(resources, "WarningSubtleBorderBrush", palette.Warning);
        SetBrush(resources, "DangerSubtleBrush", WithAlpha(palette.Error, 0x20));
        SetBrush(resources, "DangerSubtleBorderBrush", palette.Error);
    }

    private static void ApplyBootstrapDarkOverrides(IResourceDictionary resources)
    {
        if (!resources.ThemeDictionaries.TryGetValue(
                AppThemeVariants.BootstrapDark,
                out var bootstrapDarkResources))
        {
            throw new InvalidOperationException("The Bootstrap Dark theme resources are not loaded.");
        }

        foreach (var key in BootstrapDarkOverrideKeys)
        {
            if (!bootstrapDarkResources.TryGetResource(
                    key,
                    AppThemeVariants.BootstrapDark,
                    out var resource))
            {
                throw new InvalidOperationException(
                    $"The Bootstrap Dark theme resource '{key}' is missing.");
            }

            resources[key] = resource;
        }
    }

    private static void RemoveBootstrapDarkOverrides(IResourceDictionary resources)
    {
        foreach (var key in BootstrapDarkOverrideKeys)
        {
            resources.Remove(key);
        }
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

    private static void SetColor(IResourceDictionary resources, string key, Color color)
    {
        resources[key] = color;
    }

    private static Color Parse(string value)
    {
        return Color.Parse(value);
    }

    private static Color WithAlpha(Color color, byte alpha)
    {
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    private sealed class ThemePalette
    {
        public bool CoordinateFluentControls { get; init; }

        public Color SecondaryAccent { get; init; }

        public Color SecondaryHover { get; init; }

        public Color SecondaryPressed { get; init; }

        public bool ApplySemanticBrushes { get; init; } = true;

        public ThemeVariant ThemeVariant { get; init; } = ThemeVariant.Light;

        public Color AppBackground { get; init; }

        public Color NavigationBackground { get; init; }

        public Color NavigationForeground { get; init; }

        public Color NavigationMuted { get; init; }

        public Color NavigationSelection { get; init; }

        public Color LeftPaneGradientStart { get; init; }

        public Color LeftPaneGradientMiddle { get; init; }

        public Color LeftPaneGradientEnd { get; init; }

        public Color MainPaneGradientStart { get; init; }

        public Color MainPaneGradientMiddle { get; init; }

        public Color MainPaneGradientEnd { get; init; }

        public Color Surface { get; init; }

        public Color SubtleSurface { get; init; }

        public Color ElevatedSurface { get; init; }

        public Color Border { get; init; }

        public Color StrongBorder { get; init; }

        public Color Text { get; init; }

        public Color MutedText { get; init; }

        public Color DisabledText { get; init; }

        public Color Accent { get; init; }

        public Color AccentHover { get; init; }

        public Color AccentPressed { get; init; }

        public Color AccentStrong { get; init; }

        public Color AccentForeground { get; init; }

        public Color Success { get; init; }

        public Color Warning { get; init; }

        public Color Error { get; init; }

        public Color ErrorHover { get; init; }

        public Color Selection { get; init; }

        public Color Focus { get; init; }
    }
}
