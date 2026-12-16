// New in the port: tests of loading exported (SEF) packages, beside SefReferenceTests.cs, which
// checks the port against the Java on the SEF files that Saxon-HE's own export code wrote.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain.Tests.Trans;

public class SefLoadingTests
{
    private static string SefFile(string name) =>
        File.ReadAllText(Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Trans", "SefReference", name + ".sef"), Encoding.UTF8);

    // The text of an SEF file without its checksum processing instructions.
    private static string Unsigned(string sef) => sef.Substring(0, sef.IndexOf("<?Σ", StringComparison.Ordinal));

    // Adds the checksum and digest that the loader wants, computed as Saxon's export does.
    private static string Sign(Configuration config, string unsigned)
    {
        CheckSumFilter? filter = null;
        var options = new ParseOptions()
            .WithSpaceStrippingRule(Sagain.Om.AllElementsSpaceStrippingRule.Instance)
            .WithFilter(next => filter = new CheckSumFilter(next));
        config.BuildDocumentTree(new StreamSource(new StringReader(unsigned), "file:/sef/test.sef"), options);
        return unsigned + "<?Σ " + filter!.Checksum.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + "?>\n"
            + "<?Σ2 " + filter.Digest + "?>\n";
    }

    private static string Run(Processor processor, string sef, string? doc)
    {
        var exec = processor.NewXsltCompiler().LoadExecutablePackage(new StreamSource(new StringReader(sef), "file:/sef/test.sef"));
        var t = exec.Load30();
        var sw = new StringWriter();
        if (doc is null)
        {
            t.CallTemplate(null, t.NewSerializer(sw));
        }
        else
        {
            var node = processor.NewDocumentBuilder().Build(new StreamSource(new StringReader(doc), "file:/sef/in.xml"));
            t.GlobalContextItem = node;
            t.ApplyTemplates(node, t.NewSerializer(sw));
        }
        return sw.ToString();
    }

    private static SaxonApiException LoadFails(string sef)
    {
        var processor = new Processor(false);
        return Assert.Throws<SaxonApiException>(() =>
            processor.NewXsltCompiler().LoadExecutablePackage(new StreamSource(new StringReader(sef), "file:/sef/test.sef")));
    }

    [Fact]
    public void SigningAgainGivesTheJavasChecksumAndDigest()
    {
        // The Java's export wrote these; the port's CheckSumFilter computes the same values.
        var sef = SefFile("templates");
        Assert.Equal(sef, Sign(new Processor(false).Implementation, Unsigned(sef)));
    }

    [Fact]
    public void AChangedFileIsRejected()
    {
        var sef = SefFile("output-text");
        var changed = sef.Replace("module='file:/sef/output-text.xsl'", "module='file:/sef/other.xsl'");
        Assert.NotEqual(sef, changed);
        var e = LoadFails(changed);
        Assert.Equal("SXPK0002", e.ErrorCode!.LocalName);
        Assert.Contains("incorrect checksum", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileWithoutAChecksumIsRejected()
    {
        var e = LoadFails(Unsigned(SefFile("output-text")));
        Assert.Equal("SXPK0002", e.ErrorCode!.LocalName);
    }

    [Fact]
    public void AFileWithTheWrongDigestIsRejected()
    {
        var sef = SefFile("output-text");
        var i = sef.IndexOf("<?Σ2 ", StringComparison.Ordinal) + 4;
        var changed = sef.Substring(0, i) + (sef[i] == '0' ? '1' : '0') + sef.Substring(i + 1);
        Assert.Equal("SXPK0002", LoadFails(changed).ErrorCode!.LocalName);
    }

    [Fact]
    public void AnythingButAPackageIsRejected()
    {
        var config = new Processor(false).Implementation;
        var e = LoadFails(Sign(config, "<package xmlns='urn:not-export'/>\n"));
        Assert.Equal("SXPK0002", e.ErrorCode!.LocalName);
        Assert.Contains("Incorrect namespace", e.Message, StringComparison.Ordinal);
        e = LoadFails(Sign(config, "<pack xmlns='http://ns.saxonica.com/xslt/export'/>\n"));
        Assert.Contains("must be 'package'", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownExpressionIsRejected()
    {
        var processor = new Processor(false);
        var sef = Unsigned(SefFile("initial-template")).Replace("<str val='hello'/>", "<noSuchExpression/>");
        Assert.Contains("noSuchExpression", sef, StringComparison.Ordinal);
        var e = LoadFails(Sign(processor.Implementation, sef));
        Assert.Equal("SXPK0002", e.ErrorCode!.LocalName);
        Assert.Contains("Cannot load expression with tag noSuchExpression", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALoadedPackageRunsAgainAndAgain()
    {
        var processor = new Processor(false);
        var exec = processor.NewXsltCompiler().LoadExecutablePackage(
            new Uri(Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Trans", "SefReference", "initial-template.sef")));
        var first = exec.Load30().CallTemplate(null).ToString();
        Assert.Equal(first, exec.Load30().CallTemplate(null).ToString());
        Assert.Contains("global hello", first, StringComparison.Ordinal);
    }

    [Fact]
    public void AnSefFileLoadsAsALibraryPackage()
    {
        var processor = new Processor(false);
        var pack = processor.NewXsltCompiler().LoadLibraryPackage(
            new Uri(Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Trans", "SefReference", "templates.sef")));
        Assert.NotNull(pack);
        Assert.NotNull(pack.Link());
    }

    [Fact]
    public void AConsumingOperandLoadsAndEvaluatesItsExpression()
    {
        // Java PackageLoaderHE "consume": a ConsumingOperand, which evaluates its operand when
        // the stack frame holds no dynamic value.
        var processor = new Processor(false);
        var sef = Unsigned(SefFile("initial-template"));
        Assert.Contains("<gVarRef name='Q{}g' bSlot='0'/>", sef, StringComparison.Ordinal);
        sef = sef.Replace("<gVarRef name='Q{}g' bSlot='0'/>", "<consume><gVarRef name='Q{}g' bSlot='0'/></consume>");
        Assert.Contains("global hello", Run(processor, Sign(processor.Implementation, sef), null), StringComparison.Ordinal);
    }

    [Fact]
    public void TheOptimizedComparisonsAndConditionalSortLoad()
    {
        // Java PackageLoaderHE "compareToString", "compareToInt" and "conditionalSort". The
        // integer constant is read as a BigInteger and its longValue() kept, so 2^64 + 1 becomes 1
        // and 2^64 becomes 0.
        var processor = new Processor(false);
        var sef = Unsigned(SefFile("initial-template"));
        sef = sef.Replace("<gVarRef name='Q{}g' bSlot='0'/>",
            "<compareToString op='eq' val='hello'><str val='hello'/></compareToString>"
            + "<compareToInt op='lt' val='18446744073709551617'><int val='0'/></compareToInt>"
            + "<compareToInt op='lt' val='18446744073709551616'><int val='0'/></compareToInt>"
            + "<conditionalSort><true/><docOrder intra='0'><empty/></docOrder></conditionalSort>");
        Assert.Contains("true true false hello 3", Run(processor, Sign(processor.Implementation, sef), null), StringComparison.Ordinal);
    }

    [Fact]
    public void AConsumingOperandTakesTheStackFramesDynamicValueFirst()
    {
        // Java ConsumingOperand.evaluate and its elaborator: the dynamic value on the stack
        // frame, if there is one, is popped and used in place of the operand.
        var config = new Processor(false).Implementation;
        var op = new ConsumingOperand(Literal.MakeLiteral(new StringValue("operand")));
        var context = new Controller(config).NewXPathContext();
        context.OpenStackFrame(1);
        Assert.Equal("operand", op.EvaluateItem(context)!.StringValue);
        context.StackFrame.PushDynamicValue(new StringValue("pushed"));
        Assert.Equal("pushed", op.EvaluateItem(context)!.StringValue);
        Assert.False(context.StackFrame.HoldsDynamicValue);
        context.StackFrame.PushDynamicValue(new StringValue("pushed again"));
        Assert.Equal("pushed again", op.MakeElaborator().ElaborateForItem()(context)!.StringValue);
        Assert.Equal("operand", op.MakeElaborator().ElaborateForPull()(context).Next()!.StringValue);
        Assert.Equal("consume(operand)", op.ToString());
    }

    // Saxon bug (SAXON-BUGS.md): the Java's loader makes a curried function (a partial
    // application kept as a value, exported as curriedFunc) with no map of its placeholders, so
    // using the function fails with a NullPointerException. The port maps the placeholders.
    [Fact]
    public void ACurriedFunctionValueLoadsAndCanBeCalled()
    {
        var processor = new Processor(false);
        var sef = Unsigned(SefFile("initial-template"));
        // initial-template writes "$g hello 3"; call the function, a map with one placeholder
        // for its key, in place of $g
        Assert.Contains("<gVarRef name='Q{}g' bSlot='0'/>", sef, StringComparison.Ordinal);
        sef = sef.Replace("<gVarRef name='Q{}g' bSlot='0'/>",
            "<dynCall><curriedFunc><map><str val='k'/><str val='curried'/></map><args><x/></args></curriedFunc><str val='k'/></dynCall>");
        Assert.Contains("<out>curried hello 3<q>x</q></out>", Run(processor, Sign(processor.Implementation, sef), null), StringComparison.Ordinal);
    }

    [Fact]
    public void TheExpressionPresentersChecksumIsTheOneTheLoaderChecks()
    {
        var config = new Processor(false).Implementation;
        var sw = new StringWriter();
        var presenter = new ExpressionPresenter();
        presenter.Init(config, sw, true);
        presenter.StartElement("package");
        Literal.MakeLiteral(new StringValue("a é value")).Export(presenter);
        presenter.EndElement();
        presenter.Close();
        var written = sw.ToString();
        Assert.Contains("<?Σ ", written, StringComparison.Ordinal);
        Assert.Contains("<?Σ2 ", written, StringComparison.Ordinal);

        CheckSumFilter? filter = null;
        var options = new ParseOptions()
            .WithSpaceStrippingRule(Sagain.Om.AllElementsSpaceStrippingRule.Instance)
            .WithFilter(next => filter = new CheckSumFilter(next) { CheckExistingChecksum = true });
        config.BuildDocumentTree(new StreamSource(new StringReader(written), "file:/x.sef"), options);
        Assert.True(filter!.IsChecksumFound);
        Assert.True(filter.IsDigestFound);
        Assert.True(filter.IsChecksumCorrect);
    }
}
