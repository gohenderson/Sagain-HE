// New in the port: tests of ResourceRequest.Resolve with a fragment identifier (Java's IDFilter
// through an AugmentedSource), and of xsl:include and xsl:import of a stylesheet module embedded
// in another document (XSLT 3.0 section 3.12, as the W3C tests include-0102 and include-0103).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Tests.Style;

public class ResourceRequestTests
{
    // A document with a stylesheet module inside it, found by its xml:id.
    private const string Container =
        "<root><other xml:id='other'>no</other>"
        + "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xml:id='embedded'>"
        + "<xsl:template name='x'>found it</xsl:template></xsl:stylesheet></root>";

    // Serves the text for any URI that is the given path (with "file:/" or "file:///" in
    // front), with or without a fragment identifier.
    private sealed class Supplier(string path, string text) : IResourceResolver
    {
        public List<string?> Requested { get; } = [];

        public Source? Resolve(ResourceRequest request)
        {
            Requested.Add(request.RelativeUri);
            return request.Uri is not null && request.Uri.Split('#')[0].TrimStart("file:/".ToCharArray()) == path
                ? new StreamSource(new StringReader(text), "file:///" + path)
                : null;
        }
    }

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

    private static string Run(string href, out string? errorMessage)
    {
        var config = new Configuration();
        var first = new FirstError();
        errorMessage = null;
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:include href='" + href + "'/>"
                  + "<xsl:template name='xsl:initial-template'><a><xsl:call-template name='x'/></a></xsl:template>"
                  + "</xsl:stylesheet>";
        try
        {
            var info = new CompilerInfo(config)
            {
                ErrorReporter = first,
                ResourceResolver = new Supplier("t/m.xml", Container),
            };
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
            errorMessage = first.Error?.Message;
            return "!" + e.ErrorCodeQName?.LocalPart;
        }
    }

    [Fact]
    public void AFragmentIdentifierAddsAnIdFilter()
    {
        var supplier = new Supplier("t/m.xml", Container);
        var request = new ResourceRequest { RelativeUri = "m.xml#embedded", Uri = "file:///t/m.xml#embedded" };
        var source = Assert.IsType<AugmentedSource>(request.Resolve(supplier));
        Assert.IsType<StreamSource>(source.ContainedSource);
        Assert.Single(source.Filters);
        Assert.Equal("file:///t/m.xml", source.SystemId);
        // As in the Java, each resolver is passed the request as it was, fragment and all.
        Assert.Equal(["m.xml#embedded"], supplier.Requested);
    }

    [Fact]
    public void WithoutAFragmentIdentifierTheSourceIsAsResolved()
    {
        var request = new ResourceRequest { RelativeUri = "m.xml", Uri = "file:///t/m.xml" };
        Assert.IsType<StreamSource>(request.Resolve(new Supplier("t/m.xml", Container)));
    }

    [Fact]
    public void MakeAugmentedSourceKeepsAnAugmentedSource()
    {
        var a = AugmentedSource.MakeAugmentedSource(new StreamSource(new StringReader("<a/>"), "file:///a.xml"));
        Assert.Same(a, AugmentedSource.MakeAugmentedSource(a));
    }

    [Fact]
    public void AStylesheetCanIncludeAModuleEmbeddedInAnotherDocument()
    {
        Assert.Contains("<a>found it</a>", Run("m.xml#embedded", out var error), StringComparison.Ordinal);
        Assert.Null(error);
    }

    [Fact]
    public void AnIncludeOfAnIdThatIsNotThereIsAStaticError()
    {
        // IDFilter reports SXXP0003, which an xsl:include makes XTSE0165.
        Assert.Equal("!XTSE0165", Run("m.xml#missing", out var error));
        Assert.Contains("ID not found: missing", error, StringComparison.Ordinal);
    }

    [Fact]
    public void AnIncludeOfAnElementThatIsNotAStylesheetIsAStaticError()
    {
        // The element is taken as a simplified stylesheet, which needs an xsl:version.
        Assert.StartsWith("!", Run("m.xml#other", out var error), StringComparison.Ordinal);
        Assert.Contains("does not appear to be a stylesheet", error, StringComparison.Ordinal);
    }
}
