using Avalonia.Controls;
using Avalonia.Media;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifyCollectionContrast(ApplicationTheme theme)
    {
        var app = Avalonia.Application.Current!;
        var observations = new List<string> { "Role\tMinimum contrast\tBackground" };
        var surfaces = new[] { "AppBackgroundBrush", "SurfaceBrush", "SubtleSurfaceBrush", "ElevatedSurfaceBrush", "SelectionBrush" }
            .Select(key => (key, Read(key))).ToList();
        foreach (var pane in new[] { "Left", "Main" })
        {
            var colors = new[] { "Start", "Middle", "End" }.Select(stop => Read($"App{pane}PaneGradient{stop}Color")).ToArray();
            // Sample both segments, including intermediate colors and the exact
            // middle stop. This also catches non-monotonic channel interpolation.
            for (var segment = 0; segment < 2; segment++)
            for (var step = 0; step <= 50; step++)
                surfaces.Add(($"{pane} gradient {segment}:{step}", Blend(colors[segment + 1], colors[segment], step / 50d)));
        }

        foreach (var role in new[] { "TextBrush", "MutedTextBrush", "TertiaryTextBrush", "LinkBrush", "LinkHoverBrush" })
            Check(role, surfaces, 4.5);
        Check("NavigationForegroundBrush", surfaces.Where(pair => pair.key.StartsWith("Left", StringComparison.Ordinal)), 4.5);
        Check("NavigationMutedBrush", surfaces.Where(pair => pair.key.StartsWith("Left", StringComparison.Ordinal)), 4.5);
        Check("TextBrush", new[] { ("Navigation selection", Read("NavigationSelectionBrush")) }, 4.5);
        foreach (var role in new[] { "AccentBrush", "AccentHoverBrush", "AccentPressedBrush", "SecondaryAccentBrush", "SecondaryAccentHoverBrush", "SecondaryAccentPressedBrush", "SuccessBrush", "SuccessHoverBrush", "SuccessPressedBrush", "ErrorBrush" })
            Check("AccentForegroundBrush", new[] { (role, Read(role)) }, 4.5);
        foreach (var role in new[] { "FocusBrush", "StrongBorderBrush", "SelectionBorderBrush" })
            Check(role, surfaces, 3);
        foreach (var (foreground, background) in new[]
        {
            ("AccentStrongBrush", "PrimarySubtleBrush"), ("SecondaryEmphasisBrush", "SecondarySubtleBrush"),
            ("SuccessEmphasisBrush", "SuccessSubtleBrush"), ("InfoEmphasisBrush", "InfoSubtleBrush"),
            ("WarningEmphasisBrush", "WarningSubtleBrush"), ("DangerEmphasisBrush", "DangerSubtleBrush"),
            ("DangerEmphasisBrush", "ErrorHoverBrush"), ("TextBrush", "InlineCodeBackgroundBrush")
        })
            Check(foreground, surfaces.Where(pair => pair.key is "SurfaceBrush" or "SubtleSurfaceBrush" or "AppBackgroundBrush")
                .Select(pair => ($"{background} over {pair.key}", Composite(Read(background), pair.Item2))), 4.5);
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, $"contrast-{theme}.tsv"), observations);

        Color Read(string key)
        {
            Assert.True(app.TryFindResource(key, app.ActualThemeVariant, out var resource), key);
            return resource is Color color ? color : Assert.IsType<SolidColorBrush>(resource).Color;
        }

        void Check(string role, IEnumerable<(string key, Color color)> backgrounds, double target)
        {
            var minimum = backgrounds.Select(pair => (pair.key, Ratio(Composite(Read(role), pair.color), pair.color)))
                .MinBy(pair => pair.Item2);
            observations.Add($"{role}\t{minimum.Item2:F2}\t{minimum.key}");
            Assert.True(minimum.Item2 >= target, $"{theme}: {role} on {minimum.key} is {minimum.Item2:F2}:1; needs {target}:1.");
        }
    }

    private static Color Composite(Color foreground, Color background) => Blend(foreground, background, foreground.A / 255d);

    private static Color Blend(Color foreground, Color background, double fraction) => Color.FromRgb(
        (byte)Math.Round(background.R + (foreground.R - background.R) * fraction),
        (byte)Math.Round(background.G + (foreground.G - background.G) * fraction),
        (byte)Math.Round(background.B + (foreground.B - background.B) * fraction));

    private static double Ratio(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);

        static double Luminance(Color color) => .2126 * Channel(color.R) + .7152 * Channel(color.G) + .0722 * Channel(color.B);
        static double Channel(byte value) => value / 255d <= .04045 ? value / 255d / 12.92 : Math.Pow((value / 255d + .055) / 1.055, 2.4);
    }
}
