// New in the port: tests of doc(), doc-available() and document-uri() on files, which the
// reference answers (XPathReferenceTests) can't show, as they have no files or base URI. Each
// expected result was checked against the Java (s9api XPathCompiler, with the
// DirectResourceResolver, the port's only resolver) on the same files.

using System.Text;
using Sagain.Lib;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Tests.Functions;

public sealed class DocTests : IDisposable
{
    private readonly string _dir;
    private readonly string _baseUri;

    // Saxon writes file:/tmp/x/ and file:/C:/x/ where System.Uri writes file:///.
    private readonly string _saxonBase;

    public DocTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "saxon-doc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _baseUri = new Uri(_dir + Path.DirectorySeparatorChar).AbsoluteUri;
        _saxonBase = "file:/" + new Uri(_baseUri).AbsolutePath.TrimStart('/');
        File.WriteAllText(Path.Combine(_dir, "x.xml"), "<doc><p xml:id=\"i1\">one</p></doc>");
        File.WriteAllText(Path.Combine(_dir, "bad.xml"), "<doc>");
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private List<string> Run(string xpath, Configuration? config = null)
    {
        var evaluator = new XPathEvaluator(config ?? new Configuration());
        evaluator.StaticContext.BaseUri = _saxonBase;
        var xpe = evaluator.CreateExpression(xpath);
        return xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue).ToList();
    }

    private XPathException Error(string xpath) => Assert.Throws<XPathException>(() => Run(xpath));

    [Theory]
    [InlineData("doc('x.xml')/doc/p/string()", "one")]
    [InlineData("doc('x.xml') is doc('./x.xml')", "true")]
    [InlineData("doc('x.xml#i1')/name()", "p")]
    [InlineData("doc('x.xml#')/doc/p/string()", "one")]
    [InlineData("count(doc(()))", "0")]
    [InlineData("doc-available('x.xml')", "true")]
    [InlineData("doc-available('missing.xml')", "false")]
    [InlineData("doc-available('bad.xml')", "false")]
    [InlineData("doc-available(':')", "false")]
    [InlineData("doc-available('x.xml#1a')", "false")]
    [InlineData("doc-available(())", "false")]
    [InlineData("count(document-uri(doc('x.xml#i1')))", "0")]
    [InlineData("count(document-uri(doc('x.xml')/doc))", "0")]
    [InlineData("count(document-uri(()))", "0")]
    [InlineData("count(document-uri(parse-xml('<a/>')))", "0")]
    [InlineData("doc('x.xml')/document-uri() eq document-uri(doc('x.xml'))", "true")]
    public void DocumentsAreLoadedAsTheJavaLoadsThem(string xpath, string expected) =>
        Assert.Equal([expected], Run(xpath));

    [Fact]
    public void TheDocumentUriIsTheAbsoluteUriAsWritten()
    {
        Assert.Equal([_saxonBase + "x.xml"], Run("document-uri(doc('x.xml'))"));
        Assert.Equal([_saxonBase + "x.xml"], Run("base-uri(doc('x.xml'))"));
        var tripleSlash = "file:///" + _saxonBase.Substring(6);
        Assert.Equal([tripleSlash + "x.xml"], Run("document-uri(doc('" + tripleSlash + "x.xml'))"));
        Assert.Equal(["true"], Run("doc('" + tripleSlash + "x.xml') is doc('x.xml')"));
    }

    [Theory]
    [InlineData("doc('missing.xml')", "FODC0002")]
    [InlineData("doc('bad.xml')", "FODC0002")]
    [InlineData("doc('')", "FODC0002")]
    [InlineData("doc(':')", "FODC0002")]
    [InlineData("doc('x.xml#zz')", "FODC0002")]
    [InlineData("doc('x.xml#1a')", "XTDE1160")]
    [InlineData("doc('a b.xml')", "FODC0002")]
    [InlineData("doc('nofile:x')", "FODC0002")]
    [InlineData("(doc-available('bad.xml'), doc('bad.xml'))", "FODC0002")]
    public void ErrorsHaveTheJavasCodes(string xpath, string code) =>
        Assert.Equal(code, Error(xpath).ErrorCodeQName!.LocalPart);

    [Fact]
    public void MessagesAreTheJavas()
    {
        Assert.Equal("I/O error reported by XML parser processing " + _saxonBase + "missing.xml",
            Error("doc('missing.xml')").Message);
        Assert.Equal("I/O error reported by XML parser processing " + _saxonBase + "a%20b.xml",
            Error("doc('a b.xml')").Message);
        Assert.Equal("Failed to load document x.xml#zz", Error("doc('x.xml#zz')").Message);
        Assert.Equal("The fragment identifier {1a} is not a valid NCName", Error("doc('x.xml#1a')").Message);
        Assert.Equal("Document has been marked not available: " + _saxonBase + "bad.xml",
            Error("(doc-available('bad.xml'), doc('bad.xml'))").Message);
        Assert.StartsWith("Error reported by XML parser: ", Error("doc('bad.xml')").Message);
    }

    [Theory]
    [InlineData("doc('http://localhost:1/x.xml')")]
    [InlineData("doc('ftp://example.com/x.xml')")]
    public void TheDefaultResolverReadsOnlyFiles(string xpath)
    {
        // SECURITY.md: no network access by default (the Java would try to fetch these).
        Assert.Equal("FODC0002", Error(xpath).ErrorCodeQName!.LocalPart);
        Assert.Equal(["false"], Run(xpath.Replace("doc(", "doc-available(")));
    }

    [Fact]
    public void DocReadsExternalEntitiesInFiles()
    {
        // as the Java does (SECURITY.md)
        File.WriteAllText(Path.Combine(_dir, "text.txt"), "TEXT");
        File.WriteAllText(Path.Combine(_dir, "ent.xml"),
            "<!DOCTYPE a [<!ENTITY e SYSTEM \"text.txt\">]><a>&e;</a>");
        Assert.Equal(["TEXT"], Run("string(doc('ent.xml'))"));
    }

    [Fact]
    public void AResourceResolverCanSupplyAnEntity()
    {
        File.WriteAllText(Path.Combine(_dir, "ent2.xml"),
            "<!DOCTYPE a [<!ENTITY e SYSTEM \"http://example.com/e.txt\">]><a>&e;</a>");
        var config = new Configuration { ResourceResolver = new Supplier("http://example.com/e.txt", "supplied") };
        Assert.Equal(["supplied"], Run("string(doc('ent2.xml'))", config));
    }

    private sealed class Supplier(string uri, string text) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) =>
            request.Uri == uri ? new StreamSource(new MemoryStream(Encoding.UTF8.GetBytes(text)), uri) : null;
    }

    [Fact]
    public void AResourceResolverCanSupplyTheDocument()
    {
        var config = new Configuration { ResourceResolver = new Supplier("http://example.com/d.xml", "<d>hi</d>") };
        Assert.Equal(["hi", "http://example.com/d.xml"],
            Run("doc('http://example.com/d.xml')/d/string(), document-uri(doc('http://example.com/d.xml'))", config));
    }
}
