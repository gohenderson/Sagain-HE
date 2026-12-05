// New in the port: tests of the tiny tree and its XmlReader loader beyond what the Java
// reference (TinyTreeReferenceTests) covers: what an XmlReader can't report, security, errors,
// line numbers, the condensed builder and the builder monitor.

using System.Text;
using System.Xml;
using Saxon.Event;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree.Tiny;
using Saxon.Type;

namespace Saxon.Tests.Tree;

public class TinyTreeTests
{
    private readonly Configuration _config = new();

    private INodeInfo Parse(string xml, string? systemId = null) =>
        _config.BuildDocumentTree(new StringReader(xml), systemId).RootNode;

    private static INodeInfo FirstElement(INodeInfo node) =>
        (INodeInfo)node.IterateChildAxis(Type.GNode.NodeKindType.Element).Next()!;

    [Fact]
    public void BuildsADocument()
    {
        var doc = Parse("<a x='1'>t<b/></a>", "http://example.com/a.xml");
        Assert.IsType<TinyDocumentImpl>(doc);
        Assert.Equal("http://example.com/a.xml", doc.SystemId);
        var a = FirstElement(doc);
        Assert.Equal("a", a.LocalPart);
        Assert.Equal("1", a.GetAttributeValue(NamespaceUri.Null, "x"));
        Assert.Equal("t", a.StringValue);
    }

    [Fact]
    public void ReadsBytesInTheirDeclaredEncoding()
    {
        var bytes = Encoding.GetEncoding(28591).GetBytes("<?xml version='1.0' encoding='ISO-8859-1'?><a>café</a>");
        var doc = _config.BuildDocumentTree(new MemoryStream(bytes), null).RootNode;
        Assert.Equal("café", doc.StringValue);
    }

    [Fact]
    public void ABadDocumentIsSxxp0003()
    {
        var e = Assert.Throws<XPathException>(() => Parse("<a><b></a>"));
        Assert.True(e.HasErrorCode("SXXP0003"));
    }

    [Fact]
    public void AnInvalidProcessingInstructionNameIsAnError()
    {
        Assert.Throws<XPathException>(() => Parse("<a><?p:q data?></a>"));
    }

