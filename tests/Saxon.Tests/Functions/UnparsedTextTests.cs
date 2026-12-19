// New in the port: tests of unparsed-text(), unparsed-text-lines(), unparsed-text-available()
// and json-doc() on files, which the reference answers (XPathReferenceTests) can't show, as they
// have no files or base URI. Each expected result was checked against the Java with
// net.sf.saxon.Query on the same bytes, except where a test names a Java bug.

using System.Text;
using Sagain.Lib;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Tests.Functions;

public sealed class UnparsedTextTests : IDisposable
{
    private readonly string _dir;
    private readonly string _baseUri;

    public UnparsedTextTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "saxon-unparsed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _baseUri = new Uri(_dir + Path.DirectorySeparatorChar).AbsoluteUri;
        Write("bom8.txt", [0xEF, 0xBB, 0xBF, .. "hello"u8]);
        Write("bom16be.txt", [0xFE, 0xFF, 0, (byte)'h', 0, (byte)'i']);
        Write("le16.txt", Encoding.Unicode.GetBytes("hi there"));
        Write("bad8.txt", [(byte)'a', (byte)'b', 0xFF, (byte)'c', (byte)'d']);
        Write("latin1.txt", [(byte)'c', (byte)'a', (byte)'f', 0xE9]);
        Write("lines.txt", "a\rb\nc\r\nd"u8.ToArray());
        Write("ctrl.txt", [(byte)'a', 1, (byte)'b']);
        Write("decl.txt", [.. "<?xml version=\"1.0\" encoding=\"iso-8859-1\"?>"u8, 0xE9]);
        Write("j.json", "{\"a\": [1, true, null]}"u8.ToArray());
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private void Write(string name, byte[] bytes) => File.WriteAllBytes(Path.Combine(_dir, name), bytes);

