// New in the port: tests of jnode() (AnyJNodeType) in the type hierarchy. JNodes themselves
// aren't ported, but the child axis from a gnode() can reach one, so jnode() is a member of the
// choice type such a step delivers. Each expected result was checked against the Java (Saxon-HE
// 13.1's AnyJNodeType, Subsumption, UType and ChoiceItemType).

using Sagain.Ma.JNode;
using Sagain.Om;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tests.Ma;

public class JNodeTypeTests
{
    private static readonly TypeHierarchy Th = new Configuration().TypeHierarchy;

    [Fact]
    public void JNodeTypeIsDescribedAsTheJavaDescribesIt()
    {
        var j = AnyJNodeType.Instance;
        Assert.Equal("jnode()", j.ToString());
        Assert.Equal(Genre.JNode, j.Genre);
        Assert.Equal(UType.JNode, j.UType);
        Assert.Equal(SaxonType.JNode, j.PrimitiveType);
        Assert.Same(j, j.PrimitiveItemType);
        Assert.Equal("J", j.BasicAlphaCode);
        Assert.Equal(-0.5, j.DefaultPriority);
        Assert.True(j.IsNillable);
        Assert.Same(ErrorType.Instance, j.AsXNodeTest(new Configuration()));
        Assert.False(j.Matches(new Sagain.Value.StringValue("s")));
        Assert.Same(j, UType.JNode.ToItemType());
    }

    [Fact]
    public void JNodeTypeRelatesToOtherTypesAsInTheJava()
    {
        var j = AnyJNodeType.Instance;
        Assert.Equal(Affinity.SubsumedBy, Th.Relationship(j, AnyGNodeType.Instance));
        Assert.Equal(Affinity.SubsumedBy, Th.Relationship(j, AnyItemType.Instance));
        Assert.Equal(Affinity.Disjoint, Th.Relationship(j, AnyXNodeType.Instance));
        Assert.Equal(Affinity.Disjoint, Th.Relationship(j, NodeKindType.Element));
        Assert.Equal(Affinity.SameType, Th.Relationship(j, j));
        Assert.Equal(Affinity.Disjoint, Th.Relationship(AnyXNodeType.Instance, j));
        Assert.Equal(Affinity.Subsumes, Th.Relationship(AnyGNodeType.Instance, j));
    }

    [Fact]
    public void TheChildAxisFromAnyNodeDeliversNodesOnly()
    {
        // The Java: (element()|comment()|jnode()|processing-instruction()|text()), which gnode()
        // subsumes, so (child::node() union ...) needs no run-time check of its operand.
        var child = AxisInfo.GetTargetUType(UType.GNode, AxisInfo.Child).ToItemType();
        var choice = Assert.IsType<ChoiceItemType>(child);
        Assert.Contains(AnyJNodeType.Instance, choice.MemberTypes);
        Assert.DoesNotContain(AnyItemType.Instance, choice.MemberTypes);
        Assert.Equal(Affinity.SubsumedBy, Th.Relationship(child, AnyGNodeType.Instance));
        Assert.Equal(Affinity.Subsumes, Th.Relationship(AnyGNodeType.Instance, child));
        Assert.Equal(Affinity.Overlaps, Th.Relationship(child, AnyXNodeType.Instance));
        Assert.Equal(UType.ChildNodeKinds.Union(UType.JNode), choice.ToMultipleNodeKindTest()!.UType);
    }

    [Fact]
    public void TheChoiceOfAnyNodeIncludesJNodes()
    {
        Assert.Equal("(jnode()|element()|attribute()|namespace-node()|document-node()|text()|comment()|processing-instruction())",
                     ChoiceItemType.ChoiceOfGNode.ToString());
        Assert.Contains(AnyJNodeType.Instance, ChoiceItemType.ChoiceOfAny.MemberTypes);
    }
}
