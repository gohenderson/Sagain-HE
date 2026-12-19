// New in the port: tests of the parts of the API (Sagain.Api) shaped as in SaxonCS's published API
// (ARCHITECTURE.md, "Sagain.Api"). They import only Sagain.Api, as code written for SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Xml;
using System.Xml.Linq;
using Sagain.Api;

namespace Sagain.Tests.Api;

public class SaxonCsApiTests
{
    private readonly Processor _proc = new(false);

    private XdmNode Build(string xml) =>
        _proc.NewDocumentBuilder().Build(new StringReader(xml));

    [Fact]
    public void ItemTypesAreInstancesOfTheirClasses()
    {
        Assert.True(XdmAtomicType.Integer.Matches(new XdmAtomicValue(3)));
        Assert.True(XdmAtomicType.Decimal.Subsumes(XdmAtomicType.Integer));
        Assert.False(XdmAtomicType.Integer.Subsumes(XdmAtomicType.Decimal));
        Assert.True(XdmAtomicType.Instance.Matches(new XdmAtomicValue("a")));
        Assert.Same(XdmAtomicType.Integer, XdmAtomicType.BuiltInAtomicType(new QName(NamespaceConstantXs, "integer")));
        Assert.Null(XdmAtomicType.BuiltInAtomicType(new QName("urn:x", "integer")));
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}integer", XdmAtomicType.Integer.TypeName!.EQName);
        var doc = Build("<a/>");
        Assert.True(XdmAnyNodeType.Instance.Matches(doc));
        Assert.True(XdmAnyItemType.Instance.Matches(doc));
        Assert.False(XdmAnyMapType.Instance.Matches(doc));
        Assert.True(XdmAnyMapType.Instance.Matches(new XdmMap()));
        Assert.True(XdmAnyArrayType.Instance.Matches(new XdmArray()));
        Assert.True(XdmAnyFunctionType.Instance.Matches(new XdmArray()));
        Assert.True(XdmAnyNodeType.Instance.Subsumes(XdmNodeKind.Element));
    }

    private const string NamespaceConstantXs = "http://www.w3.org/2001/XMLSchema";

    [Fact]
    public void NodeKindsAreItemTypes()
    {
        var doc = Build("<a x='1'><!--c--><?p d?>t</a>");
        Assert.Same(XdmNodeKind.Document, doc.NodeKind);
        Assert.Same(XdmNodeKind.Document, XdmNodeKind.ForNode(doc));
        var a = doc.OutermostElement!;
        Assert.True(a.NodeKind == XdmNodeKind.Element);
        Assert.True(XdmNodeKind.Element.Matches(a));
        Assert.False(XdmNodeKind.Element.Matches(doc));
        Assert.Equal(XmlNodeType.Element, a.NodeType);
        Assert.Same(XdmNodeKind.Text, XdmNodeKind.ForNodeType(XmlNodeType.CDATA));
        Assert.Throws<ArgumentException>(() => XdmNodeKind.ForNodeType(XmlNodeType.EntityReference));
        Assert.Equal(
            ["Comment", "ProcessingInstruction", "Text"],
            a.Children().Select(n => n.NodeType.ToString()));
        Assert.Equal("element()", XdmNodeKind.Element.ToString());
    }

    [Fact]
    public void OccurrenceIndicatorsAreCharacters()
    {
        var t = XdmAtomicType.String.Occurs('*');
        Assert.Equal(XdmSequenceType.ZERO_OR_MORE, t.OccurrenceIndicator);
        Assert.Equal("xs:string*", t.ToString());
        Assert.Equal(XdmSequenceType.ONE, XdmAtomicType.String.One.OccurrenceIndicator);
        Assert.Equal(new XdmSequenceType(XdmAtomicType.String, '?'), XdmAtomicType.String.ZeroOrOne);
        Assert.Equal("empty-sequence()", new XdmSequenceType(XdmAnyItemType.Instance, XdmSequenceType.ZERO).ToString());
        Assert.Throws<ArgumentException>(() => new XdmSequenceType(XdmAtomicType.String, 'x'));
        Assert.True(XdmSequenceType.AnySequenceType.Matches(XdmEmptySequence.Instance));
        Assert.True(XdmAtomicType.Integer.OneOrMore.Matches(new XdmValue([new XdmAtomicValue(1), new XdmAtomicValue(2)])));
    }

    [Fact]
    public void ItemTypeForItem()
    {
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}int", XdmItemType.ForItem(new XdmAtomicValue(1), _proc).ToString());
        Assert.True(XdmItemType.ForItem(Build("<a/>").OutermostElement!, _proc).Matches(Build("<a/>").OutermostElement!));
    }

    [Fact]
    public void ValuesAsInSaxonCs()
    {
        var v = new XdmValue([new XdmAtomicValue(1), new XdmAtomicValue(2), new XdmAtomicValue(3)]);
        Assert.False(v.Empty);
        Assert.True(XdmEmptySequence.Instance.Empty);
        Assert.Equal("2", v[1].ToString());
        Assert.Equal(3, v.GetList().Count);
        Assert.Equal("2 3", string.Join(" ", v.GetRange(1, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => v.GetRange(-1, 1));
        Assert.True(v.AllMatch<XdmAtomicValue>(a => a.AsLong() > 0));
        Assert.False(v.AllMatch<XdmNode>(_ => true));
        Assert.True(v.AnyMatch<XdmAtomicValue>(a => a.AsLong() == 3));
        Assert.Equal([2L, 3L], v.Where<XdmAtomicValue>(a => a.AsLong() > 1).Select(a => a.AsLong()));
        Assert.Same(XdmEmptySequence.Instance, new XdmValue(new List<XdmItem>()).Simplify());
        Assert.IsType<XdmAtomicValue>(new XdmValue([new XdmAtomicValue(1)]).Simplify());
        Assert.Same(v.Unwrap(), v.UnderlyingValue);
        Assert.Equal(4, XdmValue.Concat(v, new XdmAtomicValue(4)).Count());
        Assert.Equal(2, new XdmValue(v.Take(2).GetEnumerator()).Count);
        var doc = Build("<a><b>1</b><b>2</b></a>");
        Assert.Equal("12", doc.Atomize().ToString());
        Assert.Equal(["1", "2"], new XdmValue(doc.Select(Steps.Descendant("b")).Cast<XdmItem>()).Atomize().Select(i => i.ToString()));
    }

    [Fact]
    public void ItemsAsInSaxonCs()
    {
        var doc = Build("<a x='1'/>");
        Assert.True(doc.IsNode());
        Assert.False(doc.IsAtomic());
        Assert.True(new XdmAtomicValue(1).IsAtomic());
        Assert.False(new XdmMap().IsAtomic());
        var a = doc.OutermostElement!;
        Assert.Equal("1", a.GetAttributeValue("x"));
        Assert.Same(a.UnderlyingNode, a.Implementation);
        Assert.Equal("<a x=\"1\"/>", a.OuterXml);
        Assert.Same(a.UnderlyingNode, XdmItem.WrapItem(a.UnderlyingNode)!.UnderlyingNode);
        Assert.Equal(["x"], a.EnumerableOverAxis(XdmAxis.Attribute).Select(n => n.NodeName!.LocalName));
        using var it = a.EnumerateAxis(XdmAxis.Parent);
        Assert.True(it.MoveNext());
        Assert.Same(XdmNodeKind.Document, it.Current.NodeKind);
    }

    [Fact]
    public void AtomicValuesAsInSaxonCs()
    {
        Assert.True(new XdmAtomicValue(true).AsBoolean());
        Assert.Equal(12L, new XdmAtomicValue("12", XdmAtomicType.Integer).AsLong());
        Assert.Equal(1.5, new XdmAtomicValue(1.5).AsDouble());
        Assert.Equal(1.25m, new XdmAtomicValue(1.25m).AsDecimal());
        Assert.Equal(new QName("urn:x", "q"), new XdmAtomicValue(new QName("urn:x", "q")).AsQName());
        Assert.Equal("xs:unsignedByte", "xs:" + new XdmAtomicValue((byte)7).TypeName.LocalName);
    }

    [Fact]
    public void MapsAndArraysAsInSaxonCs()
    {
        var m = new XdmMap().Put(new XdmAtomicValue("a"), new XdmAtomicValue(1));
        Assert.Equal(1, m.Size);
        Assert.False(m.IsEmpty());
        Assert.True(new XdmMap().IsEmpty());
        Assert.Equal(["a"], m.KeySet().Select(k => k.ToString()));
        Assert.Equal(["1"], m.Values().Select(k => k.ToString()));
        Assert.Equal("1", m.AsDictionary()[new XdmAtomicValue("a")].ToString());
        Assert.Equal("a", m.EntrySet().Single().Key.ToString());
        var arr = new XdmArray(new XdmValue([new XdmAtomicValue(1), new XdmAtomicValue(2)]));
        Assert.Equal(2, arr.ArrayLength());
        Assert.Equal(3, arr.AppendMember(new XdmAtomicValue(3)).ArrayLength());
        Assert.Single(new XdmArray(new List<XdmValue> { arr }).AsList());
        Assert.Equal(2, XdmArray.MakeArray(new byte[] { 1, 2 }).ArrayLength());
    }

    [Fact]
    public void FunctionItemsAsInSaxonCs()
    {
        var f = _proc.NewXPathCompiler().EvaluateSingle("upper-case#1", null) as XdmFunctionItem;
        Assert.NotNull(f);
        Assert.Equal("upper-case", f!.FunctionName!.LocalName);
        Assert.Equal("AB", f.Invoke([new XdmAtomicValue("ab")], _proc).ToString());
        Assert.Equal("x", new XdmExternalObject("x").GetObject());
    }

    [Fact]
    public void QNamesConvertToSystemXmlNames()
    {
        var q = new QName(new XmlQualifiedName("l", "urn:x"));
        Assert.Equal("Q{urn:x}l", q.EQName);
        Assert.Equal(new XmlQualifiedName("l", "urn:x"), q.ToXmlQualifiedName());
        Assert.Equal(XName.Get("l", "urn:x"), new QName(XName.Get("l", "urn:x")).ToXName());
        Assert.True(q.IsValid());
        Assert.False(new QName("urn:x", "1l").IsValid());
        Assert.Equal(QName.XsInteger, QName.XS_INTEGER);
        Assert.Same(q.GetStructuredQName(), q.StructuredQName);
    }

    [Fact]
    public void StepsAndPredicatesAsInSaxonCs()
    {
        var doc = Build("<a><b n='1'>x</b><c/><b n='2'>y</b></a>");
        Assert.Equal(2, doc.Select(Steps.Descendant("b")).Count());
        Assert.Equal(["1", "2"], doc.Select(Steps.Descendant("b").Then(Steps.Attribute("n"))).Select(n => n.StringValue));
        Assert.Equal(["2"], doc.Select(Steps.Descendant().Where(Predicates.AttributeEq("n", "2"))).Select(n => n.GetAttributeValue("n")));
        Assert.Equal("y", doc.Select(Steps.Descendant("b").At(1)).Single().StringValue);
        Assert.Equal(3, doc.Select(Steps.Path("a", "*")).Count());
        Assert.Equal(2, doc.Select(Steps.PathFromList([Steps.Child(), Steps.Child("b")])).Count());
        Assert.Equal(["x", "y"], doc.Select(Steps.Descendant("b")).SelectMany(Steps.Atomize().Invoke).Select(a => a.ToString()));
        Assert.Single(doc.Select(Steps.Descendant(Predicates.AllOf(Predicates.IsElement(), Predicates.HasAttribute("n"), Predicates.Eq("y")))));
        Assert.Equal(2, doc.Select(Steps.Descendant(Predicates.AnyOf<XdmNode>(Predicates.HasLocalName("c"), Predicates.HasName("", "a")))).Count());
        Assert.Equal(["c"], doc.Select(Steps.Descendant().Where(Predicates.Not(Predicates.HasLocalName("b"))).Where(Predicates.IsElement()).Where(n => n.NodeName!.LocalName != "a")).Select(n => n.NodeName!.LocalName));
        Assert.True(Predicates.Some(Steps.Child(), Predicates.HasLocalName("c"))(doc.OutermostElement!));
        Assert.False(Predicates.Every(Steps.Child(), Predicates.HasLocalName("b"))(doc.OutermostElement!));
        Assert.True(Predicates.Empty(Steps.Child("z"))(doc.OutermostElement!));
        Assert.True(Predicates.Eq(Steps.Child("b"), "x")(doc.OutermostElement!));
        Assert.True(Predicates.MatchesRegex("^x")(doc.Select(Steps.Descendant("b")).First()));
        Assert.Equal(2, doc.OutermostElement!.Children(n => n.NodeName?.LocalName == "b").Count());
        Assert.Equal(2, doc.Select(Steps.Descendant("b").Cat(Steps.Descendant("c"))).Count() - 1);
    }
}
