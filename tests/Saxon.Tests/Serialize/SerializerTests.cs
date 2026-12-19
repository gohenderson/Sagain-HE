// New in the port: tests of the character sets and the XML serializer's encodings, below
// fn:serialize (whose answers are in the reference tests, XPathReference.inputs.txt). Each
// expected result was checked against the Java (Saxon-HE 13.1's CharacterSetFactory and
// SerializerFactory, with the same encodings and characters, and its HTML and XHTML emitters,
// HTMLURIEscaper and NamespaceReducer).

using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Serialize;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Tests.Serialize;

public class SerializerTests
{
    [Theory]
    [InlineData("utf-8", "UTF-8", true, true, true, true)]
    [InlineData("UTF8", "UTF-8", true, true, true, true)]
    [InlineData("us-ascii", "US-ASCII", false, false, false, false)]
    [InlineData("ascii", "US-ASCII", false, false, false, false)]
    [InlineData("iso-8859-1", "ISO-8859-1", true, false, false, false)]
    [InlineData("latin1", "ISO-8859-1", true, false, false, false)]
    [InlineData("iso-8859-2", "ISO-8859-2", true, true, false, false)]
    [InlineData("windows-1252", "windows-1252", true, false, true, false)]
    [InlineData("utf-16", "UTF-16", true, true, true, true)]
    [InlineData("UTF-16LE", "UTF-16LE", true, true, true, true)]
    [InlineData("shift_jis", "Shift_JIS", false, false, false, false)]
    public void CharacterSetsKnowTheirCharacters(string encoding, string canonical, bool eAcute, bool aOgonek, bool euro, bool emoji)
    {
        var cs = new CharacterSetFactory().GetCharacterSet(encoding);
        Assert.Equal(canonical, cs.CanonicalName);
        Assert.Equal(eAcute, cs.InCharset(0xE9));
        Assert.Equal(aOgonek, cs.InCharset(0x105));
        Assert.Equal(euro, cs.InCharset(0x20AC));
        Assert.Equal(emoji, cs.InCharset(0x1F600));
    }

    [Fact]
    public void AnUnknownEncodingIsSesu0007()
    {
        var e = Assert.Throws<XPathException>(() => new CharacterSetFactory().GetCharacterSet("nonsense"));
        Assert.Equal("SESU0007", e.ErrorCodeQName?.LocalPart);
        Assert.Equal("Unknown encoding requested: nonsense", e.Message);
    }

    [Theory]
    [InlineData("iso-8859-2", "ąé€", "ąé&#x20ac;")]
    [InlineData("windows-1252", "€ą", "€&#x105;")]
    [InlineData("utf-16", "\U0001F600", "\U0001F600")]
    public void CharactersOutsideTheEncodingAreReferences(string encoding, string text, string expected)
    {
        var config = new Configuration();
        var props = new OutputProperties();
        props.SetProperty(OutputKeys.Method, "xml");
        props.SetProperty(OutputKeys.Encoding, encoding);
        props.SetProperty(OutputKeys.OmitXmlDeclaration, "yes");
        var builder = new UnicodeBuilder();
        var r = config.SerializerFactory.GetReceiver(builder, new SerializationProperties(props), config.MakePipelineConfiguration());
        r.Open();
        r.StartDocument(0);
        r.Characters(StringView.Of(text), Loc.None, 0);
        r.EndDocument();
        r.Close();
        Assert.Equal(expected, builder.ToString());
    }

    // SAXON-BUGS.md 60: the Java uses saxon:newline as the replacement of a regular expression,
    // so a backslash is dropped ('\r' gives "arb") and '$1' throws IndexOutOfBoundsException.
    [Theory]
    [InlineData("\\r", "a\\rb")]
    [InlineData("$1", "a$1b")]
    [InlineData("X", "aXb")]
    public void TheNewlineParameterIsTakenLiterally(string newline, string expected)
    {
        var evaluator = new XPathEvaluator(new Configuration());
        var xpe = evaluator.CreateExpression("serialize('a' || codepoints-to-string(10) || 'b', map{'method': 'text', "
            + "QName('http://saxon.sf.net/', 'newline'): '" + newline + "'})");
        var result = xpe.Evaluate(xpe.CreateDynamicContext(null)).Single();
        Assert.Equal(expected, result.StringValue);
    }

