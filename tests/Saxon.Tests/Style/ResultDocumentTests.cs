// New in the port: tests of xsl:result-document (net.sf.saxon.expr.instruct.ResultDocument),
// its resolvers and the principal output gatekeeper. XsltReferenceTests checks the principal
// results of stylesheets that use it against the Java.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;

namespace Sagain.Tests.Style;

public class ResultDocumentTests
{
    private const string Head =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>";

    private const string BaseOutputUri = "file:/out/principal.xml";

    // Keeps the secondary results in memory, serialized.
    private sealed class MemoryResolver : IResultDocumentResolver
    {
        public Dictionary<string, StringWriter> Results { get; } = new(StringComparer.Ordinal);

        public IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var uri = StandardResultDocumentResolver.ResolveUri(href, baseUri);
            var sw = new StringWriter();
            Results[uri] = sw;
            var receiver = context.Configuration.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw), properties,
                context.Controller!.MakePipelineConfiguration());
            receiver.SystemId = uri;
            return receiver;
        }
    }

    // Runs a stylesheet's initial template, returning the principal result, or "!" and the
    // error code.
    private static string Run(string xsl, IResultDocumentResolver? resolver, string? baseOutputUri = BaseOutputUri,
        bool principalDestination = false)
    {
        var config = new Configuration();
        try
        {
            var pss = Compilation.CompileSingletonPackage(config, new CompilerInfo(config),
                new StreamSource(new StringReader(xsl), "file:///t/s.xsl"));
            var controller = pss.NewController();
            controller.InitializeController(new GlobalParameterSet());
            controller.BaseOutputUri = baseOutputUri;
            controller.ResultDocumentResolver = resolver;
            var sw = new StringWriter();
            if (principalDestination)
            {
                controller.PrincipalDestination = (pipe, props) =>
                {
                    sw = new StringWriter();
                    return config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw), props, pipe);
                };
            }
            var output = config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw),
                pss.DeclaredSerializationProperties, controller.MakePipelineConfiguration());
            controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
            return sw.ToString();
        }
        catch (XPathException e)
        {
            return "!" + e.ErrorCodeQName?.LocalPart;
        }
    }

    [Fact]
    public void SecondaryResultsGoToTheResolverWithTheirOwnSerialization()
    {
        var resolver = new MemoryResolver();
        var principal = Run(Head + "<xsl:output method='text'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='a.xml' method='xml' omit-xml-declaration='yes'><a/></xsl:result-document>"
            + "<xsl:result-document href='sub/b.txt' method='text'>b</xsl:result-document>"
            + "main</xsl:template></xsl:stylesheet>", resolver);
        Assert.Equal("main", principal);
        Assert.Equal("<a/>", resolver.Results["file:/out/a.xml"].ToString());
        Assert.Equal("b", resolver.Results["file:/out/sub/b.txt"].ToString());
    }

    [Fact]
    public void AFormatNamesAnOutputDeclaration()
    {
        var resolver = new MemoryResolver();
        Run(Head + "<xsl:output name='t' method='text'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='a' format='{\"t\"}'><a>x</a></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>", resolver);
        Assert.Equal("x", resolver.Results["file:/out/a"].ToString());
        Assert.Equal("!XTDE1460", Run(Head + "<xsl:output name='t'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:variable name='f' select='\"none\"'/>"
            + "<xsl:result-document href='a' format='{$f}'><a/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>", resolver));
    }

    [Fact]
    public void WritingTheSameUriTwiceIsAnError() =>
        Assert.Equal("!XTDE1490", Run(Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='a.xml'><a/></xsl:result-document>"
            + "<xsl:result-document href='./a.xml'><b/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>", new MemoryResolver()));

    [Fact]
    public void ReadingAWrittenUriIsAnError() =>
        Assert.Equal("!XTRE1500", Run(Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='a.xml'><a/></xsl:result-document>"
            + "<xsl:copy-of select=\"doc('file:/out/a.xml')\"/>"
            + "</xsl:template></xsl:stylesheet>", new MemoryResolver()));

    [Fact]
    public void ResultDocumentInATemporaryOutputStateIsAnError()
    {
        // Statically inside a variable: compiled to an error, raised when it's evaluated.
        Assert.Equal("!XTDE1480", Run(Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:variable name='v'><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:variable>"
            + "<xsl:sequence select='$v'/></xsl:template></xsl:stylesheet>", new MemoryResolver()));
        // Dynamically, from a template called while evaluating a variable.
        Assert.Equal("!XTDE1480", Run(Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:variable name='v'><xsl:call-template name='t'/></xsl:variable><xsl:sequence select='$v'/></xsl:template>"
            + "<xsl:template name='t'><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:template>"
            + "</xsl:stylesheet>", new MemoryResolver()));
    }

    [Fact]
    public void CurrentOutputUriIsTheDocumentBeingWritten()
    {
        // XsltReferenceTests checks it in variables and functions against the Java.
        var resolver = new MemoryResolver();
        var principal = Run(Head + "<xsl:output method='text'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:value-of select='current-output-uri()'/>;"
            + "<xsl:result-document href='a.txt' method='text'><xsl:value-of select='current-output-uri()'/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>", resolver);
        Assert.Equal(BaseOutputUri + ";", principal);
        Assert.Equal("file:/out/a.txt", resolver.Results["file:/out/a.txt"].ToString());
    }

    [Fact]
    public void AnEmptyHrefWritesThePrincipalResultOnce()
    {
        const string twice = Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href=''><a/></xsl:result-document>"
            + "<xsl:result-document><b/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("!XTDE1490", Run(twice, new MemoryResolver(), principalDestination: true));
        const string both = Head + "<xsl:template name='xsl:initial-template'>"
            + "<main/><xsl:result-document href=''><a/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("!XTDE1490", Run(both, new MemoryResolver(), principalDestination: true));
        const string once = Head + "<xsl:output omit-xml-declaration='yes'/><xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='' method='text'><a>text</a></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>";
        Assert.Equal("text", Run(once, new MemoryResolver(), principalDestination: true));
    }

    [Fact]
    public void TheStandardResolverWritesFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sagain-rd-" + Guid.NewGuid().ToString("N"));
        try
        {
            var baseUri = new Uri(Path.Combine(dir, "principal.xml")).AbsoluteUri;
            Run(Head + "<xsl:template name='xsl:initial-template'>"
                + "<xsl:result-document href='sub/a.txt' method='text' encoding='UTF-8'>caf&#xE9;</xsl:result-document>"
                + "</xsl:template></xsl:stylesheet>", null, baseUri);
            var path = Path.Combine(dir, "sub", "a.txt");
            // The file has been closed: it can be opened with no sharing (as Windows requires
            // to delete it).
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
            }
            Assert.Equal("café", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void TheStandardResolverWritesOnlyFileUris() =>
        Assert.StartsWith("!", Run(Head + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:result-document href='http://example.com/a.xml'><a/></xsl:result-document>"
            + "</xsl:template></xsl:stylesheet>", null));
}
