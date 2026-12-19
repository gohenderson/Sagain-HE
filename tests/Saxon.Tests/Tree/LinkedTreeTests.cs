// New in the port: tests of the linked tree that LinkedTreeReferenceTests doesn't reach, chiefly
// the Java bugs the port doesn't keep (SAXON-BUGS.md, 74 to 78). Expected answers follow the
// Java source, corrected where it has those bugs.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Linked;
using Sagain.Type;

namespace Sagain.Tests.Tree;

public class LinkedTreeTests
{
    private readonly Configuration _config = new();

    private DocumentImpl Linked(string xml) =>
        (DocumentImpl)_config.BuildDocumentTree(new StringReader(xml), "urn:test", TreeModel.LinkedTree);

    private static NodeImpl Child(NodeImpl n, int position)
    {
        var c = n.FirstChild!;
        for (var i = 1; i < position; i++)
        {
            c = c.NextSibling!;
        }
        return c;
    }

    private static string Id(INodeInfo n)
    {
        var sb = new StringBuilder();
        n.GenerateId(sb);
        return sb.ToString();
    }

    [Fact]
    public void AnElementWithTwentyChildrenKeepsThemWhenItsCousinsAreBuilt()
    {
        // The builder lends each element an array of 20 from its pool, one per depth; compacting
        // must copy it, as Java's Arrays.copyOf does, even when 20 children fill it (as-0145)
        var children = string.Concat(Enumerable.Range(1, 20).Select(i => "<x" + i + "/>"));
        var doc = Linked("<r><a>" + children + "</a><b><y/></b></r>");
        var a = Child(doc.DocumentElement!, 1);
        Assert.Equal(20, a.Children().Count());
        Assert.Equal("x1", Child(a, 1).LocalPart);
        Assert.Equal("x20", Child(a, 20).LocalPart);
        Assert.Equal("y", Child(Child(doc.DocumentElement!, 2), 1).LocalPart);
    }

    [Fact]
    public void ADeletedElementsDescendantIdsAreNoLongerFound()
    {
        // SAXON-BUGS.md, bug 74: the Java takes only the deleted element's own IDs out of the index
        var doc = Linked("<r><a><b xml:id='x'/></a><c xml:id='y'/></r>");
        Assert.NotNull(doc.SelectId("x", false));
        Child(doc.DocumentElement!, 1).Delete();
        Assert.Null(doc.SelectId("x", false));
        Assert.Equal("c", doc.SelectId("y", false)!.LocalPart);
    }

    [Fact]
    public void ADeletedElementsOwnIdIsNoLongerFound()
    {
        var doc = Linked("<r><a xml:id='x'><b/></a></r>");
        Assert.NotNull(doc.SelectId("x", false));
        Child(doc.DocumentElement!, 1).Delete();
        Assert.Null(doc.SelectId("x", false));
    }

    [Fact]
    public void AnOnlyChildReplacedByOneNodeGivesThatNodePositionZero()
    {
        // SAXON-BUGS.md, bug 75: the Java leaves the position the node had in its old tree, so
        // here q (second child of s) would be its own previous sibling
        var doc = Linked("<r><a/></r>");
        var other = Linked("<s><p/><q/></s>");
        var q = Child(other.DocumentElement!, 2);
        Assert.Equal(1, q.SiblingPosition);
        Child(doc.DocumentElement!, 1).Replace([q], true);
        var newChild = doc.DocumentElement!.FirstChild!;
        Assert.Same(q, newChild);
        Assert.Equal(0, newChild.SiblingPosition);
        Assert.Null(newChild.PreviousSibling);
        Assert.Null(newChild.NextSibling);
        Assert.Equal("q", ((INodeInfo)doc.DocumentElement.IterateChildAxis(null).Next()!).LocalPart);
        Assert.Equal("/r/q", Navigator(newChild));
    }

    private static string Navigator(INodeInfo n) =>
        n.Parent is INodeInfo p && p.NodeKind != SaxonType.Document ? Navigator(p) + "/" + n.LocalPart : "/" + n.LocalPart;

    [Fact]
    public void AnElementCopiedInFromAnotherTreeModelHasItsOwnIdAndPlace()
    {
        // SAXON-BUGS.md, bug 76: the Java numbers the copied element from 1, as in a tree of its
        // own, so it has the same generate-id() as the document element and comes before it
        var doc = Linked("<r><a/></r>");
        var tiny = (INodeInfo)_config.BuildDocumentTree(new StringReader("<g><h/></g>"), "urn:tiny").RootNode;
        var g = (INodeInfo)tiny.IterateChildAxis(null).Next()!;
        var r = doc.DocumentElement!;
        var a = Child(r, 1);
        a.InsertChildren([g], false, true);
        var copy = a.FirstChild!;
        Assert.Equal("g", copy.LocalPart);
        var ids = new[] { Id(doc), Id(r), Id(a), Id(copy), Id(copy.FirstChild!) };
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.True(r.CompareOrder(copy) < 0);
        Assert.True(a.CompareOrder(copy) < 0);
        Assert.True(copy.CompareOrder(copy.FirstChild!) < 0);
    }

