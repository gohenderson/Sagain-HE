// New in the port: tests of XsltCompiler.GetAssociatedStylesheet (style.StylesheetModule,
// event.PIGrabber, tree.util.ProcInstParser and Configuration.MediaQueryEvaluator), of a
// document named in XSLT 4.0's fixed-namespaces, and of saxon:next-in-chain in the serializer
// factory. Each expected answer was checked against the Java reference build (Saxon-HE 13.1),
// apart from the Java bug the port doesn't keep (SAXON-BUGS.md, 112). The command line's -a is
// checked in CommandLineReferenceTests.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Event;
using Saxon.Lib;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Tree.Util;

namespace Saxon.Tests.Style;

public class AssociatedStylesheetTests
{
    private const string BaseUri = "file:///base/doc.xml";

    private const string One = "<?xml-stylesheet type='text/xsl' href='a.xsl'?><d/>";
    private const string Alternate = "<?xml-stylesheet type='text/xsl' href='alt.xsl' title='T' alternate='yes'?><d/>";
    private const string Both = "<?xml-stylesheet type='text/xsl' href='alt.xsl' title='T' alternate='yes'?>" +
                                "<?xml-stylesheet type='text/xsl' href='a.xsl'?><d/>";
    private const string Media = "<?xml-stylesheet type='text/xsl' href='p.xsl' media='print'?><d/>";

    private static Source Find(Processor processor, string doc, string? media = null, string? title = null) =>
        processor.NewXsltCompiler().GetAssociatedStylesheet(new StreamSource(new StringReader(doc), BaseUri), media, title, null);

    private static string? Href(string doc, string? media = null, string? title = null) =>
        Find(new Processor(false), doc, media, title).SystemId;

    private static void AssertNoneFound(string doc, string? media = null, string? title = null)
    {
        var e = Assert.Throws<SaxonApiException>(() => Find(new Processor(false), doc, media, title));
        Assert.Equal("No matching <?xml-stylesheet?> processing instruction found", e.Message);
    }

    [Theory]
    [InlineData("href=\"a.xsl\" type=\"text/xsl\"", "href", "a.xsl")]
    [InlineData("href=\"a.xsl\" type=\"text/xsl\"", "media", null)]
    [InlineData("href='a&amp;b.xsl'", "href", "a&b.xsl")]
    [InlineData("x:href=\"a\"", "x:href", "a")]
    [InlineData("", "href", null)]
    [InlineData("title=\" two  words \"", "title", " two  words ")]
    [InlineData("title=\"&#x41;&lt;\"", "title", "A<")]
    [InlineData("title=\"a\tb\"", "title", "a b")]
    public void PseudoAttributesAreReadAsXmlAttributes(string content, string name, string? expected)
    {
        Assert.Equal(expected, ProcInstParser.GetPseudoAttribute(content, name));
    }

    [Theory]
    [InlineData("href=a.xsl")]
    [InlineData("href=\"a\" href=\"b\"")]
    [InlineData("title=\"a<b\"")]
    public void BadPseudoAttributesAreSxch0005(string content)
    {
        var e = Assert.Throws<XPathException>(() => ProcInstParser.GetPseudoAttribute(content, "href"));
        Assert.Equal("SXCH0005", e.ErrorCodeQName!.LocalPart);
        Assert.Equal("Invalid syntax for pseudo-attributes: '" + content + "'. ", e.Message);
    }

    [Fact]
    public void TheHrefIsResolvedAgainstTheDocument()
    {
        Assert.Equal("file:/base/a.xsl", Href(One));
        Assert.Equal("file:/x/s.xsl", Href("<?xml-stylesheet type='text/xml' href='../x/s.xsl'?><d/>"));
    }

    [Fact]
    public void TitlesChooseAmongTheInstructions()
    {
        Assert.Equal("file:/base/alt.xsl", Href(Alternate));
        Assert.Equal("file:/base/alt.xsl", Href(Alternate, title: "T"));
        AssertNoneFound(Alternate, title: "U");
        // The preferred stylesheet (no title, not alternate) matches any title
        Assert.Equal("file:/base/a.xsl", Href(Both, title: "U"));
    }

