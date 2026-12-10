// New in the port: tests of the resource resolver that an XSLT transformer, an XPath selector
// and an XQuery evaluator each take for themselves (Java s9api's setResourceResolver), asked
// before the configuration's.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Saxon.Api;
using Saxon.Lib;
using ResourceRequest = Saxon.Lib.ResourceRequest;

namespace Saxon.Tests.Api;

public class ResourceResolverTests
{
    private const string DocUri = "http://example.com/d.xml";

    // Supplies one resource, by its absolute URI, and gives null for every other.
    private sealed class Supplier(string uri, string text) : IResourceResolver
    {
        public int Calls { get; private set; }

        public Source? Resolve(ResourceRequest request)
        {
            Calls++;
            return request.Uri == uri ? new StreamSource(new MemoryStream(Encoding.UTF8.GetBytes(text)), uri) : null;
        }
    }

    private static Supplier Doc(string text) => new(DocUri, text);

    [Fact]
    public void AnXPathSelectorsResolverSuppliesItsDocuments()
    {
        var proc = new Processor(false);
        var sel = proc.NewXPathCompiler().Compile("doc('" + DocUri + "')/d/string()").Load();
        Assert.Null(sel.ResourceResolver);
        var e = Assert.Throws<SaxonApiException>(() => sel.Evaluate());
        Assert.Equal("FODC0002", e.ErrorCode?.LocalName);

        sel = proc.NewXPathCompiler().Compile("doc('" + DocUri + "')/d/string()").Load();
        var resolver = Doc("<d>sel</d>");
        sel.ResourceResolver = resolver;
        Assert.Same(resolver, sel.ResourceResolver);
        Assert.Equal("sel", sel.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void EachSelectorHasItsOwnResolver()
    {
        var exec = new Processor(false).NewXPathCompiler().Compile("doc('" + DocUri + "')/d/string()");
        var s1 = exec.Load();
        var s2 = exec.Load();
        s1.ResourceResolver = Doc("<d>one</d>");
        s2.ResourceResolver = Doc("<d>two</d>");
        Assert.Equal("one", s1.EvaluateSingle()!.ToString());
        Assert.Equal("two", s2.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void TheConfigurationsResolverIsAskedWhenTheSelectorsGivesNull()
    {
        var proc = new Processor(false);
        proc.UnderlyingConfiguration.ResourceResolver = Doc("<d>config</d>");
        var sel = proc.NewXPathCompiler().Compile("doc('" + DocUri + "')/d/string()").Load();
        var other = new Supplier("http://example.com/other.xml", "<d>other</d>");
        sel.ResourceResolver = other;
        Assert.Equal("config", sel.EvaluateSingle()!.ToString());
        Assert.Equal(1, other.Calls);
    }

    [Fact]
    public void TheSelectorsResolverIsAskedBeforeTheConfigurations()
    {
        var proc = new Processor(false);
        proc.UnderlyingConfiguration.ResourceResolver = Doc("<d>config</d>");
        var sel = proc.NewXPathCompiler().Compile("doc('" + DocUri + "')/d/string()").Load();
        sel.ResourceResolver = Doc("<d>selector</d>");
        Assert.Equal("selector", sel.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void ATransformersResolverSuppliesDocAndDocument()
    {
        const string xsl = """
            <xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>
              <xsl:template name='xsl:initial-template'>
                <r><xsl:value-of select="doc('http://example.com/d.xml')/d, document('http://example.com/d.xml')/d"/></r>
              </xsl:template>
            </xsl:stylesheet>
            """;
        var exec = new Processor(false).NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null));

        var t30 = exec.Load30();
        Assert.Null(t30.ResourceResolver);
        t30.ResourceResolver = Doc("<d>x</d>");
        Assert.Equal("<r>x x</r>", t30.CallTemplate(null).ToString());

        var t = exec.Load();
        t.ResourceResolver = Doc("<d>y</d>");
        t.InitialTemplate = new QName("http://www.w3.org/1999/XSL/Transform", "initial-template");
        var dest = new XdmDestination();
        t.Destination = dest;
        t.Transform();
        Assert.Equal("<r>y y</r>", dest.XdmNode!.ToString());
    }

    [Fact]
    public void AnXQueryEvaluatorsResolverSuppliesItsDocuments()
    {
        var ev = new Processor(false).NewXQueryCompiler().Compile(
            "declare function local:f() { doc('" + DocUri + "')/d/string() }; local:f#0()").Load();
        Assert.Null(ev.ResourceResolver);
        ev.ResourceResolver = Doc("<d>q</d>");
        Assert.Equal("q", ev.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void TransformPassesTheCallersResolverOn()
    {
        // As the Java's TransformFn: the stylesheet is fetched, and its documents read,
        // through the caller's resolver.
        const string xsl = """
            <xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>
              <xsl:template name='xsl:initial-template'>
                <xsl:value-of select="doc('http://example.com/d.xml')/d"/>
              </xsl:template>
            </xsl:stylesheet>
            """;
        var docs = Doc("<d>inner</d>");
        var style = new Supplier("http://example.com/s.xsl", xsl);
        var sel = new Processor(false).NewXPathCompiler().Compile(
            "string(transform(map{'stylesheet-location': 'http://example.com/s.xsl', " +
            "'initial-template': QName('http://www.w3.org/1999/XSL/Transform', 'initial-template')})?output)").Load();
        sel.ResourceResolver = new Both(style, docs);
        Assert.Equal("inner", sel.EvaluateSingle()!.ToString());
    }

    private sealed class Both(IResourceResolver a, IResourceResolver b) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) => a.Resolve(request) ?? b.Resolve(request);
    }
}
