// New in the port: tests of fn:deep-equal's XPath 4.0 options, which Saxon-HE's XPath 3.1
// can't reach (the reference answers, XPathReferenceTests, cover the rest). Each expected
// answer is what the Java's DeepEqual gives for the same options and values, called the same
// way (DeepEqual.DeepEqualOptions on the options map, then DeepEqual.deepEqual).

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Functions;

public class DeepEqualTests
{
    private const string Xml =
        "<r><a x='1'> <b>t</b> <!--c--> </a><a x='1'><b>t</b></a><a x='1'><b> t  u </b></a><a x='1'><b>t u</b></a>" +
        "<a x='1'><?p q?><b>t</b></a><u><v/><w/></u><u><w/><v/></u><s xml:space='preserve'> <b>t</b></s><s xml:space='preserve'><b>t</b></s>" +
        "<u><v>\u00e9</v><w/></u><u><w/><v>e\u0301</v></u><p:e xmlns:p='n'/><q:e xmlns:q='n'/><t>x<!--c-->y</t><t>xy</t></r>";

    private readonly Configuration _config = new();

    private SequenceExtent<IItem> Run(string xpath, INodeInfo doc)
    {
        var xpe = new XPathEvaluator(_config).CreateExpression(xpath);
        return new SequenceExtent<IItem>(xpe.Evaluate(xpe.CreateDynamicContext(doc)).ToList());
    }

