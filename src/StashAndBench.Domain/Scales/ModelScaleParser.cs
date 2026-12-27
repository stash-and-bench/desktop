using System.Globalization;

namespace StashAndBench.Domain.Scales;

/// <summary>
/// Parses only canonical model scales in the form <c>1/{positive integer}</c> or
/// <c>1:{positive integer}</c>. Whitespace, leading zeroes, signs, other
/// separators, and denominators outside the <see cref="int"/> range are invalid.
/// </summary>
public static class ModelScaleParser
{
    /// <summary>Returns the only other valid spelling, without changing the stored name.</summary>
    public static string? AlternateName(string value) =>
        TryParseDenominator(value, out _) ? (value[1] == '/' ? "1:" : "1/") + value[2..] : null;

    public static bool TryParseDenominator(string? value, out int denominator)
    {
        denominator = default;

        if (string.IsNullOrEmpty(value) || value.Length < 3)
        {
            return false;
        }

        if (value[0] != '1' || value[1] is not '/' and not ':')
        {
            return false;
        }

        ReadOnlySpan<char> denominatorSpan = value.AsSpan(2);
        if (denominatorSpan[0] is < '1' or > '9')
        {
            return false;
        }

        foreach (var character in denominatorSpan)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(
            denominatorSpan,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out denominator);
    }
}