    [Fact]
    public void SeveralMatchesAreImportedByOneStylesheet()
    {
        var source = Find(new Processor(false), Both, title: "T");
        Assert.Equal(BaseUri, source.SystemId);
        var text = ((StreamSource)source).Reader!.ReadToEnd();
        // The preferred stylesheet first, so the other has the higher precedence
        Assert.Equal("<xsl:stylesheet version='1.0'  xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                     "<xsl:import href='file:/base/a.xsl'/><xsl:import href='file:/base/alt.xsl'/></xsl:stylesheet>", text);
    }

    [Fact]
    public void MediaIsIgnoredUnlessAnEvaluatorIsSet()
    {
        Assert.Equal("file:/base/p.xsl", Href(Media, media: "screen"));
        var processor = new Processor(false);
        processor.UnderlyingConfiguration.MediaQueryEvaluator = StringComparer.Ordinal;
        Assert.Throws<SaxonApiException>(() => Find(processor, Media, media: "screen"));
        Assert.Equal("file:/base/p.xsl", Find(processor, Media, media: "print").SystemId);
    }

    [Theory]
    [InlineData("<?xml-stylesheet href='a.xsl'?><d/>")]
    [InlineData("<d><?xml-stylesheet type='text/xsl' href='a.xsl'?></d>")]
    [InlineData("<?xml-stylesheet type='text/css' href='a.css'?><d/>")]
    [InlineData("<d/>")]
    public void OnlyStylesheetInstructionsBeforeTheDocumentElementCount(string doc)
    {
        AssertNoneFound(doc);
    }

    [Theory]
    [InlineData("<?xml-stylesheet type='text/xsl'?><d/>")]
    [InlineData("<?xml-stylesheet type='text/xsl' href=a.xsl?><d/>")]
    [InlineData("<?xml-stylesheet type='text/xml' href='a.xsl'?><d")]
    public void ErrorsWhileLookingAreReportedSo(string doc)
    {
        var e = Assert.Throws<SaxonApiException>(() => Find(new Processor(false), doc));
        Assert.Equal("Failed while looking for xml-stylesheet PI", e.Message);
    }

    [Fact]
    public void TheRegisteredXsltTypeIsAccepted()
    {
        // Bug 112: the Java finds no stylesheet here.
        Assert.Equal("file:/base/a.xsl", Href("<?xml-stylesheet type='application/xslt+xml' href='a.xsl'?><d/>"));
        Assert.Equal("file:/base/a.xsl", Href("<?xml-stylesheet type='application/xsl' href='a.xsl'?><d/>"));
    }

    [Theory]
    [InlineData("applicaton/xsl")]
    [InlineData("application/xml+xslt")]
    public void TheMisspeltTypesAreNot(string type)
    {
        // Bug 112: the Java accepts these.
        AssertNoneFound("<?xml-stylesheet type='" + type + "' href='a.xsl'?><d/>");
    }

    [Fact]
    public void AStylesheetFoundIsCompiledAndRun()
    {
        var dir = Path.Combine(Path.GetTempPath(), "assoc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "s.xsl"),
                "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                "<xsl:output method='text'/><xsl:template match='/'>found <xsl:value-of select='d'/></xsl:template></xsl:stylesheet>");
            var docFile = Path.Combine(dir, "doc.xml");
            File.WriteAllText(docFile, "<?xml-stylesheet type='text/xsl' href='s.xsl'?><d>it</d>");
            var processor = new Processor(false);
            var doc = processor.NewDocumentBuilder().Build(new FileInfo(docFile));
            var compiler = processor.NewXsltCompiler();
            var style = compiler.GetAssociatedStylesheet(doc.AsSource(), null, null, null);
            var sheet = compiler.Compile(style);
            // The resolver opened the stylesheet's file; compiling doesn't close a source's stream
            ((StreamSource)style).Stream?.Dispose();
            var sw = new StringWriter();
            sheet.Load30().ApplyTemplates(doc, processor.NewSerializer(sw));
            Assert.Equal("found it", sw.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ADocumentInFixedNamespacesIsRead()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fixedns-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "ns.xml"), "<ns xmlns:a='http://example.com/a'/>");
            var style = Path.Combine(dir, "s.xsl");
            var compiler = new Processor(false).NewXsltCompiler();
            compiler.XsltLanguageVersion = "4.0";
            compiler.SetErrorList(new List<IXmlProcessingError>());

            // The document is read; then, as in the Java's Saxon-HE, XSLT 4.0 needs Saxon-PE.
            File.WriteAllText(style, "<xsl:stylesheet version='4.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' " +
                                     "fixed-namespaces='#standard ./ns.xml'><xsl:template match='/'/></xsl:stylesheet>");
            var e = Assert.Throws<ArgumentException>(() => compiler.Compile(new FileInfo(style)));
            Assert.StartsWith("XSLT 4.0 requires Saxon-PE or higher", e.Message, StringComparison.Ordinal);

            // A document that isn't there is SXXP0003, as in the Java.
            File.WriteAllText(style, "<xsl:stylesheet version='4.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' " +
                                     "fixed-namespaces='xsl ./nope.xml'><xsl:template match='/'/></xsl:stylesheet>");
            var e2 = Assert.Throws<SaxonApiException>(() => compiler.Compile(new FileInfo(style)));
            Assert.Equal("SXXP0003", Assert.IsType<XPathException>(e2.InnerException).ErrorCodeQName!.LocalPart);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void NextInChainNeedsSaxonPe()
    {
        // As in the Java's Saxon-HE: SerializerFactory.prepareNextStylesheet checks the licence.
        var config = new Configuration();
        var props = new OutputProperties();
        props.SetProperty(SaxonOutputKeys.NextInChain, "s.xsl");
        var e = Assert.Throws<LicenseException>(() => config.SerializerFactory.GetReceiver(
            new UnicodeWriterToWriter(new StringWriter()), new SerializationProperties(props), config.MakePipelineConfiguration()));
        Assert.Equal("Requested feature (saxon:next-in-chain) requires Saxon-PE", e.Message);
    }
}