    [Theory]
    [InlineData(31, "map{}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(31, "map{'whitespace': 'strip'}", "/r/a[1]", "/r/a[2]", "true")]
    [InlineData(31, "map{'whitespace': 'normalize'}", "/r/a[3]", "/r/a[4]", "true")]
    [InlineData(31, "map{}", "/r/a[3]", "/r/a[4]", "false")]
    [InlineData(31, "map{'comments': true()}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(31, "map{'comments': true(), 'whitespace': 'strip'}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(31, "map{'processing-instructions': true()}", "/r/a[5]", "/r/a[2]", "false")]
    [InlineData(31, "map{}", "/r/a[5]", "/r/a[2]", "true")]
    [InlineData(31, "map{}", "/r/u[1]", "/r/u[2]", "false")]
    [InlineData(31, "map{'unordered-elements': QName('', 'u')}", "/r/u[1]", "/r/u[2]", "true")]
    [InlineData(31, "map{'whitespace': 'strip'}", "/r/s[1]", "/r/s[2]", "false")]
    [InlineData(31, "map{}", "/r/*:e[1]", "/r/*:e[2]", "true")]
    [InlineData(31, "map{'namespace-prefixes': true()}", "/r/*:e[1]", "/r/*:e[2]", "false")]
    [InlineData(31, "map{}", "/r/t[1]", "/r/t[2]", "false")]
    [InlineData(31, "map{'ordered': false()}", "(1, 2, 3)", "(3, 1, 2)", "true")]
    [InlineData(31, "map{'ordered': false()}", "(1, 2, 2)", "(2, 1, 1)", "false")]
    [InlineData(31, "map{'ordered': false()}", "(/r/a[2], 'x')", "('x', /r/a[2])", "true")]
    [InlineData(31, "map{'timezones': true()}", "xs:time('12:00:00Z')", "xs:time('13:00:00+01:00')", "false")]
    [InlineData(31, "map{}", "xs:time('12:00:00Z')", "xs:time('13:00:00+01:00')", "true")]
    [InlineData(31, "map{'type-annotations': true()}", "1", "1.0", "false")]
    [InlineData(31, "map{'normalization-form': 'NFC'}", "concat('e', codepoints-to-string(769))", "codepoints-to-string(233)", "true")]
    [InlineData(31, "map{}", "concat('e', codepoints-to-string(769))", "codepoints-to-string(233)", "false")]
    [InlineData(31, "map{'map-order': true()}", "map{1: 'a', 2: 'b'}", "map{2: 'b', 1: 'a'}", "false")]
    [InlineData(31, "map{'collation': 'http://www.w3.org/2005/xpath-functions/collation/codepoint'}", "'a'", "'a'", "true")]
    [InlineData(31, "map{'whitespace': 'bad'}", "1", "1", "!FOJS0005")]
    [InlineData(40, "map{}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(40, "map{'whitespace': 'strip'}", "/r/a[1]", "/r/a[2]", "true")]
    [InlineData(40, "map{'whitespace': 'normalize'}", "/r/a[3]", "/r/a[4]", "true")]
    [InlineData(40, "map{}", "/r/a[3]", "/r/a[4]", "false")]
    [InlineData(40, "map{'comments': true()}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(40, "map{'comments': true(), 'whitespace': 'strip'}", "/r/a[1]", "/r/a[2]", "false")]
    [InlineData(40, "map{'processing-instructions': true()}", "/r/a[5]", "/r/a[2]", "false")]
    [InlineData(40, "map{}", "/r/a[5]", "/r/a[2]", "true")]
    [InlineData(40, "map{}", "/r/u[1]", "/r/u[2]", "false")]
    [InlineData(40, "map{'unordered-elements': QName('', 'u')}", "/r/u[1]", "/r/u[2]", "true")]
    [InlineData(40, "map{'whitespace': 'strip'}", "/r/s[1]", "/r/s[2]", "false")]
    [InlineData(40, "map{}", "/r/*:e[1]", "/r/*:e[2]", "true")]
    [InlineData(40, "map{'namespace-prefixes': true()}", "/r/*:e[1]", "/r/*:e[2]", "false")]
    [InlineData(40, "map{}", "/r/t[1]", "/r/t[2]", "true")]
    [InlineData(40, "map{'ordered': false()}", "(1, 2, 3)", "(3, 1, 2)", "true")]
    [InlineData(40, "map{'ordered': false()}", "(1, 2, 2)", "(2, 1, 1)", "false")]
    [InlineData(40, "map{'ordered': false()}", "(/r/a[2], 'x')", "('x', /r/a[2])", "true")]
    [InlineData(40, "map{'timezones': true()}", "xs:time('12:00:00Z')", "xs:time('13:00:00+01:00')", "false")]
    [InlineData(40, "map{}", "xs:time('12:00:00Z')", "xs:time('13:00:00+01:00')", "true")]
    [InlineData(40, "map{'type-annotations': true()}", "1", "1.0", "false")]
    [InlineData(40, "map{'normalization-form': 'NFC'}", "concat('e', codepoints-to-string(769))", "codepoints-to-string(233)", "true")]
    [InlineData(40, "map{}", "concat('e', codepoints-to-string(769))", "codepoints-to-string(233)", "false")]
    [InlineData(40, "map{'map-order': true()}", "map{1: 'a', 2: 'b'}", "map{2: 'b', 1: 'a'}", "false")]
    [InlineData(40, "map{'collation': 'http://www.w3.org/2005/xpath-functions/collation/codepoint'}", "'a'", "'a'", "true")]
    [InlineData(40, "map{'whitespace': 'bad'}", "1", "1", "!FOJS0005")]
    public void TheOptionsWorkAsInTheJava(int version, string options, string first, string second, string expected)
    {
        var doc = (INodeInfo)_config.BuildDocumentTree(new StringReader(Xml), null).RootNode;
        var context = new EarlyEvaluationContext(_config);
        string actual;
        try
        {
            var map = (MapItem)Run(options, doc).Head()!;
            var o = new DeepEqual.DeepEqualOptions(map, context, version);
            actual = DeepEqual.DeepEqualSequences(Run(first, doc).Iterate(), Run(second, doc).Iterate(), context, o)
                ? "true" : "false";
        }
        catch (XPathException e)
        {
            actual = "!" + e.ErrorCodeQName?.LocalPart;
        }
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("map{'normalization-form': 'NFC'}", "/r/u[3]/v", "/r/u[4]/v")]
    [InlineData("map{'normalization-form': 'NFC', 'unordered-elements': QName('', 'u')}", "/r/u[3]", "/r/u[4]")]
    [InlineData("map{'normalization-form': 'NFC', 'ordered': false()}", "/r/u[3]/*", "reverse(/r/u[4]/*)")]
    [InlineData("map{'normalization-form': 'NFC', 'ordered': false()}", "(concat('e', codepoints-to-string(769)), 'x')", "('x', codepoints-to-string(233))")]
    public void AnUnorderedComparisonFindsItemsThatAreDeepEqual(string options, string first, string second)
    {
        // SAXON-BUGS.md 43: the first pair is deep-equal in the Java too, but the Java's hash
        // codes for unordered comparisons put the others' items in different buckets, so it
        // answers false for them.
        var doc = (INodeInfo)_config.BuildDocumentTree(new StringReader(Xml), null).RootNode;
        var context = new EarlyEvaluationContext(_config);
        var o = new DeepEqual.DeepEqualOptions((MapItem)Run(options, doc).Head()!, context, 31);
        Assert.True(DeepEqual.DeepEqualSequences(Run(first, doc).Iterate(), Run(second, doc).Iterate(), context, o));
    }

    [Fact]
    public void TwoAttributesWithDifferentNamesAreNamedInTheReason()
    {
        // SAXON-BUGS.md 42: the Java says "attribute names differ: Q{}x != Q{}x".
        var doc = (INodeInfo)_config.BuildDocumentTree(new StringReader("<r x='1' y='1'/>"), null).RootNode;
        var context = new EarlyEvaluationContext(_config);
        var o = new DeepEqual.DeepEqualOptions(
            new SingleEntryMap(new StringValue("collation"), new StringValue(Sagain.Lib.NamespaceConstant.CodepointCollationUri), 40),
            context, 20);
        var x = (INodeInfo)Run("/r/@x", doc).Head()!;
        var y = (INodeInfo)Run("/r/@y", doc).Head()!;
        Assert.Equal("attribute names differ: Q{}x != Q{}y", DeepEqual.DeepEqualNodes(x, y, context, o));
    }

    [Fact]
    public void AnOrphanTextNodeIsAParentlessNodeOfItsOwn()
    {
        var text = new Orphan(_config);
        text.SetNodeKind(SaxonType.Text);
        text.SetStringValue(Sagain.Str.StringView.Of("abc"));
        Assert.Equal(SaxonType.Text, text.NodeKind);
        Assert.Equal("abc", text.StringValue);
        Assert.Same(text, text.Root);
        Assert.Null(text.Parent);
        Assert.False(text.HasChildNodes);
        Assert.Equal("", text.LocalPart);
        Assert.Equal(0, text.CompareOrder(text));
        Assert.Equal(BuiltInAtomicType.UntypedAtomic, ((AtomicValue)text.Atomize()).ItemType);
        Assert.Null(text.SchemaType);
        Assert.False(text.IsId);
        var other = new Orphan(_config);
        Assert.NotEqual(text, other);
        Assert.Equal(-other.CompareOrder(text), text.CompareOrder(other));
    }

    [Fact]
    public void AnOrphanAttributeIsUntypedAndCanBeAnId()
    {
        var att = new Orphan(_config);
        att.SetNodeKind(SaxonType.Attribute);
        att.SetNodeName(Sagain.Om.StandardNames.XmlIdName);
        att.SetStringValue(Sagain.Str.StringView.Of("x"));
        Assert.Equal(BuiltInAtomicType.UntypedAtomic, att.SchemaType);
        Assert.True(att.IsId);
        Assert.Equal("xml:id", att.DisplayName);
        att.Delete();
        Assert.True(att.IsDeleted);
    }
}
