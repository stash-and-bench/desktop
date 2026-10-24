using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace ModelKitManager.Desktop.Services;

public sealed partial class ApplicationThemeService
{
    // These palettes share Fluent's supported Light/Dark geometry and behavior.
    // Every input is explicit; none depends on the previously applied palette.
    private static ThemePalette CreateCollectionPalette(ApplicationTheme theme) => theme switch
    {
        ApplicationTheme.ScarletLinen => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Light,
            AppBackground = Parse("#F5F0EB"), NavigationBackground = Parse("#EFE5DC"),
            NavigationForeground = Parse("#302A29"), NavigationMuted = Parse("#635651"), NavigationSelection = Parse("#E8D4CE"),
            LeftPaneGradientStart = Parse("#F2E9DF"), LeftPaneGradientMiddle = Parse("#EDE1D8"), LeftPaneGradientEnd = Parse("#E6DCD5"),
            MainPaneGradientStart = Parse("#FAF6F0"), MainPaneGradientMiddle = Parse("#F5F0EB"), MainPaneGradientEnd = Parse("#F0EBE7"),
            Surface = Parse("#FFFCF8"), SubtleSurface = Parse("#F3EDE6"), ElevatedSurface = Parse("#FFFEFC"),
            Border = Parse("#D8C8BE"), StrongBorder = Parse("#88766D"),
            Text = Parse("#302A29"), MutedText = Parse("#635651"), DisabledText = Parse("#887A72"),
            Accent = Parse("#A72F3C"), AccentHover = Parse("#922535"), AccentPressed = Parse("#7D1F2E"), AccentStrong = Parse("#922535"),
            AccentForeground = Parse("#FFFFFF"), Selection = Parse("#ECDAD5"), Focus = Parse("#285E83"),
            SecondaryAccent = Parse("#315E79"), SecondaryHover = Parse("#284F68"), SecondaryPressed = Parse("#204256"),
            Success = Parse("#216343"), Warning = Parse("#785100"), Error = Parse("#A1221C"), ErrorHover = Parse("#F3D9D2")
        },
        ApplicationTheme.JadeCircuit => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Dark,
            AppBackground = Parse("#15201F"), NavigationBackground = Parse("#111C1A"),
            NavigationForeground = Parse("#E2EEE7"), NavigationMuted = Parse("#B3C6BD"), NavigationSelection = Parse("#29433B"),
            LeftPaneGradientStart = Parse("#192D26"), LeftPaneGradientMiddle = Parse("#15241F"), LeftPaneGradientEnd = Parse("#111C1C"),
            MainPaneGradientStart = Parse("#1B2826"), MainPaneGradientMiddle = Parse("#172321"), MainPaneGradientEnd = Parse("#14201F"),
            Surface = Parse("#202E2A"), SubtleSurface = Parse("#192622"), ElevatedSurface = Parse("#2A3933"),
            Border = Parse("#3E554A"), StrongBorder = Parse("#819E8C"),
            Text = Parse("#E2EEE7"), MutedText = Parse("#B3C6BD"), DisabledText = Parse("#84998E"),
            Accent = Parse("#82D3A5"), AccentHover = Parse("#9DE2BB"), AccentPressed = Parse("#6ABC90"), AccentStrong = Parse("#9DE2BB"),
            AccentForeground = Parse("#14221C"), Selection = Parse("#304B3E"), Focus = Parse("#B7B4ED"),
            SecondaryAccent = Parse("#C3B6E6"), SecondaryHover = Parse("#D5CAF1"), SecondaryPressed = Parse("#AC9FD0"),
            Success = Parse("#89D4B0"), Warning = Parse("#F0CE7C"), Error = Parse("#FFAAA7"), ErrorHover = Parse("#4B3031")
        },
        ApplicationTheme.PorcelainSky => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Light,
            AppBackground = Parse("#EFF4F7"), NavigationBackground = Parse("#E1EAF2"),
            NavigationForeground = Parse("#23354A"), NavigationMuted = Parse("#4C6073"), NavigationSelection = Parse("#CADDEA"),
            LeftPaneGradientStart = Parse("#E7EFF6"), LeftPaneGradientMiddle = Parse("#DFE9F1"), LeftPaneGradientEnd = Parse("#D7E3EE"),
            MainPaneGradientStart = Parse("#F8FBFD"), MainPaneGradientMiddle = Parse("#F1F6FA"), MainPaneGradientEnd = Parse("#EBF1F6"),
            Surface = Parse("#FCFEFF"), SubtleSurface = Parse("#EDF3F8"), ElevatedSurface = Parse("#FFFFFF"),
            Border = Parse("#C7D5E1"), StrongBorder = Parse("#657C90"),
            Text = Parse("#23354A"), MutedText = Parse("#4C6073"), DisabledText = Parse("#7D8D9C"),
            Accent = Parse("#275E8C"), AccentHover = Parse("#204F78"), AccentPressed = Parse("#1B4264"), AccentStrong = Parse("#204F78"),
            AccentForeground = Parse("#FFFFFF"), Selection = Parse("#D5E5F1"), Focus = Parse("#944351"),
            SecondaryAccent = Parse("#994555"), SecondaryHover = Parse("#873948"), SecondaryPressed = Parse("#73303D"),
            Success = Parse("#216343"), Warning = Parse("#785100"), Error = Parse("#A1221C"), ErrorHover = Parse("#F3DDE0")
        },
        ApplicationTheme.OchreCarbon => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Dark,
            AppBackground = Parse("#22211C"), NavigationBackground = Parse("#1C1C17"),
            NavigationForeground = Parse("#F0EBDD"), NavigationMuted = Parse("#C8C1AF"), NavigationSelection = Parse("#49402A"),
            LeftPaneGradientStart = Parse("#302C20"), LeftPaneGradientMiddle = Parse("#27251C"), LeftPaneGradientEnd = Parse("#1E201B"),
            MainPaneGradientStart = Parse("#2A2922"), MainPaneGradientMiddle = Parse("#24231E"), MainPaneGradientEnd = Parse("#20211C"),
            Surface = Parse("#2E2D25"), SubtleSurface = Parse("#26251F"), ElevatedSurface = Parse("#39372D"),
            Border = Parse("#55513F"), StrongBorder = Parse("#A29778"),
            Text = Parse("#F0EBDD"), MutedText = Parse("#C8C1AF"), DisabledText = Parse("#A19781"),
            Accent = Parse("#E4C26B"), AccentHover = Parse("#F2D58E"), AccentPressed = Parse("#CEAB54"), AccentStrong = Parse("#F2D58E"),
            AccentForeground = Parse("#252115"), Selection = Parse("#4C422B"), Focus = Parse("#8CD3E5"),
            SecondaryAccent = Parse("#B2C6A4"), SecondaryHover = Parse("#C8D8BD"), SecondaryPressed = Parse("#9DB58C"),
            Success = Parse("#8FD7AE"), Warning = Parse("#FFD19A"), Error = Parse("#FFAAA7"), ErrorHover = Parse("#503331")
        },
        ApplicationTheme.CrimsonOrbit => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Dark,
            AppBackground = Parse("#181C29"), NavigationBackground = Parse("#141725"),
            NavigationForeground = Parse("#ECECF5"), NavigationMuted = Parse("#BFC1D3"), NavigationSelection = Parse("#3E3044"),
            LeftPaneGradientStart = Parse("#292234"), LeftPaneGradientMiddle = Parse("#1E2030"), LeftPaneGradientEnd = Parse("#171D2C"),
            MainPaneGradientStart = Parse("#222638"), MainPaneGradientMiddle = Parse("#1C2130"), MainPaneGradientEnd = Parse("#191E2B"),
            Surface = Parse("#262B3D"), SubtleSurface = Parse("#202435"), ElevatedSurface = Parse("#30364B"),
            Border = Parse("#484D66"), StrongBorder = Parse("#939BB8"),
            Text = Parse("#ECECF5"), MutedText = Parse("#BFC1D3"), DisabledText = Parse("#9298AF"),
            Accent = Parse("#F2989F"), AccentHover = Parse("#FFB2B7"), AccentPressed = Parse("#DB828D"), AccentStrong = Parse("#FFB2B7"),
            AccentForeground = Parse("#271C2A"), Selection = Parse("#4A3449"), Focus = Parse("#8AD9ED"),
            SecondaryAccent = Parse("#8AD9ED"), SecondaryHover = Parse("#ACE7F5"), SecondaryPressed = Parse("#73C2D7"),
            Success = Parse("#93DEBB"), Warning = Parse("#F1D28A"), Error = Parse("#FFB09A"), ErrorHover = Parse("#53373C")
        },
        ApplicationTheme.IvorySignal => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Light,
            AppBackground = Parse("#F5F4EE"), NavigationBackground = Parse("#E9E9E5"),
            NavigationForeground = Parse("#283046"), NavigationMuted = Parse("#525C72"), NavigationSelection = Parse("#D7DEEE"),
            LeftPaneGradientStart = Parse("#F0EEE4"), LeftPaneGradientMiddle = Parse("#E8E9E4"), LeftPaneGradientEnd = Parse("#E0E5E8"),
            MainPaneGradientStart = Parse("#FCFAF2"), MainPaneGradientMiddle = Parse("#F7F6EF"), MainPaneGradientEnd = Parse("#F0F2EF"),
            Surface = Parse("#FFFDF6"), SubtleSurface = Parse("#F0F0E8"), ElevatedSurface = Parse("#FFFFFC"),
            Border = Parse("#D1D2CA"), StrongBorder = Parse("#747976"),
            Text = Parse("#283046"), MutedText = Parse("#525C72"), DisabledText = Parse("#81889B"),
            Accent = Parse("#304EA2"), AccentHover = Parse("#263F8A"), AccentPressed = Parse("#203576"), AccentStrong = Parse("#263F8A"),
            AccentForeground = Parse("#FFFFFF"), Selection = Parse("#DEE4F3"), Focus = Parse("#A53936"),
            SecondaryAccent = Parse("#A53936"), SecondaryHover = Parse("#912E2D"), SecondaryPressed = Parse("#7D2526"),
            Success = Parse("#216343"), Warning = Parse("#785100"), Error = Parse("#A1221C"), ErrorHover = Parse("#F4DDD3")
        },
        ApplicationTheme.MidnightHarbor => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Dark,
            AppBackground = Parse("#142235"), NavigationBackground = Parse("#101D30"),
            NavigationForeground = Parse("#E7EEF6"), NavigationMuted = Parse("#B6C8DB"), NavigationSelection = Parse("#254365"),
            LeftPaneGradientStart = Parse("#182F4C"), LeftPaneGradientMiddle = Parse("#14283F"), LeftPaneGradientEnd = Parse("#112235"),
            MainPaneGradientStart = Parse("#1B3047"), MainPaneGradientMiddle = Parse("#17283D"), MainPaneGradientEnd = Parse("#142337"),
            Surface = Parse("#20334B"), SubtleSurface = Parse("#192C41"), ElevatedSurface = Parse("#2A405A"),
            Border = Parse("#405B78"), StrongBorder = Parse("#8CA5C0"),
            Text = Parse("#E7EEF6"), MutedText = Parse("#B6C8DB"), DisabledText = Parse("#8A9EB5"),
            Accent = Parse("#8FC6F4"), AccentHover = Parse("#B0DBFC"), AccentPressed = Parse("#77B1E0"), AccentStrong = Parse("#B0DBFC"),
            AccentForeground = Parse("#142337"), Selection = Parse("#294C6E"), Focus = Parse("#F0CD79"),
            SecondaryAccent = Parse("#F0CD79"), SecondaryHover = Parse("#FAE0A0"), SecondaryPressed = Parse("#D8B65E"),
            Success = Parse("#92DFBD"), Warning = Parse("#FFD19A"), Error = Parse("#FFB3B3"), ErrorHover = Parse("#503A49")
        },
        ApplicationTheme.CopperField => new ThemePalette
        {
            CoordinateFluentControls = true, ThemeVariant = ThemeVariant.Light,
            AppBackground = Parse("#F2EFE4"), NavigationBackground = Parse("#E7E3D1"),
            NavigationForeground = Parse("#38382A"), NavigationMuted = Parse("#5F604D"), NavigationSelection = Parse("#DED8BA"),
            LeftPaneGradientStart = Parse("#ECE8D3"), LeftPaneGradientMiddle = Parse("#E6E2CE"), LeftPaneGradientEnd = Parse("#DDDCCB"),
            MainPaneGradientStart = Parse("#F9F6E9"), MainPaneGradientMiddle = Parse("#F3F0E4"), MainPaneGradientEnd = Parse("#EDEDE2"),
            Surface = Parse("#FDFBF1"), SubtleSurface = Parse("#EEEBDD"), ElevatedSurface = Parse("#FFFEF8"),
            Border = Parse("#CCC8B3"), StrongBorder = Parse("#77765F"),
            Text = Parse("#38382A"), MutedText = Parse("#5F604D"), DisabledText = Parse("#868673"),
            Accent = Parse("#985020"), AccentHover = Parse("#834318"), AccentPressed = Parse("#703811"), AccentStrong = Parse("#834318"),
            AccentForeground = Parse("#FFFFFF"), Selection = Parse("#E7DCC3"), Focus = Parse("#465E35"),
            SecondaryAccent = Parse("#4C603B"), SecondaryHover = Parse("#40532F"), SecondaryPressed = Parse("#354627"),
            Success = Parse("#216343"), Warning = Parse("#785100"), Error = Parse("#A1221C"), ErrorHover = Parse("#F1D9CD")
        },
        _ => throw new ArgumentOutOfRangeException(nameof(theme))
    };

    private static void ApplyCollectionSemantics(IResourceDictionary resources, ThemePalette palette)
    {
        // Information stays blue even when the keyboard-focus accent is red,
        // olive, or lilac. Focus and operation status convey different meanings.
        var info = palette.ThemeVariant == ThemeVariant.Dark ? Parse("#96CDEB") : Parse("#245E91");
        SetBrush(resources, "InfoBrush", info);
        SetBrush(resources, "InfoEmphasisBrush", info);
        SetBrush(resources, "InfoSubtleBorderBrush", info);
        SetBrush(resources, "SuccessHoverBrush", Shift(palette.Success, palette.ThemeVariant == ThemeVariant.Dark ? 0.10 : -0.12));
        SetBrush(resources, "SuccessPressedBrush", Shift(palette.Success, -0.22));
        SetBrush(resources, "SecondaryAccentBrush", palette.SecondaryAccent);
        SetBrush(resources, "SecondaryAccentHoverBrush", palette.SecondaryHover);
        SetBrush(resources, "SecondaryAccentPressedBrush", palette.SecondaryPressed);
        SetBrush(resources, "SecondaryEmphasisBrush", palette.SecondaryAccent);
        SetBrush(resources, "SecondarySubtleBrush", WithAlpha(palette.SecondaryAccent, 0x14));
        SetBrush(resources, "SecondarySubtleBorderBrush", palette.SecondaryAccent);
        // Small captions are reading text, so keep them opaque. Status tints are
        // deliberately lighter than the legacy palettes to protect text contrast.
        SetBrush(resources, "TertiaryTextBrush", palette.MutedText);
        foreach (var (role, color) in new[]
        {
            ("Success", palette.Success), ("Info", info),
            ("Warning", palette.Warning), ("Danger", palette.Error)
        }) SetBrush(resources, role + "SubtleBrush", WithAlpha(color, 0x14));
    }

    private static Color Shift(Color color, double amount)
    {
        var target = amount > 0 ? 255 : 0;
        var fraction = Math.Abs(amount);
        return Color.FromRgb((byte)Math.Round(color.R + (target - color.R) * fraction),
            (byte)Math.Round(color.G + (target - color.G) * fraction),
            (byte)Math.Round(color.B + (target - color.B) * fraction));
    }
}
