// New in the port: tests of the errors, messages, resolvers and resources of the API, shaped as in
// SaxonCS's published API (ARCHITECTURE.md, "Sagain.Api"). They import only Sagain.Api, as code
// written for SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Xml;
using Sagain.Api;

namespace Sagain.Tests.Api;

public class SaxonCsResourceTests
{
    private readonly Processor _proc = new(false);

    private static readonly Uri Base = new("http://example.com/dir/main.xsl");

    private XsltExecutable Compile(string body, XsltCompiler? compiler = null)
    {
        compiler ??= _proc.NewXsltCompiler();
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" + body + "</xsl:stylesheet>";
        return compiler.Compile(new Sagain.Lib.StreamSource(new StringReader(xsl), Base.ToString()));
    }

    private static string Run(XsltExecutable exec, Action<Xslt30Transformer>? setUp = null)
    {
        var t = exec.Load30();
        setUp?.Invoke(t);
        return t.CallTemplate(new QName("main")).ToString();
    }

    [Fact]
    public void StaticErrorsGoToTheErrorReporter()
    {
        var errors = new List<Error>();
        var compiler = _proc.NewXsltCompiler();
        compiler.ErrorReporter = errors.Add;
        Assert.Throws<SaxonApiException>(() => Compile("<xsl:template name='main'>\n<xsl:value-of select='1 +'/></xsl:template>", compiler));
        var e = Assert.Single(errors, x => !x.IsWarning);
        Assert.Equal("XPST0003", e.ErrorCode!.LocalName);
        Assert.Equal(2, e.Location!.LineNumber);
        Assert.Equal(Base, e.Location.SystemId);
        Assert.Contains("XPST0003", e.ToString());
        Assert.True(e.AsWarning().IsWarning);
    }

    [Fact]
    public void QueryAndXPathErrorsGoToTheirReporters()
    {
        var errors = new List<Error>();
        var qc = _proc.NewXQueryCompiler();
        qc.ErrorReporter = errors.Add;
        var ex = Assert.Throws<SaxonApiException>(() => qc.Compile("1 +"));
        Assert.Contains(errors, e => e.ErrorCode?.LocalName == "XPST0003");
        Assert.Equal("XPST0003", ex.ErrorCode!.LocalName);
        Assert.Equal(ex.Message, ex.InnerMessage);
        Assert.NotNull(ex.UnderlyingException);
        Assert.False(ex.IsTypeError);
        Assert.False(ex.IsWarning);

        var warnings = new List<Error>();
        var xp = _proc.NewXPathCompiler();
        xp.WarningHandler = warnings.Add;
        xp.Compile("(1, 2)[3.5]");
    }

    [Fact]
    public void TypeErrorsSaySo()
    {
        var ex = Assert.Throws<SaxonApiException>(() => _proc.NewXPathCompiler().Evaluate("'a' + 1", null));
        Assert.True(ex.IsTypeError);
        Assert.True(ex.ColumnNumber >= -1);
    }

    [Fact]
    public void MessagesGoToTheMessageListener()
    {
        var messages = new List<Message>();
        var exec = Compile("<xsl:template name='main'>\n<xsl:message select=\"'hi'\"/><xsl:sequence select='1'/></xsl:template>");
        Assert.Equal("1", Run(exec, t => t.MessageListener = messages.Add));
        var m = Assert.Single(messages);
        Assert.Equal("hi", m.StringValue);
        Assert.False(m.Terminate);
        Assert.Equal(2, m.Location.LineNumber);
        Assert.Equal("XTMM9000", m.ErrorCode.LocalName);
    }

    [Fact]
    public void ResultDocumentsGoToTheHandler()
    {
        var seen = new List<string>();
        var results = new Dictionary<string, XdmDestination>();
        var exec = Compile("<xsl:template name='main'><xsl:result-document href='out/a.xml'><a/></xsl:result-document><xsl:sequence select='1'/></xsl:template>");
        Run(exec, t =>
        {
            t.BaseOutputURI = "http://example.com/results/main.xml";
            t.ResultDocumentHandler = (href, baseUri) =>
            {
                seen.Add(href + " " + baseUri);
                return results[href] = new XdmDestination();
            };
            Assert.NotNull(t.ResultDocumentHandler);
        });
        Assert.Equal(["out/a.xml http://example.com/results/main.xml"], seen);
        Assert.Equal("<a/>", results["out/a.xml"].XdmNode!.ToString());
    }

    [Fact]
    public void DocumentsAndTextComeFromTheResolvers()
    {
        var requests = new List<string>();
        var exec = Compile("<xsl:template name='main'><xsl:sequence select=\"string-join((string(doc('a.xml')/a), string(doc('b.xml')/b), unparsed-text('t.txt')), ' ')\"/></xsl:template>");
        var builder = _proc.NewDocumentBuilder();
        var result = Run(exec, t =>
        {
            t.XmlDocumentResolver = request =>
            {
                requests.Add(request.Uri + " " + (request.Nature == ResourceRequest.XML_NATURE));
                return request.Uri!.ToString().EndsWith("a.xml", StringComparison.Ordinal)
                    ? new NodeResource(builder.Build(new StringReader("<a>A</a>")))
                    : new TextResource("<b>B</b>", request.Uri);
            };
            t.TextResolver = request => new TextResource(new MemoryStream(Encoding.UTF8.GetBytes("T")), Encoding.UTF8, request.Uri);
            Assert.NotNull(t.XmlDocumentResolver);
            Assert.NotNull(t.TextResolver);
        });
        Assert.Equal("A B T", result);
        Assert.Equal(["http://example.com/dir/a.xml True", "http://example.com/dir/b.xml True"], requests);
    }

