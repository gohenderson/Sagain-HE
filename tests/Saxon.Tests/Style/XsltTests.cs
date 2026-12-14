// New in the port: tests of the stylesheet compiler (net.sf.saxon.style) and XsltController.
// XsltReferenceTests checks many stylesheets against the Java; these check the port's own
// departures from it and the parts that test needs to name.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Expr.Instruct;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Style;
using Saxon.Trans;

namespace Saxon.Tests.Style;

public class XsltTests
{
    private const string Head =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>";

    private sealed class FirstError : IErrorReporter
    {
        public IXmlProcessingError? Error { get; private set; }

        public void Report(IXmlProcessingError processingError)
        {
            if (!processingError.IsWarning)
            {
                Error ??= processingError;
            }
        }
    }

    private static string Run(string xsl, out IXmlProcessingError? error)
    {
        var config = new Configuration();
        var first = new FirstError();
        error = null;
        try
        {
            var info = new CompilerInfo(config) { ErrorReporter = first };
            var pss = Compilation.CompileSingletonPackage(config, info,
                new StreamSource(new StringReader(xsl), "file:///t/s.xsl"));
            var controller = pss.NewController();
            controller.InitializeController(new GlobalParameterSet());
            var sw = new StringWriter();
            var output = config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw),
                pss.DeclaredSerializationProperties, controller.MakePipelineConfiguration());
            controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
            return sw.ToString();
        }
        catch (XPathException e)
        {
            error = first.Error;
            return "!" + e.ErrorCodeQName?.LocalPart;
        }
    }

    // SAXON-BUGS.md 79.
    [Fact]
    public void AnInvalidPriorityIsShownInTheError()
    {
        Run(Head + "<xsl:template match='a' priority='high'/></xsl:stylesheet>", out var error);
        Assert.NotNull(error);
        Assert.Equal("XTSE0530", error!.ErrorCode!.LocalPart);
        Assert.Contains("(high)", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PerformSortWithSelectAllowsPreservedWhitespace()
    {
        // SAXON-BUGS.md 81: the Java casts the whitespace text node to StyleElement and fails.
        var xsl = Head + "<xsl:template name='xsl:initial-template'><out>"
            + "<xsl:perform-sort select='3, 1, 2' xml:space='preserve'> <xsl:sort select='.'/> </xsl:perform-sort>"
            + "</out></xsl:template></xsl:stylesheet>";
        Assert.Contains("<out>1 2 3</out>", Run(xsl, out var error), StringComparison.Ordinal);
        Assert.Null(error);
    }

    [Fact]
    public void ACharacterMapWithAnotherChildIsAStaticError()
    {
        // SAXON-BUGS.md 82: the Java casts the child to XSLOutputCharacter and fails.
        Run(Head + "<xsl:character-map name='c'><xsl:sequence select='1'/></xsl:character-map>"
            + "<xsl:template name='xsl:initial-template'><out/></xsl:template></xsl:stylesheet>", out var error);
        Assert.NotNull(error);
        Assert.Equal("XTSE0010", error!.ErrorCode!.LocalPart);
    }

    [Fact]
    public void IgnorableSpaceStrippingIsNotPorted()
    {
        Run(Head.Replace("<xsl:stylesheet ", "<xsl:stylesheet xmlns:saxon='http://saxon.sf.net/' ")
            + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:source-document href='a.xml' saxon:strip-space='#ignorable'><out/></xsl:source-document>"
            + "</xsl:template></xsl:stylesheet>", out var error);
        Assert.NotNull(error);
        Assert.Equal(StyleNodeFactory.NotPortedErrorCode, error!.ErrorCode!.LocalPart);
    }

    [Fact]
    public void TextInAMergeIsXTSE0010()
    {
        // SAXON-BUGS.md 84: the Java reports the error with the placeholder code XXXX.
        Run(Head + "<xsl:template name='xsl:initial-template'><xsl:merge xml:space='preserve'>text"
            + "<xsl:merge-source select='1'><xsl:merge-key select='.'/></xsl:merge-source>"
            + "<xsl:merge-action><out/></xsl:merge-action></xsl:merge></xsl:template></xsl:stylesheet>", out var error);
        Assert.NotNull(error);
        Assert.Equal("XTSE0010", error!.ErrorCode!.LocalPart);
    }

    [Fact]
    public void SortDataTypeNumberAndText()
    {
        var xsl = Head + "<xsl:output method='text'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:for-each select=\"('10', '9', 'x', '100')\"><xsl:sort data-type='number'/><xsl:value-of select='.'/>,</xsl:for-each>;"
            + "<xsl:for-each select='(10, 9, 100)'><xsl:sort data-type='text'/><xsl:value-of select='.'/>,</xsl:for-each>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("x,9,10,100,;10,100,9,", Run(xsl, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void SortDataTypeMustBeTextOrNumber()
    {
        var xsl = Head + "<xsl:param name='d' select=\"string('date')\"/><xsl:template name='xsl:initial-template'>"
            + "<xsl:for-each select='(2, 1)'><xsl:sort data-type='{$d}'/><xsl:value-of select='.'/></xsl:for-each>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("!XTDE0030", Run(xsl, out _));
    }

    // SAXON-BUGS.md 80: the Java drops a for-each whose select always fails, so these give
    // an empty result there.
    [Theory]
    [InlineData("<xsl:for-each select=\"error(QName('', 'E1'))\"><a/></xsl:for-each>", "!E1")]
    [InlineData("<xsl:for-each select='(2, 1)'><xsl:sort data-type='date'/><xsl:value-of select='.'/></xsl:for-each>", "!XTDE0030")]
    public void AForEachWhoseSelectAlwaysFailsRaisesTheError(string body, string expected)
    {
        var xsl = Head + "<xsl:template name='xsl:initial-template'>" + body + "</xsl:template></xsl:stylesheet>";
        Assert.Equal(expected, Run(xsl, out _));
    }

    [Fact]
    public void AForEachOverNothingGivesNothing()
    {
        var xsl = Head + "<xsl:output method='text'/><xsl:template name='xsl:initial-template'>"
            + "[<xsl:for-each select='()'><a/></xsl:for-each>]</xsl:template></xsl:stylesheet>";
        Assert.Equal("[]", Run(xsl, out _));
    }

    [Fact]
    public void ASortAfterAnInstructionIsAnError()
    {
        var xsl = Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:for-each select='1'><xsl:value-of select='.'/><xsl:sort/></xsl:for-each>"
            + "</xsl:template></xsl:stylesheet>";
        Run(xsl, out var error);
        Assert.Equal("XTSE0010", error?.ErrorCode?.LocalPart);
    }

    [Theory]
    [InlineData("<html><p>x</p></html>", "<!DOCTYPE HTML>")]
    [InlineData("<out>x</out>", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><out>x</out>")]
    [InlineData("<html xmlns='http://www.w3.org/1999/xhtml'/>", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><html xmlns=\"http://www.w3.org/1999/xhtml\"></html>")]
    public void WithNoMethodTheFirstElementChoosesIt(string body, string start)
    {
        var xsl = Head + "<xsl:template name='xsl:initial-template'>" + body + "</xsl:template></xsl:stylesheet>";
        var result = Run(xsl, out var error);
        Assert.Null(error);
        Assert.True(result.StartsWith(start, StringComparison.Ordinal), result);
    }

    [Theory]
    [InlineData("<xsl:expose component='*' names='v' visibility='private'/>", "XTSE3022")]
    [InlineData("<xsl:expose component='*' names='f#1' visibility='private'/>", "XTSE3022")]
    public void ComponentStarWithANameIsReportedWithoutFailing(string expose, string code)
    {
        // SAXON-BUGS.md 85: the Java reports the error, then fails with an
        // ArrayIndexOutOfBoundsException making a message for a component of kind -1.
        Run("<xsl:package name='urn:p' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" + expose
            + "<xsl:variable name='v' select='1'/><xsl:template name='xsl:initial-template' visibility='public'><out/></xsl:template>"
            + "</xsl:package>", out var error);
        Assert.NotNull(error);
        Assert.Equal(code, error!.ErrorCode!.LocalPart);
    }

    [Fact]
    public void AComponentStarAcceptWithANameIsReportedWithoutFailing()
    {
        // SAXON-BUGS.md 85, for xsl:accept (XTSE3032).
        var config = new Configuration();
        var first = new FirstError();
        var info = new CompilerInfo(config) { ErrorReporter = first };
        var lib = new Compilation(config, info).CompilePackage(new StreamSource(new StringReader(
            "<xsl:package name='urn:lib' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
            + "<xsl:variable name='v' select='1' visibility='public'/></xsl:package>"), "file:///t/lib.xsl")).StylesheetPackage;
        info.PackageLibrary.AddPackage(lib);
        Assert.Throws<XPathException>(() => Compilation.CompileSingletonPackage(config, info, new StreamSource(new StringReader(
            Head + "<xsl:use-package name='urn:lib'><xsl:accept component='*' names='v' visibility='private'/></xsl:use-package>"
            + "<xsl:template name='xsl:initial-template'><out/></xsl:template></xsl:stylesheet>"), "file:///t/s.xsl")));
        Assert.Equal("XTSE3032", first.Error!.ErrorCode!.LocalPart);
    }

    [Fact]
    public void AnInlineFunctionKeepsTheValueOfAnXsltVariable()
    {
        // The variable is passed to the function as an implicit argument, as in the Java
        // (ParserExtension.TemporaryXSLTVariableBinding).
        Assert.EndsWith(">9 6</out>", Run(Head
            + "<xsl:variable name='g' select='3'/>"
            + "<xsl:function name='f:f' xmlns:f='urn:f'><xsl:variable name='w' select='$g * 2'/>"
            + "<xsl:sequence select='function() { $w + $g }'/></xsl:function>"
            + "<xsl:template name='xsl:initial-template'><out><xsl:variable name='x' select='5'/>"
            + "<xsl:value-of select='f:f()(), (function($a) { function() { $a + $x } })(1)()' xmlns:f='urn:f'/></out>"
            + "</xsl:template></xsl:stylesheet>", out _), StringComparison.Ordinal);
    }

    [Fact]
    public void AnImportedModuleIsClosedWhenItHasBeenRead()
    {
        // The Java's XML parser closes the stream it reads; the port closes the stream the
        // resolver opened for an imported module, so the file isn't left locked (on Windows,
        // it couldn't be deleted).
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var imported = Path.Combine(dir, "i.xsl");
            File.WriteAllText(imported, Head + "<xsl:template name='xsl:initial-template'><out/></xsl:template></xsl:stylesheet>");
            var config = new Configuration();
            var info = new CompilerInfo(config);
            Compilation.CompileSingletonPackage(config, info, new StreamSource(new StringReader(
                Head + "<xsl:import href='i.xsl'/></xsl:stylesheet>"), Resource.JavaFile.ToUri(Path.Combine(dir, "s.xsl"))));
            using (new FileStream(imported, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("<xsl:variable name='d' select=\"parse-xml('&lt;r&gt;&lt;a/&gt;&lt;b/&gt;&lt;c/&gt;&lt;/r&gt;')/r\"/>")]
    [InlineData("<xsl:variable name='d' as='element()'><r><a/><b/><c/></r></xsl:variable>")]
    public void AMemoFunctionComparesEveryNodeOfAnArgument(string variable)
    {
        // SAXON-BUGS.md 111: the Java compares a sequence of nodes with a cached one only up to
        // the first node that is a different object, so the second call (whose arguments have
        // the same hash code) gets the first call's result, "a,b,c". The first variable holds a
        // lasting tree (kept as nodes in the cache), the second a temporary one (surrogates).
        var xsl = Head.Replace("'>", "' xmlns:f='urn:f'>") + "<xsl:output method='text'/>"
            + "<xsl:function name='f:names' cache='yes'><xsl:param name='n' as='node()*'/>"
            + "<xsl:sequence select=\"string-join($n/name(), ',')\"/></xsl:function>"
            + "<xsl:template name='xsl:initial-template'>" + variable
            + "<xsl:value-of select='f:names(($d/a, $d/b, $d/c)), f:names(($d/a, $d/c, $d/b)), f:names(($d/a, $d/b, $d/c))'/>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("a,b,c a,c,b a,b,c", Run(xsl, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void AMemoFunctionIsCalledOncePerArguments()
    {
        // The body runs once for each set of arguments: the generated IDs of its new nodes repeat.
        var xsl = Head.Replace("'>", "' xmlns:f='urn:f'>") + "<xsl:output method='text'/>"
            + "<xsl:function name='f:new' new-each-time='no'><xsl:param name='x'/><e/></xsl:function>"
            + "<xsl:function name='f:fresh'><xsl:param name='x'/><e/></xsl:function>"
            + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:value-of select='count(distinct-values((1 to 5, 1 to 5) ! generate-id(f:new(. mod 2))))'/>,"
            + "<xsl:value-of select='count(distinct-values((1 to 5) ! generate-id(f:fresh(1))))'/>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("2,5", Run(xsl, out var error));
        Assert.Null(error);
    }

    [Fact]
    public void AMemoFunctionWhoseResultIsPushedRunsItsBody()
    {
        // As in the Java (UserFunction.process doesn't go through MemoFunction.call), the two
        // pushed calls run the body, and so does the pulled one: the Java reference writes
        // "called 1" three times.
        var xsl = Head.Replace("'>", "' xmlns:f='urn:f'>")
            + "<xsl:function name='f:m' cache='yes' new-each-time='no'><xsl:param name='x'/>"
            + "<xsl:message>called <xsl:value-of select='$x'/></xsl:message><e><xsl:value-of select='$x'/></e></xsl:function>"
            + "<xsl:template name='xsl:initial-template'><r><xsl:sequence select='f:m(1)'/><xsl:sequence select='f:m(1)'/>"
            + "<xsl:value-of select='f:m(1)'/></r></xsl:template></xsl:stylesheet>";
        var processor = new Saxon.Api.Processor(false);
        var executable = processor.NewXsltCompiler().Compile(new StringReader(xsl));
        var transformer = executable.Load30();
        var messages = new List<string>();
        transformer.MessageListener = m => messages.Add(m.StringValue);
        var writer = new StringWriter();
        var serializer = processor.NewSerializer(writer);
        serializer.SetOutputProperty(Saxon.Api.Serializer.Property.OmitXmlDeclaration, "yes");
        transformer.CallTemplate(null, serializer);
        Assert.Equal(["called 1", "called 1", "called 1"], messages);
        Assert.Equal("<r xmlns:f=\"urn:f\"><e>1</e><e>1</e>1</r>", writer.ToString());
    }
}
