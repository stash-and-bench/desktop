namespace ModelKitManager.Domain.Scales;

/// <summary>
/// Orders exactly defined model scales by ascending numeric denominator, then
/// orders malformed non-empty values alphabetically using the application's
/// case-insensitive lookup convention. Empty strings and null sort last, in
/// that order. Original values are never normalized or rewritten.
/// </summary>
public sealed class ModelScaleComparer : IComparer<string?>
{
    private ModelScaleComparer()
    {
    }

    public static ModelScaleComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        var xIsValid = ModelScaleParser.TryParseDenominator(x, out var xDenominator);
        var yIsValid = ModelScaleParser.TryParseDenominator(y, out var yDenominator);

        if (xIsValid != yIsValid)
        {
            return xIsValid ? -1 : 1;
        }

        if (xIsValid)
        {
            var denominatorComparison = xDenominator.CompareTo(yDenominator);
            if (denominatorComparison != 0)
            {
                return denominatorComparison;
            }

            return CompareText(x!, y!);
        }

        return CompareInvalidValues(x, y);
    }

    private static int CompareInvalidValues(string? x, string? y)
    {
        if (x is null)
        {
            return y is null ? 0 : 1;
        }

        if (y is null)
        {
            return -1;
        }

        if (x.Length == 0)
        {
            return y.Length == 0 ? 0 : 1;
        }

        if (y.Length == 0)
        {
            return -1;
        }

        return CompareText(x, y);
    }

    private static int CompareText(string x, string y)
    {
        var caseInsensitiveComparison = StringComparer.CurrentCultureIgnoreCase.Compare(x, y);
        return caseInsensitiveComparison != 0
            ? caseInsensitiveComparison
            : StringComparer.Ordinal.Compare(x, y);
    }
}
