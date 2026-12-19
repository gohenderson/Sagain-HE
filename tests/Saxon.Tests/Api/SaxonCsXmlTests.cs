// New in the port: tests of the API's bridges to System.Xml and LINQ to XML (XmlWriterDestination,
// DomDestination, LinqDestination, DocumentBuilder.Build over a DOM node or an XContainer, and
// XdmNode.WriteTo), shaped as in SaxonCS's published API (ARCHITECTURE.md, "Sagain.Api"). They
// import only Sagain.Api, as code written for SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Xml;
using System.Xml.Linq;
using Sagain.Api;

namespace Sagain.Tests.Api;

public class SaxonCsXmlTests
{
    private const string Stylesheet =
        "<xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>" +
        "<xsl:template name='xsl:initial-template'>" +
        "<out xmlns='http://example.com/d' xmlns:p='http://example.com/p' a='1' p:b='2'>" +
        "<p:inner>text &amp; more</p:inner><xsl:comment>c</xsl:comment><xsl:processing-instruction name='pi'>data</xsl:processing-instruction></out>" +
        "</xsl:template></xsl:stylesheet>";

    private readonly Processor _proc = new(false);

    private Xslt30Transformer Transformer() =>
        _proc.NewXsltCompiler().Compile(new StringReader(Stylesheet)).Load30();

    private static XmlDocument Parse(string xml)
    {
        var doc = new XmlDocument { XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        doc.Load(reader);
        return doc;
    }

    private static void CheckOut(XmlElement root)
    {
        Assert.Equal("out", root.LocalName);
        Assert.Equal("http://example.com/d", root.NamespaceURI);
        Assert.Equal("1", root.GetAttribute("a"));
        Assert.Equal("2", root.GetAttribute("b", "http://example.com/p"));
        var inner = (XmlElement)root.FirstChild!;
        Assert.Equal("p", inner.Prefix);
        Assert.Equal("http://example.com/p", inner.NamespaceURI);
        Assert.Equal("text & more", inner.InnerText);
        Assert.IsType<XmlComment>(root.ChildNodes[1]);
        Assert.Equal("pi", ((XmlProcessingInstruction)root.ChildNodes[2]!).Target);
    }

    [Fact]
    public void XmlWriterDestinationsWriteEvents()
    {
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true };
        using (var writer = XmlWriter.Create(sb, settings))
        {
            var dest = new XmlWriterDestination(writer);
            Assert.False(dest.CloseAfterUse);
            Assert.Same(dest, dest.UnderlyingDestination);
            Transformer().CallTemplate(null, dest);
            // Flushed, not closed: the writer can still be used
            Assert.Equal(WriteState.Content, writer.WriteState);
        }
        var doc = Parse(sb.ToString());
        CheckOut(doc.DocumentElement!);
    }

    [Fact]
    public void XmlWriterDestinationsCanCloseTheWriter()
    {
        var sw = new StringWriter();
        var writer = XmlWriter.Create(sw);
        var dest = new XmlWriterDestination(writer) { CloseAfterUse = true };
        Transformer().CallTemplate(null, dest);
        Assert.Equal(WriteState.Closed, writer.WriteState);
        var doc = Parse(sw.ToString());
        CheckOut(doc.DocumentElement!);
    }