    [Fact]
    public void ExternalEntitiesAreNotFetched()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "SECRET");
            var uri = new Uri(path).AbsoluteUri;
            var xml = $"<!DOCTYPE r [<!ENTITY x SYSTEM \"{uri}\">]><r>&x;</r>";
            string? value = null;
            try
            {
                value = Parse(xml).StringValue;
            }
            catch (XPathException)
            {
                // refusing the document is also safe
            }
            Assert.DoesNotContain("SECRET", value ?? "", StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EntityExpansionIsCapped()
    {
        var dtd = new StringBuilder("<!DOCTYPE r [<!ENTITY e0 'aaaaaaaaaa'>");
        for (var i = 1; i <= 8; i++)
        {
            dtd.Append("<!ENTITY e").Append(i).Append(" '").Append(string.Concat(Enumerable.Repeat("&e" + (i - 1) + ";", 10))).Append("'>");
        }
        dtd.Append("]><r>&e8;</r>"); // a thousand million characters
        var e = Assert.Throws<XPathException>(() => Parse(dtd.ToString()));
        Assert.True(e.HasErrorCode("SXXP0003"));
    }

    [Fact]
    public void DtdAttributeTypesAreNotSeen()
    {
        // Saxon's Java marks an attribute declared as ID in the DTD; an XmlReader doesn't say,
        // so the port only finds IDs given by xml:id (ARCHITECTURE.md).
        var doc = Parse("<!DOCTYPE r [<!ATTLIST e id ID #IMPLIED>]><r><e id='k1'/><e xml:id='k2'/></r>");
        Assert.Null(doc.TreeInfo.SelectId("k1", false));
        Assert.NotNull(doc.TreeInfo.SelectId("k2", false));
    }

    [Fact]
    public void DefaultedAttributesFollowTheSettings()
    {
        const string xml = "<!DOCTYPE r [<!ATTLIST r d CDATA 'dv'>]><r/>";
        var tree = (TinyTree)Parse(xml).TreeInfo;
        Assert.Equal(1, tree.NumberOfAttributes);
        Assert.False(tree.IsDefaultedAttribute(0));

        _config.MarkDefaultedAttributes = true;
        tree = (TinyTree)Parse(xml).TreeInfo;
        Assert.True(tree.IsDefaultedAttribute(0));

        _config.ExpandAttributeDefaults = false;
        tree = (TinyTree)Parse(xml).TreeInfo;
        Assert.Equal(0, tree.NumberOfAttributes);
    }

    [Fact]
    public void EntityBoundariesAreMarkedWhenTheReaderReportsThem()
    {
        const string xml = "<!DOCTYPE r [<!ENTITY e '<b>x</b>'>]><r><a/>&e;</r>";
#pragma warning disable CA3075, CA5366 // a reader that reports entity references, with no resolver
        using var reader = new XmlTextReader(new StringReader(xml))
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            EntityHandling = EntityHandling.ExpandCharEntities,
            Normalization = true,
        };
#pragma warning restore CA3075, CA5366
        var tree = (TinyTree)_config.BuildDocumentTree(reader, null);
        var r = FirstElement(tree.RootNode);
        var kids = r.IterateChildAxis(null).AsEnumerable().Cast<TinyNodeImpl>().ToList();
        Assert.Equal(new[] { "a", "b" }, kids.Select(k => k.LocalPart));
        Assert.True(tree.IsTopWithinEntity(((TinyNodeImpl)r).NodeNumber));
        Assert.False(tree.IsTopWithinEntity(kids[0].NodeNumber));
        Assert.True(tree.IsTopWithinEntity(kids[1].NodeNumber));
    }

    [Fact]
    public void LineNumbersAreKeptWhenAskedFor()
    {
        _config.LineNumbering = true;
        var doc = Parse("<a>\n  <b/>\n</a>");
        var b = FirstElement(FirstElement(doc));
        Assert.Equal(2, b.LineNumber);
        Assert.Equal(4, b.ColumnNumber);
    }

    [Fact]
    public void TheCondensedBuilderSharesAttributeValues()
    {
        var builder = new TinyBuilderCondensed(_config.MakePipelineConfiguration());
        using (var reader = XmlReader.Create(new StringReader("<r><e v='same'/><e v='same'/></r>")))
        {
            XmlReaderSender.Send(reader, builder, null);
        }
        var tree = builder.Tree!;
        Assert.Same(tree.AttributeValueArray[0], tree.AttributeValueArray[1]);
    }

    [Fact]
    public void TheMonitorRemembersTheNextNode()
    {
        var builder = new TinyBuilder(_config.MakePipelineConfiguration());
        var monitor = builder.GetBuilderMonitor();
        monitor.Open();
        monitor.StartDocument(0);
        monitor.MarkNextNode(SaxonType.Element);
        monitor.StartElement(new NoNamespaceName("e"), Untyped.Instance, EmptyAttributeMap.Instance,
            NamespaceMap.Empty, Saxon.Expr.Parser.Loc.None, 0);
        monitor.EndElement();
        monitor.EndDocument();
        monitor.Close();
        Assert.Equal("e", monitor.MarkedNode!.LocalPart);
    }

    [Fact]
    public void ACopyOfAnElementCarriesItsNamespaces()
    {
        var doc = Parse("<p:r xmlns:p='urn:p'><p:a q='1'>t</p:a></p:r>");
        var a = FirstElement(FirstElement(doc));
        var builder = new TinyBuilder(_config.MakePipelineConfiguration());
        builder.Open();
        builder.StartDocument(0);
        a.Copy(builder, CopyOptions.AllNamespaces, Saxon.Expr.Parser.Loc.None);
        builder.EndDocument();
        builder.Close();
        var copy = FirstElement(builder.CurrentRoot!);
        Assert.Equal("p:a", copy.DisplayName);
        Assert.Equal("urn:p", copy.Uri);
        Assert.Equal("1", copy.GetAttributeValue(NamespaceUri.Null, "q"));
        Assert.Equal("t", copy.StringValue);
    }
}
