// New in the port: tests of DocumentBuilder.Wrap over System.Xml DOM and LINQ to XML documents
// and of XdmNode's GetUnderlyingXmlNode and GetUnderlyingXNode, shaped as in SaxonCS's published
// API (ARCHITECTURE.md, "Saxon.Api"). Each query is checked against the same document built as
// a tree of the port's own, so the wrappers must give the same answers.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Xml;
using System.Xml.Linq;
using Saxon.Api;

namespace Saxon.Tests.Api;

public class SaxonCsWrapTests
{
    private const string Xml =
        "<?xml version='1.0'?><!DOCTYPE r><!--before--><r xmlns='http://example.com/d' xmlns:p='http://example.com/p' a='1' p:b='2'>" +
        "<p:e xml:id='first'>one<![CDATA[ & two]]><!--c--><?pi data?></p:e>" +
        "<f xmlns=''>three<g/>four</f><e2 xml:base='http://example.com/sub/'><h/></e2></r><?after?>";

    private static readonly string[] Queries =
    [
        "count(//node())",
        "string-join(//node()!local-name(), ',')",
        "string-join(//text(), '|')",
        "string(/)",
        "string-join(//*!namespace-uri(), ',')",
        "string-join(//*!name(), ',')",
        "string-join(//@*!name(), ',')",
        "string-join(//@*!string(), ',')",
        "string-join(for $e in //* return string-join(in-scope-prefixes($e) => sort(), ' '), ',')",
        "string-join(//*:e/following::node()!local-name(), ',')",
        "string-join(//*:g/preceding::node()!local-name(), ',')",
        "string-join(//*:g/preceding-sibling::node()!string(), ',')",
        "string-join(//*:g/following-sibling::node()!string(), ',')",
        "string-join(reverse(/*/node())!local-name(), ',')",
        "string-join((//node() | //@*) ! (count(ancestor::node())), ',')",
        "string(id('first')/text()[1])",
        "string-join(//*!base-uri(), ',')",
        "count(//*:e/text())",
        "//*:e/text() is //*:e/node()[1]",
        "deep-equal(/, /)",
        "string-join(/node()!local-name(), ',')",
        "exists(//*:f/@*)",
        "string-join(//comment(), ',')",
        "string(//processing-instruction('pi'))",
        "count(//*:r/descendant-or-self::*) + count(//*:r/ancestor-or-self::node())",
    ];

    private readonly Processor _proc = new(false);

    private XdmNode Native()
    {
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/doc.xml");
        return builder.Build(new StringReader(Xml));
    }

    private static XmlDocument Dom(bool preserveWhitespace = false)
    {
        var doc = new XmlDocument { XmlResolver = null, PreserveWhitespace = preserveWhitespace };
        using var reader = XmlReader.Create(new StringReader(Xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null });
        doc.Load(reader);
        return doc;
    }

    private void CheckSame(XdmNode wrapped)
    {
        var native = Native();
        var xpath = _proc.NewXPathCompiler();
        foreach (var q in Queries)
        {
            Assert.True(xpath.EvaluateSingle(q, native)!.ToString() == xpath.EvaluateSingle(q, wrapped)!.ToString(),
                q + ": " + xpath.EvaluateSingle(q, native) + " but " + xpath.EvaluateSingle(q, wrapped));
        }
        // Serialized the same way
        Assert.Equal(native.ToString(), wrapped.ToString());
        // Transformed the same way
        var t = _proc.NewXsltCompiler().Compile(new StringReader(
            "<xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>" +
            "<xsl:mode on-no-match='shallow-copy'/><xsl:template match='text()'>[<xsl:value-of select='.'/>]</xsl:template>" +
            "</xsl:stylesheet>")).Load30();
        Assert.Equal(t.ApplyTemplates(native).ToString(), t.ApplyTemplates(wrapped).ToString());
    }

    [Fact]
    public void WrappedDomDocumentsAnswerAsTreesDo()
    {
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/doc.xml");
        CheckSame(builder.Wrap(Dom()));
    }

    [Fact]
    public void WhitespaceOutsideTheDomDocumentElementIsPassedOver()
    {
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/doc.xml");
        var doc = Dom(preserveWhitespace: true);
        doc.InsertAfter(doc.CreateWhitespace("\n"), doc.DocumentElement);
        var node = builder.Wrap(doc);
        Assert.Equal("3", _proc.NewXPathCompiler().EvaluateSingle("count(/node())", node)!.ToString());
        Assert.Equal("false", _proc.NewXPathCompiler().EvaluateSingle("exists(/text())", node)!.ToString());
    }