    [Fact]
    public void XmlWriterDestinationsReportWriterErrors()
    {
        var sb = new StringBuilder();
        using var writer = XmlWriter.Create(sb, new XmlWriterSettings { ConformanceLevel = ConformanceLevel.Document });
        var e = Assert.Throws<SaxonApiException>(() =>
        {
            var t = _proc.NewXsltCompiler().Compile(new StringReader(
                "<xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>" +
                "<xsl:template name='xsl:initial-template'><a/><b/></xsl:template></xsl:stylesheet>")).Load30();
            t.CallTemplate(null, new XmlWriterDestination(writer));
        });
        Assert.Equal("SXCH0003", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void DomDestinationsMakeADocument()
    {
        var dest = new DomDestination();
        Transformer().CallTemplate(null, dest);
        CheckOut(dest.XmlDocument.DocumentElement!);
    }

    [Fact]
    public void DomDestinationsAppendToANode()
    {
        var doc = Parse("<host><first/></host>");
        var dest = new DomDestination(doc.DocumentElement!);
        Transformer().CallTemplate(null, dest);
        Assert.Same(doc, dest.XmlDocument);
        Assert.Equal(2, doc.DocumentElement!.ChildNodes.Count);
        CheckOut((XmlElement)doc.DocumentElement.ChildNodes[1]!);

        var fragment = doc.CreateDocumentFragment();
        Transformer().CallTemplate(null, new DomDestination(fragment));
        CheckOut((XmlElement)fragment.FirstChild!);
    }

    [Fact]
    public void LinqDestinationsMakeAnXDocument()
    {
        var dest = new LinqDestination();
        Transformer().CallTemplate(null, dest);
        var root = dest.XDocument.Root!;
        XNamespace d = "http://example.com/d";
        XNamespace p = "http://example.com/p";
        Assert.Equal(d + "out", root.Name);
        Assert.Equal("2", (string?)root.Attribute(p + "b"));
        Assert.Equal("text & more", root.Element(p + "inner")!.Value);

        var existing = new XDocument();
        var dest2 = new LinqDestination(existing);
        Transformer().CallTemplate(null, dest2);
        Assert.Same(existing, dest2.XDocument);
        Assert.Equal(d + "out", existing.Root!.Name);
    }

    [Fact]
    public void DocumentBuildersReadDomNodes()
    {
        var doc = Parse("<r xmlns:p='http://example.com/p'><p:e a='1'>x</p:e></r>");
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/dom.xml");
        var node = builder.Build(doc);
        Assert.Equal(XdmNodeKind.Document, node.NodeKind);
        Assert.Equal("http://example.com/dom.xml", node.BaseUri!.ToString());
        var xpath = _proc.NewXPathCompiler();
        xpath.DeclareNamespace("p", "http://example.com/p");
        Assert.Equal("1", xpath.EvaluateSingle("string(/r/p:e/@a)", node)!.ToString());

        // An element becomes the only child of a new document
        var fromElement = _proc.NewDocumentBuilder().Build(doc.DocumentElement!.FirstChild!);
        Assert.Equal("x", xpath.EvaluateSingle("string(/p:e)", fromElement)!.ToString());

        // A copy: later changes don't show
        doc.DocumentElement.SetAttribute("late", "y");
        Assert.Equal("", xpath.EvaluateSingle("string(/r/@late)", node)!.ToString());
    }

    [Fact]
    public void DocumentBuildersReadLinqContainers()
    {
        var xdoc = XDocument.Parse("<r><e a='1'>x</e></r>");
        var xpath = _proc.NewXPathCompiler();
        var node = _proc.NewDocumentBuilder().Build(xdoc);
        Assert.Equal("1", xpath.EvaluateSingle("string(/r/e/@a)", node)!.ToString());
        var fromElement = _proc.NewDocumentBuilder().Build(xdoc.Root!.Element("e")!);
        Assert.Equal("x", xpath.EvaluateSingle("string(/e)", fromElement)!.ToString());
    }

    [Fact]
    public void NodesWriteToXmlWriters()
    {
        var doc = _proc.NewDocumentBuilder().Build(new StringReader(
            "<r xmlns='http://example.com/d' xmlns:p='http://example.com/p'><p:e a='1'>x<!--c--></p:e></r>"));
        var sb = new StringBuilder();
        using (var writer = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            doc.WriteTo(writer);
        }
        var copy = Parse(sb.ToString());
        Assert.Equal("http://example.com/d", copy.DocumentElement!.NamespaceURI);
        var e = (XmlElement)copy.DocumentElement.FirstChild!;
        Assert.Equal("http://example.com/p", e.NamespaceURI);
        Assert.Equal("1", e.GetAttribute("a"));

        // An element on its own keeps the namespaces in scope
        var element = _proc.NewXPathCompiler().Also(x => x.DeclareNamespace("p", "http://example.com/p"))
            .EvaluateSingle("//p:e", doc);
        var sb2 = new StringBuilder();
        using (var writer = XmlWriter.Create(sb2, new XmlWriterSettings { OmitXmlDeclaration = true, ConformanceLevel = ConformanceLevel.Fragment }))
        {
            ((XdmNode)element!).WriteTo(writer);
        }
        var frag = Parse(sb2.ToString());
        Assert.Equal("http://example.com/p", frag.DocumentElement!.NamespaceURI);
        Assert.Equal("x", frag.DocumentElement.InnerText);
    }
}
