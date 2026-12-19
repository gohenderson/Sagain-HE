// New in the port: tests of the tiny tree and its XmlReader loader beyond what the Java
// reference (TinyTreeReferenceTests) covers: the DTD and external entities, security, errors,
// line numbers, the condensed builder and the builder monitor.

using System.Text;
using System.Xml;
using Sagain.Event;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Type;

namespace Sagain.Tests.Tree;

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
    public void ExternalEntitiesInFilesAreRead()
    {
        // as Saxon's Java reads them (SECURITY.md)
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "e.xml"), "<?xml version='1.0' encoding='UTF-8'?><b>entity</b>");
            var uri = new Uri(Path.Combine(dir, "d.xml")).AbsoluteUri;
            var doc = Parse("<!DOCTYPE r [<!ENTITY x SYSTEM \"e.xml\">]><r>&x;</r>", uri);
            var b = FirstElement(FirstElement(doc));
            Assert.Equal("entity", b.StringValue);
            // a node from the entity has the entity's URI, as with SAX
            Assert.Equal(new Uri(Path.Combine(dir, "e.xml")).AbsoluteUri, b.BaseUri);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void JavaStyleFileUrisAreBases()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "e.txt"), "entity");
            var uri = "file:" + Path.Combine(dir, "d.xml").Replace('\\', '/');
            if (!uri.StartsWith("file:/", StringComparison.Ordinal))
            {
                uri = "file:/" + uri.Substring(5); // a Windows path
            }
            Assert.Equal("entity", Parse("<!DOCTYPE r [<!ENTITY x SYSTEM \"e.txt\">]><r>&x;</r>", uri).StringValue);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void NetworkEntitiesAreNotFetched()
    {
        // only file: URIs, unless the application's resource resolver reads others
        var e = Assert.Throws<XPathException>(() =>
            Parse("<!DOCTYPE r [<!ENTITY x SYSTEM \"http://example.invalid/e.xml\">]><r>&x;</r>"));
        Assert.True(e.HasErrorCode("SXXP0003"));
        e = Assert.Throws<XPathException>(() => Parse("<!DOCTYPE r SYSTEM \"http://example.invalid/r.dtd\"><r/>"));
        Assert.True(e.HasErrorCode("SXXP0003"));
    }

    [Fact]
    public void TheResourceResolverIsAskedForEntities()
    {
        var resolver = new RecordingResolver("<!ENTITY y 'from the DTD'>");
        var config = new Configuration { ResourceResolver = resolver };
        var doc = config.BuildDocumentTree(
            new StringReader("<!DOCTYPE r SYSTEM \"http://example.com/r.dtd\"><r>&y;</r>"), "http://example.com/d.xml").RootNode;
        Assert.Equal("from the DTD", doc.StringValue);
        var request = Assert.Single(resolver.Requests);
        Assert.Equal("http://example.com/r.dtd", request.Uri);
        Assert.Equal(Lib.ResourceRequest.ExternalEntityNature, request.Nature);
    }

    [Fact]
    public void AResourceResolverCanRefuseEntities()
    {
        var config = new Configuration { ResourceResolver = new RefusingResolver() };
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "e.txt"), "SECRET");
            var uri = new Uri(Path.Combine(dir, "d.xml")).AbsoluteUri;
            var e = Assert.Throws<XPathException>(() => config.BuildDocumentTree(
                new StringReader("<!DOCTYPE r [<!ENTITY x SYSTEM \"e.txt\">]><r>&x;</r>"), uri));
            Assert.True(e.HasErrorCode("SXXP0003"));
            Assert.Contains("refused", e.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed class RecordingResolver(string text) : Lib.IResourceResolver
    {
        public List<Lib.ResourceRequest> Requests { get; } = [];

        public Lib.Source? Resolve(Lib.ResourceRequest request)
        {
            Requests.Add(request);
            return new Lib.StreamSource(new StringReader(text), request.Uri);
        }
    }

    private sealed class RefusingResolver : Lib.IResourceResolver
    {
        public Lib.Source? Resolve(Lib.ResourceRequest request) =>
            throw new XPathException("refused: " + request.Uri);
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
    public void DtdDeclaredIdsAreSeen()
    {
        // declared with its element (the reader reports the type) and without (DtdAttributeList)
        var doc = Parse("<!DOCTYPE r [<!ELEMENT r ANY><!ELEMENT d EMPTY><!ATTLIST d id ID #IMPLIED ref IDREF #IMPLIED>" +
            "<!ATTLIST e id ID #IMPLIED refs IDREFS #IMPLIED>]><r><d id='k1' ref='k2'/><e id='k2' refs='k1 k2'/><e xml:id='k3'/></r>");
        Assert.Equal("d", doc.TreeInfo.SelectId("k1", false)!.LocalPart);
        Assert.Equal("e", doc.TreeInfo.SelectId("k2", false)!.LocalPart);
        Assert.NotNull(doc.TreeInfo.SelectId("k3", false));
        var d = FirstElement(FirstElement(doc));
        Assert.True(Attribute(d, "ref").IsIdref);
        Assert.False(Attribute(d, "ref").IsId);
        var e = (INodeInfo)d.IterateFollowingSiblingAxis(Type.GNode.NodeKindType.Element).Next()!;
        Assert.True(Attribute(e, "refs").IsIdref);
        // untyped: the types are only kept with RetainDtdAttributeTypes
        Assert.Same(BuiltInAtomicType.UntypedAtomic, Attribute(e, "id").SchemaType);
    }

    [Fact]
    public void AnExternalDtdDeclaresIds()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "r.dtd"), "<!-- ids --><!ATTLIST e id ID #IMPLIED>");
            var uri = new Uri(Path.Combine(dir, "d.xml")).AbsoluteUri;
            var doc = Parse("<!DOCTYPE r SYSTEM 'r.dtd'><r><e id='k1'/></r>", uri);
            Assert.NotNull(doc.TreeInfo.SelectId("k1", false));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void DtdAttributeTypesCanBeKept()
    {
        var config = new Configuration();
        config.SetConfigurationProperty(Lib.Feature.RetainDtdAttributeTypes, true);
        const string Xml = "<!DOCTYPE r [<!NOTATION gif SYSTEM 'image/gif'><!ELEMENT r ANY>" +
            "<!ATTLIST r i ID #IMPLIED r1 IDREFS #IMPLIED r2 IDREFS #IMPLIED n NMTOKEN #IMPLIED e (x|y) #IMPLIED f NOTATION (gif) #IMPLIED c CDATA #IMPLIED>" +
            "<!ATTLIST s r3 IDREFS #IMPLIED t NMTOKENS #IMPLIED>]>" +
            "<r i='a' r1='a' r2='a b' n='n' e='x' f='gif' c='c'><s r3='a' t='t'/></r>";
        var r = FirstElement(config.BuildDocumentTree(new StringReader(Xml), null).RootNode);
        Assert.Same(BuiltInAtomicType.Id, Attribute(r, "i").SchemaType);
        // the reader says IDREF for IDREFS; the DTD's text says which
        Assert.Same(BuiltInListType.Idrefs, Attribute(r, "r1").SchemaType);
        Assert.Same(BuiltInListType.Idrefs, Attribute(r, "r2").SchemaType);
        Assert.Same(BuiltInAtomicType.Nmtoken, Attribute(r, "n").SchemaType);
        Assert.Same(BuiltInAtomicType.Nmtoken, Attribute(r, "e").SchemaType);
        // the Java throws for a NOTATION attribute (SAXON-BUGS.md)
        Assert.Same(BuiltInAtomicType.UntypedAtomic, Attribute(r, "f").SchemaType);
        Assert.Same(BuiltInAtomicType.UntypedAtomic, Attribute(r, "c").SchemaType);
        var s = FirstElement(r);
        Assert.Same(BuiltInListType.Idrefs, Attribute(s, "r3").SchemaType);
        Assert.Same(BuiltInListType.Nmtokens, Attribute(s, "t").SchemaType);
    }

    private static INodeInfo Attribute(INodeInfo element, string name)
    {
        var atts = element.IterateAttributeAxis(null);
        for (var a = atts.Next(); a is not null; a = atts.Next())
        {
            if (((INodeInfo)a).LocalPart == name)
            {
                return (INodeInfo)a;
            }
        }
        throw new InvalidOperationException("no attribute " + name);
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
            NamespaceMap.Empty, Sagain.Expr.Parser.Loc.None, 0);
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
        a.Copy(builder, CopyOptions.AllNamespaces, Sagain.Expr.Parser.Loc.None);
        builder.EndDocument();
        builder.Close();
        var copy = FirstElement(builder.CurrentRoot!);
        Assert.Equal("p:a", copy.DisplayName);
        Assert.Equal("urn:p", copy.Uri);
        Assert.Equal("1", copy.GetAttributeValue(NamespaceUri.Null, "q"));
        Assert.Equal("t", copy.StringValue);
    }
}
