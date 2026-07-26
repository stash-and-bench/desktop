using ModelKitManager.Domain.Scales;

namespace ModelKitManager.Tests.Scales;

public sealed class ModelScaleComparerTests
{
    [Fact]
    public void Sort_OrdersValidScalesByNumericDenominator()
    {
        string?[] values = ["1/144", "1:24", "1/72", "1:100", "1/35", "1:12", "1/48"];

        Array.Sort(values, ModelScaleComparer.Instance);

        Assert.Equal(
            new string?[] { "1:12", "1:24", "1/35", "1/48", "1/72", "1:100", "1/144" },
            values.AsEnumerable());
    }

    [Fact]
    public void Sort_OrdersMixedSeparatorsByNumericDenominator()
    {
        string?[] values = ["1:144", "1/24", "1:72", "1/35"];

        Array.Sort(values, ModelScaleComparer.Instance);

        Assert.Equal(
            new string?[] { "1/24", "1/35", "1:72", "1:144" },
            values.AsEnumerable());
    }

    [Fact]
    public void Compare_UsesDeterministicTextTieBreakForEqualDenominators()
    {
        var forward = ModelScaleComparer.Instance.Compare("1/72", "1:72");
        var reverse = ModelScaleComparer.Instance.Compare("1:72", "1/72");

        Assert.NotEqual(0, forward);
        Assert.Equal(-Math.Sign(forward), Math.Sign(reverse));
        Assert.True(ModelScaleParser.TryParseDenominator("1/72", out var slashDenominator));
        Assert.True(ModelScaleParser.TryParseDenominator("1:72", out var colonDenominator));
        Assert.Equal(slashDenominator, colonDenominator);
    }

    [Fact]
    public void Sort_PutsValidValuesBeforeAlphabetizedInvalidValues()
    {
        string?[] values =
        [
            "Unknown",
            "1/144",
            "1:/35",
            "1:24",
            "Custom",
            "1/72",
            "1 /48",
            "1:100",
            "1/35"
        ];

        Array.Sort(values, ModelScaleComparer.Instance);

        Assert.Equal(
            new string?[] { "1:24", "1/35", "1/72", "1:100", "1/144" },
            values[..5].AsEnumerable());

        var expectedInvalidValues = new[] { "Unknown", "1:/35", "Custom", "1 /48" }
            .OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(value => value, StringComparer.Ordinal);
        Assert.Equal(expectedInvalidValues, values[5..].Cast<string>());
    }

    [Fact]
    public void Sort_HandlesDuplicatesCaseDifferencesEmptyAndNullDeterministically()
    {
        string?[] values = [null, "", "custom", "Custom", "1/072", "1/72", "1/72", null, ""];

        Array.Sort(values, ModelScaleComparer.Instance);

        Assert.Equal(new string?[] { "1/72", "1/72" }, values[..2].AsEnumerable());
        Assert.Equal(new string?[] { "", "", null, null }, values[^4..].AsEnumerable());
        Assert.True(Array.IndexOf(values, "Custom") < Array.IndexOf(values, "custom"));
        Assert.True(Array.IndexOf(values, "1/072") is >= 2 and < 5);
    }

    [Fact]
    public void Sort_HandlesEmptyAndSingleItemCollections()
    {
        string?[] empty = [];
        string?[] single = ["1/72"];

        Array.Sort(empty, ModelScaleComparer.Instance);
        Array.Sort(single, ModelScaleComparer.Instance);

        Assert.Empty(empty);
        Assert.Equal("1/72", Assert.Single(single));
    }
}
