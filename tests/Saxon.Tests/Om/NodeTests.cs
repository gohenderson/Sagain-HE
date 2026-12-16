// New in the port: tests of the node model in net.sf.saxon.om (axes, node tests, NodeInfo
// defaults, Navigator) where the port fixes a Java bug or has a .NET shape of its own.
// NodeReferenceTests checks the behaviour against the Java itself.

using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tests.Om;

public class NodeTests
{
    private readonly Configuration _config = new();

    private static readonly NamespaceUri U1 = NamespaceUri.Of("urn:u1");

    private TestNode Doc(string xml) => TestNode.Parse(xml, _config);

    private static INodeInfo FirstChild(TestNode node) => (INodeInfo)node.IterateChildAxis(null).Next()!;

    // Java bug not kept: NamedXNodeType.explainMismatch casts the item to a node and throws
    // ClassCastException, so a query passing a string where element(a) is required crashes
    // instead of raising XPTY0004 (SAXON-BUGS.md).
    [Fact]
    public void ANamedNodeTestExplainsWhyAStringDoesNotMatch()
    {
        var test = new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config);

        var explanation = test.ExplainMismatch(new StringValue("s"));

        Assert.NotNull(explanation);
        Assert.StartsWith("The supplied value is", explanation, StringComparison.Ordinal);
    }

    // Java bug not kept: DocumentNodeType.explainMismatch has the same cast (SAXON-BUGS.md).
    [Fact]
    public void ADocumentNodeTestExplainsWhyAStringDoesNotMatch()
    {
        var test = new DocumentNodeType(new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config));

        var explanation = test.ExplainMismatch(new StringValue("s"));

        Assert.NotNull(explanation);
        Assert.StartsWith("The supplied value is", explanation, StringComparison.Ordinal);
    }

    // Java bug not kept: the Java's path for a default namespace node misses a parenthesis:
    // "/a/namespace::*[not(local-name()]" (SAXON-BUGS.md).
    [Fact]
    public void ThePathOfADefaultNamespaceNodeIsAValidXPath()
    {
        var a = FirstChild(Doc("<a xmlns='urn:d'/>"));
        using var namespaces = a.IterateNamespaceAxis(null);
        INodeInfo? ns;
        string? path = null;
        while ((ns = (INodeInfo?)namespaces.Next()) is not null)
        {
            if (ns.LocalPart.Length == 0)
            {
                path = Navigator.GetPath(ns);
            }
        }

        Assert.Equal("/a/namespace::*[not(local-name())]", path);
    }

    // Java bug not kept: the Java's PortableNamedXNodeType gives "NA" (attribute) for a
    // processing instruction or namespace test (SAXON-BUGS.md).
    [Theory]
    [InlineData(SaxonType.Element, "NE")]
    [InlineData(SaxonType.Attribute, "NA")]
    [InlineData(SaxonType.ProcessingInstruction, "NP")]
    [InlineData(SaxonType.Namespace, "NN")]
    public void APortableNodeTestHasTheAlphaCodeOfItsNodeKind(short kind, string code)
    {
        var test = new PortableNamedXNodeType(kind, new StructuredQName("", NamespaceUri.Null, "a"));

        Assert.Equal(code, test.BasicAlphaCode);
    }

    [Fact]
    public void ABuiltInAtomicTypeHasItsOwnEQName()
    {
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}integer", ((ISchemaType)BuiltInAtomicType.Integer).EQName);
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}string", ((ISchemaType)BuiltInAtomicType.String).EQName);
    }

    [Fact]
    public void ANodeIsDepictedByItsKindInAnErrorMessage()
    {
        var a = FirstChild(Doc("<a x='1'>some text<!--c--><?pi d?></a>"));
        var children = a.Children().ToList();

        Assert.Equal("<a>", Err.Depict(a));
        Assert.Equal("@x=\"1\"", Err.Depict(a.IterateAttributeAxis(null).Next()));
        Assert.Equal("text{some text}", Err.Depict(children[0]));
        Assert.Equal("<!--...-->", Err.Depict(children[1]));
        Assert.Equal("<?pi...?>", Err.Depict(children[2]));
    }

    [Fact]
    public void AnAxisNameGivesItsNumberAndBack()
    {
        // preceding-or-ancestor is internal: as in the Java, it has a name but can't be looked up.
        for (var axis = 0; axis < AxisInfo.PrecedingOrAncestor; axis++)
        {
            Assert.Equal(axis, AxisInfo.GetAxisNumber(AxisInfo.AxisName[axis]));
        }
        var e = Assert.Throws<XPathException>(() => AxisInfo.GetAxisNumber("sideways"));
        Assert.Equal("Unknown axis name: sideways", e.Message);
    }

    // Departs from the Java: a union of QName tests keeps its tests in the order given (the Java
    // uses a HashSet), so its string form is the same on every run (ARCHITECTURE.md).
    [Fact]
    public void AUnionOfQNameTestsKeepsItsOrder()
    {
        var union = new UnionQNameTest(new LocalQNameTest("b"), new NamespaceQNameTest(U1), new LocalQNameTest("a"));

        Assert.Equal(3, union.Tests.Count);
        Assert.IsType<LocalQNameTest>(union.Tests.First());
        Assert.True(union.Matches(new StructuredQName("", NamespaceUri.Null, "a")));
        Assert.True(union.Matches(new StructuredQName("p", U1, "z")));
        Assert.False(union.Matches(new StructuredQName("", NamespaceUri.Null, "c")));
    }

    [Fact]
    public void ATreeKnowsItsRootAndDocumentNumber()
    {
        var doc = Doc("<a/>");
        var other = Doc("<b/>");

        Assert.Same(doc, doc.TreeInfo.RootNode);
        Assert.NotEqual(doc.TreeInfo.DocumentNumber, other.TreeInfo.DocumentNumber);
        Assert.Same(_config, FirstChild(doc).Configuration);
    }
}