    [Fact]
    public void AddingAnIdBeforeTheIndexIsBuiltKeepsTheIdsAlreadyThere()
    {
        // SAXON-BUGS.md, bug 77: the Java starts an empty index for the new ID, so "ia" is lost
        var doc = Linked("<r><a xml:id='ia'/><d/></r>");
        var d = Child(doc.DocumentElement!, 2);
        d.AddAttribute(new NoNamespaceName("k"), BuiltInAtomicType.UntypedAtomic, " in ", ReceiverOption.IsId, true);
        Assert.Equal("a", doc.SelectId("ia", false)!.LocalPart);
        Assert.Same(d, doc.SelectId("in", false));
    }

    [Fact]
    public void TheBuilderMonitorMarksTextCommentsAndProcessingInstructions()
    {
        // SAXON-BUGS.md, bug 78: the Java marks null for these, from an unfilled slot
        var builder = new LinkedTreeBuilder(new PipelineConfiguration(_config));
        var m = builder.GetBuilderMonitor();
        m.Open();
        m.StartDocument(0);
        m.StartElement(new NoNamespaceName("r"), Untyped.Instance, EmptyAttributeMap.Instance, NamespaceMap.Empty, Loc.None, 0);
        m.MarkNextNode(SaxonType.Text);
        m.Characters(StringView.Of("x"), Loc.None, 0);
        var text = m.MarkedNode;
        m.MarkNextNode(SaxonType.Comment);
        m.Comment(StringView.Of("c"), Loc.None, 0);
        var comment = m.MarkedNode;
        m.MarkNextNode(SaxonType.ProcessingInstruction);
        m.ProcessingInstruction("p", StringView.Of("d"), Loc.None, 0);
        var pi = m.MarkedNode;
        m.EndElement();
        m.EndDocument();
        m.Close();
        Assert.Equal(SaxonType.Text, text!.NodeKind);
        Assert.Equal("x", text.StringValue);
        Assert.Equal(SaxonType.Comment, comment!.NodeKind);
        Assert.Equal(SaxonType.ProcessingInstruction, pi!.NodeKind);
        var r = ((DocumentImpl)builder.CurrentRoot!).DocumentElement!;
        Assert.Same(r.FirstChild, text);
        Assert.Same(r.LastChild, pi);
    }

    [Fact]
    public void TreeModelsMakeTheirBuilders()
    {
        var pipe = new PipelineConfiguration(_config);
        Assert.IsType<LinkedTreeBuilder>(TreeModel.LinkedTree.MakeBuilder(pipe));
        Assert.IsType<Sagain.Tree.Tiny.TinyBuilder>(TreeModel.TinyTree.MakeBuilder(pipe));
        Assert.IsType<Sagain.Tree.Tiny.TinyBuilderCondensed>(TreeModel.TinyTreeCondensed.MakeBuilder(pipe));
        Assert.Same(TreeModel.LinkedTree, TreeModel.GetTreeModel(Builder.LinkedTreeModel));
        Assert.Same(TreeModel.TinyTree, TreeModel.GetTreeModel(Builder.TinyTreeModel));
        Assert.Throws<ArgumentException>(() => TreeModel.GetTreeModel(Builder.JdomTreeModel));
        Assert.True(TreeModel.LinkedTree.IsMutable);
        Assert.False(TreeModel.ImmutableLinkedTree.IsMutable);
        Assert.Equal("LinkedTree", TreeModel.ImmutableLinkedTree.Name);
        var doc = (DocumentImpl)_config.BuildDocumentTree(new StringReader("<r/>"), null, TreeModel.ImmutableLinkedTree);
        Assert.False(doc.IsMutable);
        Assert.Equal(Durability.Lasting, doc.Durability);
    }

    [Fact]
    public void LineNumbersAreKeptWhenTheConfigurationAsks()
    {
        var config = new Configuration { LineNumbering = true };
        var doc = (DocumentImpl)config.BuildDocumentTree(new StringReader("<r>\n  <a/>\n  <b>t</b></r>"), "urn:l", TreeModel.LinkedTree);
        var r = doc.DocumentElement!;
        Assert.Equal(1, r.LineNumber);
        Assert.Equal(2, Child(r, 2).LineNumber);
        Assert.Equal(3, Child(r, 4).LineNumber);
        Assert.Equal(3, Child(Child(r, 4), 1).LineNumber);
    }

    [Fact]
    public void AParsedLinkedTreeRunsXPath()
    {
        var doc = Linked("<r><a n='1'>x</a><a n='2'>y</a><b/></r>");
        var xpath = new Sagain.Sxpath.XPathEvaluator(_config);
        var exp = xpath.CreateExpression("string-join(//a[@n = '2']/text(), ''), count(//*), generate-id(/r) = generate-id(/r/b/..)");
        var ctx = exp.CreateDynamicContext(doc);
        var result = exp.Evaluate(ctx).Select(i => i.StringValue).ToList();
        Assert.Equal(["y", "4", "true"], result);
    }
}