    private List<string> Run(string xpath, Configuration? config = null)
    {
        var evaluator = new XPathEvaluator(config ?? new Configuration());
        evaluator.StaticContext.BaseUri = _baseUri;
        var xpe = evaluator.CreateExpression(xpath);
        return xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue).ToList();
    }

    private string Error(string xpath) => Assert.Throws<XPathException>(() => Run(xpath)).ErrorCodeQName!.LocalPart;

    [Theory]
    [InlineData("unparsed-text('bom8.txt')", "hello")]
    [InlineData("unparsed-text('bom16be.txt')", "hi")]
    [InlineData("unparsed-text('bom16be.txt', 'utf-16')", "hi")]
    [InlineData("unparsed-text('latin1.txt', 'iso-8859-1')", "café")]
    [InlineData("unparsed-text('decl.txt')", "<?xml version=\"1.0\" encoding=\"iso-8859-1\"?>é")]
    [InlineData("unparsed-text('bom8.txt', 'iso-8859-1')", "ï»¿hello")]
    [InlineData("unparsed-text-available('bom8.txt')", "true")]
    [InlineData("unparsed-text-available('missing.txt')", "false")]
    [InlineData("string-join(unparsed-text-lines('lines.txt'), '|')", "a|b|c|d")]
    public void TextIsReadAsTheJavaReadsIt(string xpath, string expected) => Assert.Equal([expected], Run(xpath));

    [Fact]
    public void JsonDocParsesTheFile()
    {
        // The Java gives map{"a":[1.0e0,true(),()]}
        Assert.Equal(["1", "true", "0", "xs:double"],
            Run("let $m := json-doc('j.json') return ($m?a(1), $m?a(2), count($m?a(3)), " +
                "if ($m?a(1) instance of xs:double) then 'xs:double' else 'other')"));
    }

    [Theory]
    [InlineData("unparsed-text('bad8.txt')", "FOUT1200")]
    [InlineData("unparsed-text('bad8.txt', 'utf-8')", "FOUT1190")]
    [InlineData("unparsed-text('ctrl.txt')", "FOUT1190")]
    [InlineData("unparsed-text-lines('ctrl.txt')", "FOUT1190")]
    [InlineData("unparsed-text('missing.txt')", "FOUT1170")]
    [InlineData("unparsed-text('missing.txt', 'utf-8')", "FOUT1170")]
    [InlineData("unparsed-text('bom8.txt#frag')", "FOUT1170")]
    [InlineData("unparsed-text-lines('bad8.txt')", "FOUT1200")]
    public void ErrorsHaveTheJavasCodes(string xpath, string code) => Assert.Equal(code, Error(xpath));

    [Fact]
    public void MessagesAreTheJavas()
    {
        // Saxon writes file:/tmp/x/ and file:/C:/x/ (System.Uri's AbsolutePath may drop the slash before C:)
        var uri = "file:/" + new Uri(_baseUri).AbsolutePath.TrimStart('/');
        Assert.Equal("Failed to read input file " + uri + "bad8.txt (java.nio.charset.MalformedInputException)",
            Assert.Throws<XPathException>(() => Run("unparsed-text('bad8.txt')")).Message);
        Assert.Equal("The text file contains a character that is illegal in XML (line=1 column=3 value=hex 1)",
            Assert.Throws<XPathException>(() => Run("unparsed-text('ctrl.txt')")).Message);
        // (The Java's line and column for unparsed-text-lines are one less and one more.)
        Assert.Equal("The unparsed-text file contains a character that is illegal in XML (line=0 column=3 value=hex 1)",
            Assert.Throws<XPathException>(() => Run("unparsed-text-lines('ctrl.txt')")).Message);
        Assert.Equal("Cannot read " + uri + "missing.txt",
            Assert.Throws<XPathException>(() => Run("unparsed-text('missing.txt')")).Message);
        Assert.Equal("unparsed-text(): cannot retrieve " + uri + "missing.txt",
            Assert.Throws<XPathException>(() => Run("unparsed-text('missing.txt', 'utf-8')")).Message);
        Assert.Equal("java.io.UnsupportedEncodingException: Unable to get reader with encoding: nonsense",
            Assert.Throws<XPathException>(() => Run("unparsed-text('latin1.txt', 'nonsense')")).Message);
    }

    [Fact]
    public void Utf16WithoutAByteOrderMarkIsRecognized()
    {
        // SAXON-BUGS.md 57: the Java reads it as UTF-8, and fails with FOUT1190 on its zero bytes.
        Assert.Equal(["hi there"], Run("unparsed-text('le16.txt')"));
    }

    [Fact]
    public void AnUnknownEncodingIsFout1190()
    {
        // SAXON-BUGS.md 58: the Java gives FOUT1170.
        Assert.Equal("FOUT1190", Error("unparsed-text('latin1.txt', 'nonsense')"));
        Assert.Equal("FOUT1190", Error("unparsed-text-lines('latin1.txt', 'nonsense')"));
    }

    [Fact]
    public void LinesThatCantBeDecodedInTheGivenEncodingAreFout1190()
    {
        // SAXON-BUGS.md 59: the Java gives FOUT1200.
        Assert.Equal("FOUT1190", Error("unparsed-text-lines('bad8.txt', 'utf-8')"));
    }

    [Theory]
    [InlineData("unparsed-text('http://example.com/a.txt')")]
    [InlineData("unparsed-text('ftp://example.com/a.txt', 'utf-8')")]
    public void TheDefaultResolverReadsOnlyFiles(string xpath)
    {
        // SECURITY.md: no network access by default (the Java would fetch these).
        Assert.Equal("FOUT1170", Error(xpath));
        Assert.Equal(["false"], Run(xpath.Replace("unparsed-text(", "unparsed-text-available(")));
    }

    private sealed class Supplier(string uri, string text) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) =>
            request.Uri == uri ? new StreamSource(new MemoryStream(Encoding.UTF8.GetBytes(text)), uri) : null;
    }

    [Fact]
    public void AResourceResolverCanSupplyTheText()
    {
        var config = new Configuration { ResourceResolver = new Supplier("http://example.com/a.txt", "x\ny") };
        Assert.Equal(["x", "y"], Run("unparsed-text-lines('http://example.com/a.txt')", config));
        Assert.Equal(["x\ny"], Run("unparsed-text('http://example.com/a.txt', 'utf-8')", config));
        Assert.Equal(["true"], Run("unparsed-text-available('http://example.com/a.txt')", config));
    }
}
