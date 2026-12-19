// New in the port: tests of the members that files counted as ported had marked "Not ported
// yet": the XPath dynamic context's collection finder and unparsed-text resolver,
// XPathException.MakeXPathException, a builder's timing messages, the role an atomizing iterator
// names in its errors, a focus-tracking iterator's sibling positions, UnicodeBuilder.ToStringItem,
// IntRangeToIntMap.Keys and JsonToXmlFn.DecodeBinary; item labels, ContainsNode, cardinalities,
// SaxonType's constants and helpers, SequenceTool's GetSequenceType, GetUType and JoinSequences,
// TypeHierarchy.NormalizeItemType, and a node's Deliver and AsActiveSource. Each is checked
// against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Json;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.QName;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;
using Sagain.Z;

namespace Sagain.Tests;

public class NotPortedYetMembersTests
{
    private readonly Configuration _config = new();

    private INodeInfo Doc(string xml) => _config.BuildDocumentTree(new StringReader(xml), "urn:doc").RootNode;

    private sealed class ListLogger : Logger
    {
        public List<string> Lines { get; } = [];

        public override void Println(string message, int severity) => Lines.Add(message);
    }

    private sealed class NoText : IUnparsedTextUriResolver
    {
        public TextReader? Resolve(string absoluteUri, string? encoding, Configuration config, bool fallback) => new StringReader("");
    }

    [Fact]
    public void AnXPathDynamicContextSetsTheControllersCollectionFinder()
    {
        // Java XPathDynamicContext.get/setCollectionFinder: contextObject.getController()'s.
        var dc = new XPathEvaluator(_config).CreateExpression("1").CreateDynamicContext();
        Lib.CollectionFinder finder = (_, _) => null;
        dc.CollectionFinder = finder;
        Assert.Same(finder, dc.CollectionFinder);
        Assert.Same(finder, dc.XPathContextObject.Controller!.CollectionFinder);
    }

    [Fact]
    public void AnXPathDynamicContextSetsTheControllersUnparsedTextResolver()
    {
        // Java XPathDynamicContext.get/setUnparsedTextURIResolver: contextObject.getController()'s.
        var dc = new XPathEvaluator(_config).CreateExpression("1").CreateDynamicContext();
        Assert.Same(_config.UnparsedTextUriResolver, dc.UnparsedTextUriResolver);
        var resolver = new NoText();
        dc.UnparsedTextUriResolver = resolver;
        Assert.Same(resolver, dc.UnparsedTextUriResolver);
        Assert.Same(resolver, dc.XPathContextObject.Controller!.UnparsedTextUriResolver);
    }

    [Fact]
    public void MakeXPathExceptionKeepsAnXPathExceptionOrItsCause()
    {
        // Java XPathException.makeXPathException: the exception, else its cause, else a wrapper.
        var xe = new XPathException("oops", "FORG0001");
        Assert.Same(xe, XPathException.MakeXPathException(xe));
        Assert.Same(xe, XPathException.MakeXPathException(new InvalidOperationException("outer", xe)));
        var io = new IOException("disk");
        var wrapped = XPathException.MakeXPathException(io);
        Assert.Same(io, wrapped.InnerException);
        Assert.Equal("disk", wrapped.Message);
    }

    [Fact]
    public void ABuilderLogsTheTreeItBuildsWhenTimed()
    {
        // Java Builder.open and close with timing on, and TinyTree.showSize.
        var logger = new ListLogger();
        _config.Logger = logger;
        _config.IsTiming = true;
        Doc("<r a='1'><s/>text</r>");
        Assert.Equal(3, logger.Lines.Count);
        Assert.Equal("Building tiny tree for urn:doc", logger.Lines[0]);
        Assert.StartsWith("Tree built in ", logger.Lines[1]);
        Assert.Equal("Tree size: 5 nodes, 4 characters, 1 attributes", logger.Lines[2]);
    }

    [Fact]
    public void ABuilderIsQuietUnlessTimed()
    {
        var logger = new ListLogger();
        _config.Logger = logger;
        Doc("<r/>");
        Assert.Empty(logger.Lines);
    }

    [Fact]
    public void AnAtomizingIteratorNamesWhatItWasAtomizing()
    {
        // Java AtomizingIterator.next: e.getMessage() + ". Failed while atomizing the " + role.
        var fn = new XPathEvaluator(_config).CreateExpression("true#0").EvaluateSingle(
            new XPathEvaluator(_config).CreateExpression("1").CreateDynamicContext())!;
        var plain = new AtomizingIterator(fn.Iterate());
        var plainError = Assert.ThrowsAny<XPathException>(() => plain.Next());
        var role = new RoleDiagnostic(RoleDiagnostic.Variable, "x", 0);
        var iter = new AtomizingIterator(fn.Iterate());
        iter.SetRoleDiagnostic(role);
        var e = Assert.ThrowsAny<XPathException>(() => iter.Next());
        Assert.Equal(plainError.Message + ". Failed while atomizing the " + role.Message, e.Message);
        Assert.Equal(plainError.ErrorCodeQName, e.ErrorCodeQName);
    }

