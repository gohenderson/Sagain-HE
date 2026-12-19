// New in the port: tests of format-integer() for the Java bugs the port doesn't keep
// (SAXON-BUGS.md 48 to 50), which the reference answers (XPathReferenceTests) can't hold
// because the Java gets them wrong. The Java's answers are noted with each test.

using Sagain.Sxpath;

namespace Sagain.Tests.Functions;

public class FormatIntegerTests
{
    private readonly Configuration _config = new();

    private string Run(string xpath)
    {
        var evaluator = new XPathEvaluator(_config);
        var xpe = evaluator.CreateExpression(xpath);
        return string.Join(" ", xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue));
    }

    [Fact]
    public void MathematicalDigitsAreADigitFamily()
    {
        // SAXON-BUGS.md 48. The Java gives "25 025": its table has the wrong zero digits for
        // the mathematical digit families, so it formats in ASCII digits.
        Assert.Equal("\U0001D7D0\U0001D7D3 \U0001D7CE\U0001D7D0\U0001D7D3",
            Run("format-integer(25, '\U0001D7CE'), format-integer(25, '\U0001D7CE\U0001D7CE\U0001D7CE')"));
        Assert.Equal("\U0001D7F7\U0001D7F8", Run("format-integer(12, '\U0001D7F6')"));
    }

    [Fact]
    public void IntegersBeyondALongKeepTheirDigits()
    {
        // SAXON-BUGS.md 49. The Java gives "7766279631452241919" and "7,766,279,631,452,241,919":
        // it formats the low 64 bits.
        Assert.Equal("99999999999999999999", Run("format-integer(99999999999999999999, '1')"));
        Assert.Equal("-99,999,999,999,999,999,999", Run("format-integer(-99999999999999999999, '#,##0')"));
        Assert.Equal("99999999999999999999th", Run("format-integer(99999999999999999999, '1;o')"));
        Assert.Equal("100000000000000000001st", Run("format-integer(100000000000000000001, '1;o')"));
        Assert.Equal("100000000000000000011th", Run("format-integer(100000000000000000011, '1;o')"));
        Assert.Equal("99999999999999999999", Run("format-integer(99999999999999999999, 'w')"));
    }

    [Fact]
    public void AnEmptyLanguageLiteralMeansTheDefaultLanguage()
    {
        // SAXON-BUGS.md 50. The Java fails with ClassCastException while compiling.
        Assert.Equal("twelve", Run("format-integer(12, 'w', ())"));
        Assert.Equal("twelve", Run("format-integer(12, 'w', ()[current-date() lt xs:date('1900-01-01')])"));
    }
}