    // SAXON-BUGS.md 61: the Java's AdaptiveEmitter keeps its indentation in a static string that
    // grows on every call; the output (checked against the Java in the reference answers, 40
    // levels deep) is the same every time.
    [Fact]
    public void AdaptiveIndentationIsTheSameEveryTime()
    {
        var evaluator = new XPathEvaluator(new Configuration());
        var xpe = evaluator.CreateExpression(
            "serialize(fold-left(1 to 40, 1, function($a, $i) { [$a] }), map{'method': 'adaptive', 'indent': true()})");
        var first = xpe.Evaluate(xpe.CreateDynamicContext(null)).Single().StringValue;
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(first, xpe.Evaluate(xpe.CreateDynamicContext(null)).Single().StringValue);
        }
        Assert.Equal(3201, first.Length);
        Assert.StartsWith("[\n [\n   [\n     [", first, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1.0, "1")]
    [InlineData(-2.5, "-2.5")]
    [InlineData(0.1, "0.1")]
    [InlineData(1e21, "1e+21")]
    [InlineData(1e20, "100000000000000000000")]
    [InlineData(1.5e-7, "1.5e-7")]
    [InlineData(0.000001, "0.000001")]
    [InlineData(123456789.125, "123456789.125")]
    [InlineData(5e-324, "5e-324")]
    [InlineData(1.7976931348623157e308, "1.7976931348623157e+308")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    [InlineData(-0.0, "0")]
    public void NumbersAreWrittenAsEcmaScriptWritesThem(double value, string expected) =>
        Assert.Equal(expected, Sagain.Serialize.Jcs.NumberToJson.SerializeNumber(value));

    private static string Evaluate(string expression)
    {
        var evaluator = new XPathEvaluator(new Configuration());
        var xpe = evaluator.CreateExpression(expression);
        return xpe.Evaluate(xpe.CreateDynamicContext(null)).Single().StringValue;
    }

    // SAXON-BUGS.md 62: the Java's HTML 4 and HTML5 emitters share one static set of empty
    // elements, so once an HTML5 emitter has been made in the JVM, HTML 4 writes wbr, source,
    // track and keygen as empty tags too. The port gives what a fresh JVM gives, every time.
    [Fact]
    public void Html4EmptyElementsDontDependOnHtml5HavingBeenUsed()
    {
        const string Html4 = "serialize(parse-xml('<p><wbr/><source/><track/><keygen/></p>'), "
            + "map{'method': 'html', 'version': '4.01', 'indent': false()})";
        const string Expected = "<p><wbr></wbr><source></source><track></track><keygen></keygen></p>";
        Assert.Equal(Expected, Evaluate(Html4));
        Assert.Equal("<p><wbr></p>", Evaluate("serialize(parse-xml('<p><wbr/></p>'), map{'method': 'html'})"));
        Assert.Equal(Expected, Evaluate(Html4));
    }

    // SAXON-BUGS.md 63: the Java's xhtml method chooses URI attributes with the html method's
    // test (names as written, case-blind, any namespace), so it escapes a no-namespace
    // a/@href and A/@HREF and not a prefixed XHTML h:a/@href. The port escapes only
    // no-namespace attributes of XHTML elements. The Java's answers are in the comments.
    [Theory]
    [InlineData("<a href=\"x&#xE9;\"/>", "<a href=\"x\u00E9\"></a>")] // Java: x%C3%A9
    [InlineData("<A HREF=\"x&#xE9;\"/>", "<A HREF=\"x\u00E9\"></A>")] // Java: x%C3%A9
    [InlineData("<h:a xmlns:h=\"http://www.w3.org/1999/xhtml\" href=\"x&#xE9;\"/>",
        "<h:a xmlns:h=\"http://www.w3.org/1999/xhtml\" href=\"x%C3%A9\"></h:a>")] // Java: x\u00E9
    [InlineData("<a xmlns=\"http://www.w3.org/1999/xhtml\" HREF=\"x&#xE9;\"/>",
        "<a xmlns=\"http://www.w3.org/1999/xhtml\" HREF=\"x\u00E9\"></a>")] // Java: x%C3%A9
    [InlineData("<a xmlns=\"http://www.w3.org/1999/xhtml\" href=\"x&#xE9;\"/>",
        "<a xmlns=\"http://www.w3.org/1999/xhtml\" href=\"x%C3%A9\"></a>")] // Java: the same
    public void XhtmlUriAttributesAreThoseOfXhtmlElements(string xml, string expected) =>
        Assert.Equal(expected, Evaluate("serialize(parse-xml('" + xml + "'), map{'method': 'xhtml'})"));

    [Theory]
    [InlineData("plain?a=1&b=2", "plain?a=1&b=2")]
    [InlineData("x y\u00E9", "x y%C3%A9")]
    [InlineData("\U0001F600", "%F0%9F%98%80")]
    [InlineData("e\u0301", "%C3%A9")]
    [InlineData("tab\there", "tab%09here")]
    public void UrisAreEscapedAsUtf8(string uri, string expected) =>
        Assert.Equal(expected, HtmlUriEscaper.EscapeUrl(uri, true));

    [Fact]
    public void UriEscapingWithoutNormalizationKeepsCombiningCharacters() =>
        Assert.Equal("e%CC%81", HtmlUriEscaper.EscapeUrl("e\u0301", false));

    // The Java's NamespaceReducer, in 13.1, passes everything on and records no namespaces.
    [Fact]
    public void TheNamespaceReducerKnowsOnlyTheXmlNamespace()
    {
        var config = new Configuration();
        var reducer = new Sagain.Event.NamespaceReducer(new Sagain.Event.Sink(config.MakePipelineConfiguration()));
        Assert.Equal(["xml"], reducer.Prefixes());
        Assert.Equal(Sagain.Om.NamespaceUri.Xml, reducer.GetUriForPrefix("xml", true));
        Assert.Equal(Sagain.Om.NamespaceUri.Null, reducer.GetUriForPrefix("", false));
        Assert.Equal(Sagain.Om.NamespaceUri.Null, reducer.GetUriForPrefix("", true));
        Assert.Null(reducer.GetUriForPrefix("x", true));
        var e = Assert.Throws<InvalidOperationException>(reducer.EndElement);
        Assert.Equal("Attempt to output end tag with no matching start tag", e.Message);
    }
}