    [Fact]
    public void WrappedLinqDocumentsAnswerAsTreesDo()
    {
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/doc.xml");
        var xdoc = XDocument.Parse(Xml.Replace("<?xml version='1.0'?>", ""), LoadOptions.PreserveWhitespace);
        // LINQ to XML keeps a CDATA section as its own text node, next to the text before it
        CheckSame(builder.Wrap(xdoc));
    }

    [Fact]
    public void WrappedDomsAreLive()
    {
        var doc = Dom();
        var node = _proc.NewDocumentBuilder().Wrap(doc);
        var xpath = _proc.NewXPathCompiler();
        Assert.Equal("1", xpath.EvaluateSingle("string(/*/@a)", node)!.ToString());
        doc.DocumentElement!.SetAttribute("a", "changed");
        Assert.Equal("changed", xpath.EvaluateSingle("string(/*/@a)", node)!.ToString());
    }

    [Fact]
    public void UnderlyingNodesAreGiven()
    {
        var doc = Dom();
        var builder = _proc.NewDocumentBuilder();
        var node = builder.Wrap(doc);
        Assert.Same(doc, node.GetUnderlyingXmlNode());
        var xpath = _proc.NewXPathCompiler();
        var e = (XdmNode)xpath.EvaluateSingle("/*/*[1]", node)!;
        Assert.Same(doc.DocumentElement!.FirstChild, e.GetUnderlyingXmlNode());
#pragma warning disable CS0618 // the obsolete name
        Assert.Same(doc.DocumentElement.FirstChild, e.getUnderlyingXmlNode());
#pragma warning restore CS0618
        Assert.Null(e.GetUnderlyingXNode());
        Assert.Null(Native().GetUnderlyingXmlNode());

        // A node of the document, wrapped later, is the same node
        var again = builder.Wrap(node, doc.DocumentElement.FirstChild!);
        Assert.True(e.Equals(again));
        Assert.Throws<ArgumentException>(() => builder.Wrap(Native(), doc.DocumentElement));

        var xdoc = XDocument.Parse("<r><e/></r>");
        var xnode = builder.Wrap(xdoc);
        Assert.Same(xdoc, xnode.GetUnderlyingXNode());
        var xe = (XdmNode)xpath.EvaluateSingle("/r/e", xnode)!;
        Assert.Same(xdoc.Root!.Element("e"), xe.GetUnderlyingXNode());
        Assert.True(xe.Equals(builder.Wrap(xnode, xdoc.Root.Element("e")!)));
        Assert.Null(xe.GetUnderlyingXmlNode());
        Assert.Throws<ArgumentException>(() => builder.Wrap(xnode, XDocument.Parse("<x/>").Root!));

        // Wrap(object) takes either
        Assert.Same(doc, builder.Wrap((object)doc).GetUnderlyingXmlNode());
        Assert.Same(xdoc, builder.Wrap((object)xdoc).GetUnderlyingXNode());
    }

    [Fact]
    public void UnparsedEntitiesOfDomsAreNamed()
    {
        // The Java gives a null name for each (SAXON-BUGS.md)
        const string xml = "<!DOCTYPE r [<!NOTATION gif SYSTEM 'image/gif'><!ENTITY pic SYSTEM 'pic.gif' NDATA gif>]><r/>";
        var doc = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null }))
        {
            doc.Load(reader);
        }
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("http://example.com/doc.xml");
        var node = builder.Wrap(doc);
        var tree = node.Implementation.TreeInfo;
        Assert.Equal(["pic"], tree.GetUnparsedEntityNames());
        Assert.Equal(["http://example.com/pic.gif", ""], tree.GetUnparsedEntity("pic")!);
        Assert.Null(tree.GetUnparsedEntity("none"));
    }
    [Fact]
    public void LinqNamesNeedNoDeclarations()
    {
        XNamespace d = "http://example.com/d";
        XNamespace p = "http://example.com/p";
        var xdoc = new XDocument(new XElement(d + "r", new XAttribute(p + "a", "1"), new XElement(d + "e", "text")));
        var node = _proc.NewDocumentBuilder().Wrap(xdoc);
        var xpath = _proc.NewXPathCompiler();
        xpath.DeclareNamespace("d", "http://example.com/d");
        xpath.DeclareNamespace("p", "http://example.com/p");
        Assert.Equal("1", xpath.EvaluateSingle("string(/d:r/@p:a)", node)!.ToString());
        Assert.Equal("text", xpath.EvaluateSingle("string(/d:r/d:e)", node)!.ToString());
        // The copy declares the namespaces it needs
        var copy = _proc.NewDocumentBuilder().Build(new StringReader(node.ToString()));
        Assert.Equal("1", xpath.EvaluateSingle("string(/d:r/@p:a)", copy)!.ToString());
    }
}
