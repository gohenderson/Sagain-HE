// New in the port: tests of the members that files counted as ported had marked "Not ported
// yet": the XPath dynamic context's collection finder and unparsed-text resolver,
// XPathException.MakeXPathException, a builder's timing messages, the role an atomizing iterator
// names in its errors, a focus-tracking iterator's sibling positions, UnicodeBuilder.ToStringItem,
// IntRangeToIntMap.Keys and JsonToXmlFn.DecodeBinary. Each is checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Saxon.Api;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Ma.Json;
using Saxon.Om;
using Saxon.Str;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;
using Saxon.Z;

namespace Saxon.Tests;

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
}
