// New in the port: tests of the character sets and the XML serializer's encodings, below
// fn:serialize (whose answers are in the reference tests, XPathReference.inputs.txt). Each
// expected result was checked against the Java (Saxon-HE 13.1's CharacterSetFactory and
// SerializerFactory, with the same encodings and characters).

using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Serialize;
using Saxon.Serialize.CharCode;
using Saxon.Str;
using Saxon.Sxpath;
using Saxon.Trans;

namespace Saxon.Tests.Serialize;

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
}
