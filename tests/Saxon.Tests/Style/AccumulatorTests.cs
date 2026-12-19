// New in the port: tests of accumulators (net.sf.saxon.expr.accum, xsl:accumulator and the
// functions accumulator-before() and accumulator-after()). XsltReferenceTests checks
// stylesheets that use them against the Java.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Expr.Accum;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Tree.Tiny;

namespace Sagain.Tests.Style;

public class AccumulatorTests
{
    private const string Head =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>";

    private static PreparedStylesheet Compile(Configuration config, string xsl) =>
        Compilation.CompileSingletonPackage(config, new CompilerInfo(config),
            new StreamSource(new StringReader(xsl), "file:///t/s.xsl"));

    private static Accumulator OnlyAccumulator(PreparedStylesheet pss) =>
        Assert.Single(pss.TopLevelStylesheetPackage!.AccumulatorRegistry!.AllAccumulators);

    [Fact]
    public void TheDataOfACopiedTreeIsKeptForTheNextCall()
    {
        // SAXON-BUGS.md, bug 83: the Java leaves its "being computed" marker in place for a tree
        // copied with its accumulator values, so asking again fails with XTDE3400.
        var config = new Configuration();
        var pss = Compile(config, Head +
            "<xsl:accumulator name='n' initial-value='0'><xsl:accumulator-rule match='*' select='$value+1'/></xsl:accumulator>" +
            "<xsl:template name='xsl:initial-template'/></xsl:stylesheet>");
        var acc = OnlyAccumulator(pss);
        var controller = pss.NewController();
        var original = controller.MakeSourceTree(new StreamSource(new StringReader("<a><b/></a>"), "file:///t/a.xml"));
        var builder = new TinyBuilder(controller.MakePipelineConfiguration());
        builder.Open();
        original.Copy(builder, 0, Loc.None);
        builder.Close();
        var copy = (TinyNodeImpl)builder.CurrentRoot!;
        copy.Tree.CopiedFrom = original;
        var manager = controller.AccumulatorManager;
        var first = manager.GetAccumulatorData(copy.TreeInfo, acc, controller.NewXPathContext());
        var second = manager.GetAccumulatorData(copy.TreeInfo, acc, controller.NewXPathContext());
        Assert.IsType<PathMappedAccumulatorData>(first);
        Assert.Same(first, second);
        // and the values are the original's, by path: one element at the start of a, two at b
        var a = (INodeInfo)copy.IterateChildAxis(null).Next()!;
        var b = (INodeInfo)a.IterateChildAxis(null).Next()!;
        Assert.Equal("1", first.GetValue(a, false).Head()!.StringValue);
        Assert.Equal("2", first.GetValue(b, false).Head()!.StringValue);
    }

    [Fact]
    public void UseAccumulatorsGivesTheModeItsAccumulators()
    {
        var config = new Configuration();
        var pss = Compile(config, Head +
            "<xsl:accumulator name='b' initial-value='0'><xsl:accumulator-rule match='*' select='1'/></xsl:accumulator>" +
            "<xsl:accumulator name='a' initial-value='0'><xsl:accumulator-rule match='*' select='1'/></xsl:accumulator>" +
            "<xsl:mode name='m' use-accumulators='b a'/><xsl:mode name='e'/>" +
            "<xsl:template match='/' mode='m e'/></xsl:stylesheet>");
        var rm = pss.RuleManager!;
        var m = rm.ObtainMode(new StructuredQName("", NamespaceUri.Null, "m"), false)!;
        var e = rm.ObtainMode(new StructuredQName("", NamespaceUri.Null, "e"), false)!;
        Assert.Equal(["a", "b"], m.Accumulators.Select(x => x.AccumulatorName!.LocalPart).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal("Q{}a Q{}b", m.ActivePart.GetPropertyValue("use-accumulators"));
        Assert.Empty(e.Accumulators);
    }

    [Fact]
    public void ANameOtherThanAStringLiteralIsLookedUpWhenCalled()
    {
        var config = new Configuration();
        var pss = Compile(config, Head +
            "<xsl:accumulator name='n' initial-value='0'><xsl:accumulator-rule match='x' select='$value + 1'/></xsl:accumulator>" +
            "<xsl:template name='xsl:initial-template'><xsl:variable name='name' select=\"'n'\"/>" +
            "<xsl:value-of select=\"parse-xml('&lt;d&gt;&lt;x/&gt;&lt;x/&gt;&lt;/d&gt;')/d/accumulator-after($name)\"/></xsl:template></xsl:stylesheet>");
        var controller = pss.NewController();
        controller.InitializeController(new GlobalParameterSet());
        var sw = new StringWriter();
        var output = config.SerializerFactory.GetReceiver(new Sagain.Str.UnicodeWriterToWriter(sw),
            new Sagain.Serialize.SerializationProperties(), controller.MakePipelineConfiguration());
        controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
        Assert.EndsWith("2", sw.ToString());
    }
}