    [Fact]
    public void AFocusTrackingIteratorCountsAndRemembersSiblingPositions()
    {
        // Java FocusTrackingIterator.getSiblingPosition.
        var r = Doc("<r><a/><b/><a/><a/></r>").Children().First();
        var kids = r.Children().ToList();
        var f = new FocusTrackingIterator(r.IterateChildAxis(null));
        var a = NodeKindType.Element;
        Assert.Equal(1, f.GetSiblingPosition(kids[0], a, int.MaxValue));
        Assert.Equal(2, f.GetSiblingPosition(kids[1], a, int.MaxValue));
        Assert.Equal(2, f.GetSiblingPosition(kids[1], a, int.MaxValue));
        Assert.Equal(4, f.GetSiblingPosition(kids[3], a, int.MaxValue));
        Assert.Equal(3, new FocusTrackingIterator(r.IterateChildAxis(null)).GetSiblingPosition(kids[3], a, 2));
    }

    [Fact]
    public void ASiblingPositionPastTheMaximumIsNotRemembered()
    {
        // The Java fails with a NullPointerException on the second call (SAXON-BUGS.md, 157).
        var r = Doc("<r><a/><a/><a/><a/></r>").Children().First();
        var kids = r.Children().ToList();
        var f = new FocusTrackingIterator(r.IterateChildAxis(null));
        var a = NodeKindType.Element;
        Assert.Equal(3, f.GetSiblingPosition(kids[3], a, 2));
        Assert.Equal(1, f.GetSiblingPosition(kids[0], a, 10));
    }

    private static string Transform(string templates, string xml)
    {
        var proc = new Processor(false);
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:output omit-xml-declaration='yes'/>" + templates + "</xsl:stylesheet>";
        var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        return tr.ApplyTemplates(new StreamSource(new StringReader(xml), "urn:in")).ToString();
    }

    [Fact]
    public void APositionalPatternUsesTheRememberedSiblingPosition()
    {
        // Checked with the Java reference build: "odd b even odd b even odd".
        var result = Transform(
            "<xsl:template match='/r'><out><xsl:apply-templates select='*'/></out></xsl:template>"
            + "<xsl:template match='a[position() mod 2 = 1]'>odd </xsl:template>"
            + "<xsl:template match='a'>even </xsl:template>"
            + "<xsl:template match='b'>b </xsl:template>",
            "<r><a/><b/><a/><a/><b/><a/><a/></r>");
        Assert.Equal("<out>odd b even odd b even odd </out>", result);
    }

    [Fact]
    public void APositionalPatternWithAVariablePositionMatchesLaterSiblings()
    {
        // The Java fails with a NullPointerException in FocusTrackingIterator.getSiblingPosition
        // (SAXON-BUGS.md, 157).
        var result = Transform(
            "<xsl:param name='n' select='1'/>"
            + "<xsl:template match='/r'><out><xsl:apply-templates select='a[position() ge 2]'/></out></xsl:template>"
            + "<xsl:template match='a[$n]'>first</xsl:template>"
            + "<xsl:template match='a'>other</xsl:template>",
            "<r><a/><a/><a/><a/></r>");
        Assert.Equal("<out>otherotherother</out>", result);
    }

    [Fact]
    public void AUnicodeBuilderMakesAStringItemOfAType()
    {
        // Java UnicodeBuilder.toStringItem: new StringValue(toUnicodeString(), type).
        var b = new UnicodeBuilder();
        b.Append("abc");
        var v = b.ToStringItem(BuiltInAtomicType.UntypedAtomic);
        Assert.Equal("abc", v.StringValue);
        Assert.Same(BuiltInAtomicType.UntypedAtomic, v.ItemType);
    }

    [Fact]
    public void TheKeysOfAnIntRangeToIntMapAreTheIntsInItsRanges()
    {
        // The Java's keyIterator reads the unused slots of its arrays as ranges 0-0, so it gives
        // only 5 here (SAXON-BUGS.md, 156).
        var m = new IntRangeToIntMap(4);
        m.AddEntry(5, 7, 1);
        m.AddEntry(10, 11, 2);
        Assert.Equal([5, 6, 7, 10, 11], m.Keys().ToList());
        Assert.Empty(new IntRangeToIntMap(4).Keys());
    }

