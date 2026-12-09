// New in the port: tests of the stylesheet compiler (net.sf.saxon.style) and XsltController.
// XsltReferenceTests checks many stylesheets against the Java; these check the port's own
// departures from it and the parts that test needs to name.
//
// C# port copyright the Saxon-HE.NET contributors.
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
}
