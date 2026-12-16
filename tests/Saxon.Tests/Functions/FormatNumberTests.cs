// New in the port: tests of format-number() with decimal formats, which the reference answers
// (XPathReferenceTests) can't declare, and the Java bug the port doesn't keep. The expected
// answers were checked against the Java with XQuery's "declare decimal-format".

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Tests.Functions;

public class FormatNumberTests
{
    private readonly Configuration _config = new();

    private string Run(string xpath, Action<DecimalFormatManager> declare)
    {
        var evaluator = new XPathEvaluator(_config);
        var dfm = new DecimalFormatManager(HostLanguage.XPATH, 31);
        declare(dfm);
        dfm.CheckConsistency();
        evaluator.StaticContext.DecimalFormatManager = dfm;
        evaluator.StaticContext.DeclareNamespace("f", NamespaceUri.Of("http://example.com/f"));
        var xpe = evaluator.CreateExpression(xpath);
        return string.Join(" ", xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue));
    }

    private static StructuredQName Name(string local) => new("f", NamespaceUri.Of("http://example.com/f"), local);

    private static void Set(DecimalSymbols symbols, string property, string value) =>
        symbols.SetProperty(property, StringView.Of(value), 0);

    [Fact]
    public void ANamedDecimalFormatChangesTheSymbols()
    {
        var result = Run("format-number(-1234567.891, '#.##0,00', 'f:de'), format-number(1234.5, '#,##0.00')", dfm =>
        {
            var de = dfm.ObtainNamedDecimalFormat(Name("de"));
            Set(de, "decimal-separator", ",");
            Set(de, "grouping-separator", ".");
            Set(de, "minus-sign", "~");
        });
        Assert.Equal("~1.234.567,89 1,234.50", result);
    }

    [Fact]
    public void TheDefaultDecimalFormatCanBeChanged()
    {
        var result = Run("format-number(xs:double('NaN'), '0'), format-number(-xs:double('INF'), '0'), format-number(1.5, '!!0|0')", dfm =>
        {
            Set(dfm.DefaultDecimalFormat, "NaN", "not a number");
            Set(dfm.DefaultDecimalFormat, "infinity", "∞");
            Set(dfm.DefaultDecimalFormat, "digit", "!");
            Set(dfm.DefaultDecimalFormat, "decimal-separator", "|");
        });
        Assert.Equal("not a number -∞ 1|5", result);
    }

    [Fact]
    public void AZeroDigitChoosesTheDigitFamily()
    {
        var result = Run("format-number(1234.5, '٠٬٠٠٠٫٠٠', 'f:ar')", dfm =>
        {
            var ar = dfm.ObtainNamedDecimalFormat(Name("ar"));
            Set(ar, "zero-digit", "٠");
            Set(ar, "decimal-separator", "٫");
            Set(ar, "grouping-separator", "٬");
        });
        Assert.Equal("١٬٢٣٤٫٥٠", result);
    }

    [Fact]
    public void ADecimalFormatNamedAtRunTimeIsFound()
    {
        var result = Run("format-number(1.5, '0x0', if (current-date() gt xs:date('1900-01-01')) then 'f:x' else 'f:y')", dfm =>
            Set(dfm.ObtainNamedDecimalFormat(Name("x")), "decimal-separator", "x"));
        Assert.Equal("1x5", result);
    }

    [Theory]
    [InlineData("zero-digit", "1", "XTSE1295")]
    [InlineData("digit", "##", "XTSE0020")]
    [InlineData("pattern-separator", "", "XTSE0020")]
    public void AWrongPropertyValueIsAnError(string property, string value, string code)
    {
        var symbols = new DecimalSymbols(HostLanguage.XPATH, 31);
        var e = Assert.Throws<XPathException>(() => symbols.SetProperty(property, StringView.Of(value)));
        Assert.Equal(code, e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void TheSameCharacterInTwoRolesIsAnError()
    {
        var symbols = new DecimalSymbols(HostLanguage.XQUERY, 31);
        symbols.SetProperty("grouping-separator", StringView.Of("."));
        var e = Assert.Throws<XPathException>(() => symbols.CheckConsistency(null));
        Assert.Equal("XQST0098", e.ErrorCodeQName?.LocalPart);
        Assert.Equal("Inconsistent properties in unnamed decimal format. The same character is used as the grouping-separator and as the decimal-separator", e.Message);
    }

    [Fact]
    public void TwoValuesAtTheSamePrecedenceAreAnError()
    {
        var symbols = new DecimalSymbols(HostLanguage.XSLT, 30);
        symbols.SetProperty("minus-sign", StringView.Of("~"), 1);
        symbols.SetProperty("minus-sign", StringView.Of("_"), 1);
        symbols.SetProperty("percent", StringView.Of("p"), 1);
        symbols.SetProperty("percent", StringView.Of("q"), 2);
        var e = Assert.Throws<XPathException>(() => symbols.CheckConsistency(null));
        Assert.Equal("XTSE1290", e.ErrorCodeQName?.LocalPart);
        Assert.Equal("q", symbols.GetProperty(DecimalProperty.PercentRendition).ToString());
    }

    [Fact]
    public void AMarkerAndRenditionNeedXPath40()
    {
        // SAXON-BUGS.md 47: the Java checks the level against 4 rather than 40, so XQuery 3.1's
        // "declare decimal-format local:f decimal-separator='_:x'" is accepted there, and
        // format-number(1.5, '0_0', 'local:f') gives "1x5".
        var v31 = new DecimalSymbols(HostLanguage.XQUERY, 31);
        var e = Assert.Throws<XPathException>(() => v31.SetProperty("decimal-separator", StringView.Of("_:x")));
        Assert.Equal("XQST0097", e.ErrorCodeQName?.LocalPart);

        var v40 = new DecimalSymbols(HostLanguage.XQUERY, 40);
        v40.SetProperty("decimal-separator", StringView.Of("_:x"));
        Assert.Equal('_', v40.GetMarker(DecimalProperty.DecimalSeparatorMarker));
        Assert.Equal("x", v40.GetProperty(DecimalProperty.DecimalSeparatorRendition).ToString());
    }
}
