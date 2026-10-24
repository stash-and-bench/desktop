namespace StashAndBench.Desktop.Configuration;

public static class KitListLayout
{
    public const double DefaultNameColumnWidth = 220;
    public const double MinimumNameColumnWidth = 100;
    public const double MaximumNameColumnWidth = 600;

    internal static double NormalizeNameColumnWidth(double width) => double.IsFinite(width)
        ? Math.Clamp(width, MinimumNameColumnWidth, MaximumNameColumnWidth)
        : DefaultNameColumnWidth;
}