    [Fact]
    public void DecodeBinaryReadsJsonInTheEncodingItsBytesShow()
    {
        // Java JsonToXMLFn.decodeBinary: EncodingDetector, then UnparsedTextFunction.readFile.
        var context = new Controller(_config).NewXPathContext();
        Assert.Equal("[\"é\"]", JsonToXmlFn.DecodeBinary(context, Encoding.UTF8.GetBytes("[\"é\"]")).StringValue);
        var utf16 = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("{\"a\":1}")).ToArray();
        Assert.Equal("{\"a\":1}", JsonToXmlFn.DecodeBinary(context, utf16).StringValue);
        var e = Assert.ThrowsAny<XPathException>(() => JsonToXmlFn.DecodeBinary(context, [0x22, 0x01, 0x22]));
        Assert.Equal("FOUT1190", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void ItemsHaveNoLabels()
    {
        // Java Item.getLabel's default is null; AtomicValue's is its metadata's, and
        // BuiltInAtomicType's is null. Type.unlabelItem returns the item.
        var node = Doc("<r/>");
        var str = new StringValue("x");
        Assert.Null(node.Label);
        Assert.Null(str.Label);
        Assert.Null(BuiltInAtomicType.String.Label);
        Assert.Same(str, SaxonType.UnlabelItem(str));
        Assert.Same(BuiltInAtomicType.String, SaxonType.GetItemType(str, null));
    }

    [Fact]
    public void TheTypeConstantsAndIsNodeTypeFollowTheJava()
    {
        // Java Type.XNODE_TYPE, ITEM_TYPE and isNodeType (type instanceof NodeTest).
        Assert.Same(AnyXNodeType.Instance, SaxonType.XNodeType);
        Assert.Same(AnyItemType.Instance, SaxonType.ItemType);
        Assert.True(SaxonType.IsNodeType(NodeKindType.Element));
        Assert.True(SaxonType.IsNodeType(AnyXNodeType.Instance));
        Assert.False(SaxonType.IsNodeType(BuiltInAtomicType.String));
        Assert.False(SaxonType.IsNodeType(AnyItemType.Instance));
    }

    [Fact]
    public void AGroundedValueSaysWhetherItContainsANode()
    {
        // Java GroundedValue.containsNode: SingletonIntersectExpression.containsNode(iterate(), sought).
        var r = Doc("<r><a/><b/></r>").Children().First();
        var kids = r.Children().ToList();
        var value = SequenceExtent.MakeSequenceExtent(new List<IItem> { kids[0] });
        Assert.True(value.ContainsNode(kids[0]));
        Assert.False(value.ContainsNode(kids[1]));
        Assert.False(EmptySequence.Instance.ContainsNode(kids[0]));
    }

    [Fact]
    public void AGlobalVariablesNodesMatchAsAPattern()
    {
        // Java NodeSetPattern.matches: value.containsNode for a global variable's value. Checked
        // with the Java reference build (with the document as the source): "<out>-B-B</out>".
        var proc = new Processor(false);
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:output omit-xml-declaration='yes'/>"
                  + "<xsl:variable name='d'><r><a/><b/><a/><b/></r></xsl:variable>"
                  + "<xsl:variable name='v' select='$d//b'/>"
                  + "<xsl:template name='xsl:initial-template'><out><xsl:apply-templates select='$d/r/*'/></out></xsl:template>"
                  + "<xsl:template match='$v'>B</xsl:template>"
                  + "<xsl:template match='*'>-</xsl:template></xsl:stylesheet>";
        var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        Assert.Equal("<out>-B-B</out>", tr.CallTemplate(null).ToString());
    }

    [Fact]
    public void CardinalitiesFollowTheLength()
    {
        // Java ZeroOrMore.getCardinality and AtomicValue.getCardinality.
        IItem one = new StringValue("x");
        Assert.Equal(StaticProperty.Empty, new ZeroOrMore<IItem>([]).Cardinality);
        Assert.Equal(StaticProperty.ExactlyOne, new ZeroOrMore<IItem>([one]).Cardinality);
        Assert.Equal(StaticProperty.AllowsOneOrMore, new ZeroOrMore<IItem>([one, one]).Cardinality);
        Assert.Equal(StaticProperty.ExactlyOne, new StringValue("x").Cardinality);
    }

    [Fact]
    public void ASequenceTypeForAValueHasItsItemTypeAndCardinality()
    {
        // Java SequenceTool.getSequenceType: "?" for up to one item, "+" for more.
        var th = _config.TypeHierarchy;
        IItem s1 = new StringValue("a");
        var one = SequenceTool.GetSequenceType(s1, th);
        Assert.Same(BuiltInAtomicType.String, one.PrimaryType);
        Assert.Equal(StaticProperty.AllowsZeroOrOne, one.Cardinality);
        var two = SequenceTool.GetSequenceType(SequenceExtent.MakeSequenceExtent(new List<IItem> { s1, new StringValue("b") }), th);
        Assert.Same(BuiltInAtomicType.String, two.PrimaryType);
        Assert.Equal(StaticProperty.AllowsOneOrMore, two.Cardinality);
    }

    [Fact]
    public void TheUTypeOfASequenceIsTheUnionOfItsItems()
    {
        // Java SequenceTool.getUType: an item's own, the union for a grounded value (VOID when
        // empty), ANY for a sequence that isn't grounded.
        IItem s = new StringValue("a");
        IItem i = Int64Value.MakeIntegerValue(1);
        Assert.Equal(UType.String, SequenceTool.GetUType(s));
        Assert.Equal(UType.String.Union(UType.GetUType(i)),
            SequenceTool.GetUType(SequenceExtent.MakeSequenceExtent(new List<IItem> { s, i })));
        Assert.Equal(UType.Void, SequenceTool.GetUType(EmptySequence.Instance));
        Assert.Equal(UType.Any, SequenceTool.GetUType(new LazySequence(s.Iterate())));
    }

    [Fact]
    public void JoinedSequencesGiveTheirItemsInTurn()
    {
        // Java SequenceTool.joinSequences: a LazySequence over a MultiSequenceIterator.
        IItem a = new StringValue("a");
        IItem b = new StringValue("b");
        IItem c = new StringValue("c");
        var joined = SequenceTool.JoinSequences([a, EmptySequence.Instance,
            SequenceExtent.MakeSequenceExtent(new List<IItem> { b, c })]);
        Assert.IsType<LazySequence>(joined);
        Assert.Equal("a b c", joined.Materialize().StringValue);
    }

    [Fact]
    public void AUnionOfNamesBecomesAChoiceOfElementTypes()
    {
        // Java TypeHierarchy.normalizeItemType: element(a|b, T) is element(a, T) | element(b, T).
        var union = new UnionQNameTest(new LocalQNameTest("a"), new LocalQNameTest("b"));
        var type = new NamedXNodeType(SaxonType.Element, union, Untyped.Instance, false, _config);
        var choice = Assert.IsType<ChoiceItemType>(TypeHierarchy.NormalizeItemType(type));
        Assert.Equal(2, choice.MemberTypes.Count);
        var a = Assert.IsType<NamedXNodeType>(choice.MemberTypes[0]);
        Assert.Equal(new LocalQNameTest("a"), a.AllowedNodeNames);
        Assert.Same(Untyped.Instance, a.ContentType);
        Assert.Same(NodeKindType.Element, TypeHierarchy.NormalizeItemType(NodeKindType.Element));
        var single = new NamedXNodeType(SaxonType.Element, new LocalQNameTest("a"), _config);
        Assert.Same(single, TypeHierarchy.NormalizeItemType(single));
    }

    [Fact]
    public void ANodeDeliversItselfAsADocument()
    {
        // Java NodeInfo.deliver: Sender.sendDocumentInfo; asActiveSource: new NodeSource(this).
        var e = Doc("<r><a x='1'>t</a></r>").Children().First().Children().First();
        var builder = new Sagain.Tree.Tiny.TinyBuilder(_config.MakePipelineConfiguration());
        NodeInfoDefaults.Deliver(e, builder, null);
        var doc = builder.CurrentRoot!;
        Assert.Equal(SaxonType.Document, doc.NodeKind);
        Assert.Equal("<a x=\"1\">t</a>", Sagain.Query.QueryResult.Serialize(doc.Children().First()).TrimEnd());
        var source = Assert.IsType<NodeSource>(NodeInfoDefaults.AsActiveSource(e));
        Assert.Same(e, source.Node);
        var copy = _config.BuildDocumentTree(source, new ParseOptions()).RootNode;
        Assert.Equal("a", copy.Children().First().LocalPart);
    }

    [Fact]
    public void ASchemaExceptionCanHaveALocation()
    {
        // Java SchemaException(String, Location): super(message, null, locator).
        var loc = new Expr.Parser.Loc("urn:schema", 3, 7);
        var e = new SchemaException("bad facet", loc);
        Assert.Equal("bad facet", e.Message);
        Assert.Same(loc, e.Location);
        Assert.Null(e.ErrorCodeQName);
    }
}
