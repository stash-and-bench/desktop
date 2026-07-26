using ModelKitManager.Domain.Scales;

namespace ModelKitManager.Tests.Scales;

public sealed class ModelScaleParserTests
{
    public static TheoryData<string, int> ValidScales =>
        new()
        {
            { "1/1", 1 },
            { "1:6", 6 },
            { "1/24", 24 },
            { "1:35", 35 },
            { "1/72", 72 },
            { "1:100", 100 },
            { "1/144", 144 },
            { "1:1200", 1200 }
        };

    public static TheoryData<string?> InvalidScales =>
        new()
        {
            null,
            string.Empty,
            " ",
            "72",
            "1",
            "1/",
            "1:",
            "1:/72",
            "1 /72",
            "1/ 72",
            "1 / 72",
            "1 : 72",
            " 1/72",
            "1/72 ",
            "1\t/72",
            "1/\t72",
            "1/72\t",
            "1\r/72",
            "1/\n72",
            "2/72",
            "1/0",
            "1/-72",
            "1/+72",
            "1/072",
            "1:035",
            "1/001",
            "1/abc",
            "1/72.5",
            "1/72 extra",
            "scale 1/72",
            "1/72/144",
            "1::72",
            "1//72",
            $"1/{(long)int.MaxValue + 1}"
        };

    [Theory]
    [MemberData(nameof(ValidScales))]
    public void TryParseDenominator_AcceptsExactGrammar(string value, int expectedDenominator)
    {
        var parsed = ModelScaleParser.TryParseDenominator(value, out var denominator);

        Assert.True(parsed);
        Assert.Equal(expectedDenominator, denominator);
    }

    [Theory]
    [MemberData(nameof(InvalidScales))]
    public void TryParseDenominator_RejectsMalformedOrOutOfRangeValues(string? value)
    {
        var exception = Record.Exception(
            () => Assert.False(ModelScaleParser.TryParseDenominator(value, out _)));

        Assert.Null(exception);
    }
}
