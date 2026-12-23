using PublicApiConsole.Services;

namespace PublicApiConsole.Tests;

public class InputParserTests
{
    [Theory]
    [InlineData("50", 1, 100, 50)]
    [InlineData("1", 1, 100, 1)]       // lower bound is allowed
    [InlineData("100", 1, 100, 100)]   // upper bound is allowed
    [InlineData("5", 5, 5, 5)]         // range of a single value
    [InlineData(" 7 ", 1, 10, 7)]      // surrounding spaces are tolerated
    [InlineData("007", 1, 10, 7)]      // leading zeros are tolerated
    [InlineData("-3", -10, 10, -3)]    // negative ranges work
    public void TryParseInRange_NumberInsideRange_ReturnsTrueAndValue(string input, int min, int max, int expected)
    {
        bool ok = InputParser.TryParseInRange(input, min, max, out int value);

        Assert.True(ok);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("0", 1, 100)]
    [InlineData("101", 1, 100)]
    [InlineData("-1", 1, 100)]
    [InlineData("11", 1, 10)]
    public void TryParseInRange_NumberOutsideRange_ReturnsFalseAndZero(string input, int min, int max)
    {
        bool ok = InputParser.TryParseInRange(input, min, max, out int value);

        Assert.False(ok);
        Assert.Equal(0, value);   // the rejected number must not leak out
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("3.5")]
    [InlineData("1e2")]
    [InlineData("10 20")]
    [InlineData("99999999999")]   // too big for an int
    public void TryParseInRange_NotAWholeNumber_ReturnsFalse(string? input)
    {
        bool ok = InputParser.TryParseInRange(input, 1, 100, out int value);

        Assert.False(ok);
        Assert.Equal(0, value);
    }
}