    [Fact]
    public void XPathAndQueriesUseTheirResolvers()
    {
        var builder = _proc.NewDocumentBuilder();
        ResourceResolver resolver = _ => new NodeResource(builder.Build(new StringReader("<a>A</a>")));
        var sel = _proc.NewXPathCompiler().Compile("string(doc('http://example.com/x.xml'))").Load();
        sel.XmlDocumentResolver = resolver;
        sel.TextResolver = _ => new TextResource("T", null);
        Assert.Equal("A", sel.EvaluateSingle()!.ToString());
        var sel2 = _proc.NewXPathCompiler().Compile("unparsed-text('http://example.com/t.txt')").Load();
        sel2.TextResolver = _ => new TextResource(new StringReader("T"), null);
        Assert.Equal("T", sel2.EvaluateSingle()!.ToString());
        var eval = _proc.NewXQueryCompiler().Compile("string(doc('http://example.com/x.xml'))").Load();
        eval.XmlDocumentResolver = resolver;
        Assert.Equal("A", eval.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void StylesheetModulesComeFromTheModuleResolver()
    {
        var compiler = _proc.NewXsltCompiler();
        compiler.StylesheetModuleResolver = request =>
            request.Uri == new Uri("http://example.com/dir/inc.xsl")
                ? new TextResource("<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:function name='f:f' xmlns:f='urn:f'><xsl:sequence select='42'/></xsl:function></xsl:stylesheet>", request.Uri)
                : null;
        var exec = Compile("<xsl:include href='inc.xsl'/><xsl:template name='main' xmlns:f='urn:f'><xsl:sequence select='f:f()'/></xsl:template>", compiler);
        Assert.Equal("42", Run(exec));
    }

    [Fact]
    public void LibraryModulesComeFromTheQueryResolver()
    {
        var qc = _proc.NewXQueryCompiler();
        var asked = new List<string>();
        qc.XQueryResolver = (moduleUri, baseUri, hints) =>
        {
            asked.Add(moduleUri + " " + string.Join(",", hints.Select(h => h.ToString())));
            return [new TextResource("module namespace m = 'urn:m'; declare function m:f() { 7 };", new Uri("http://example.com/m.xq"))];
        };
        Assert.NotNull(qc.XQueryResolver);
        qc.BaseUri = new Uri("http://example.com/q.xq");
        var result = qc.Compile("import module namespace m = 'urn:m' at 'm.xq'; m:f()").Load().EvaluateSingle();
        Assert.Equal("7", result!.ToString());
        Assert.Equal(["urn:m http://example.com/m.xq"], asked);
    }

    [Fact]
    public void TheProcessorsResolverIsCombined()
    {
        var proc = new Processor(false);
        var builder = proc.NewDocumentBuilder();
        proc.SetResourceResolver(r => r.Uri!.ToString().EndsWith("a.xml", StringComparison.Ordinal) ? new TextResource("<a>A</a>", r.Uri) : null, false);
        proc.SetResourceResolver(r => r.Uri!.ToString().EndsWith("b.xml", StringComparison.Ordinal) ? new NodeResource(builder.Build(new StringReader("<b>B</b>"))) : null, true);
        var xp = proc.NewXPathCompiler();
        Assert.Equal("A B", xp.Evaluate("string(doc('http://example.com/a.xml')) || ' ' || string(doc('http://example.com/b.xml'))", null).ToString());
    }

    [Fact]
    public void CollectionsAreResources()
    {
        var proc = new Processor(false);
        var builder = proc.NewDocumentBuilder();
        proc.RegisterCollection(new Uri("http://example.com/c"),
        [
            new NodeResource(builder.Build(new StringReader("<a/>"))),
            new TextResource("text", new Uri("http://example.com/t.txt")),
            new BinaryResource([1, 2, 3], new Uri("http://example.com/b.bin")),
        ]);
        var xp = proc.NewXPathCompiler();
        Assert.Equal("element(a) text AQID",
            xp.Evaluate("string-join(collection('http://example.com/c') ! (if (. instance of node()) then 'element(' || name(*) || ')' else string(.)), ' ')", null).ToString());
        proc.CollectionFinder = uri => uri?.ToString() == "http://example.com/d"
            ? [new XmlReaderResource(builder, XmlReader.Create(new StringReader("<d/>")))]
            : null;
        Assert.Equal("d", xp.Evaluate("name(collection('http://example.com/d')/*)", null).ToString());
        Assert.Single(proc.CollectionFinder(new Uri("http://example.com/d"))!);
        Assert.NotNull(proc.StandardCollectionFinder);
    }

    [Fact]
    public void ResourceRequestsHaveUris()
    {
        var r = new ResourceRequest
        {
            Uri = new Uri("http://example.com/a"),
            BaseUri = new Uri("http://example.com/"),
            RelativeUri = "a",
            Nature = ResourceRequest.TEXT_NATURE,
            Encoding = Encoding.UTF8,
        };
        Assert.Equal("http://example.com/a", r.Implementation.Uri);
        Assert.Equal("utf-8", r.Implementation.RequestedEncoding);
        Assert.Equal(Encoding.UTF8.WebName, r.Encoding!.WebName);
        Assert.False(r.UriIsNamespace);
        Assert.Equal("text/plain", new TextResource("x", null).ContentType);
        Assert.True(new TextResource(new StringReader("x"), null).hasReader());
        Assert.True(new TextResource(new MemoryStream(), null).hasStream());
        Assert.Equal("AQI=", new BinaryResource([1, 2], null).GetXdmItem().ToString());
    }
}
