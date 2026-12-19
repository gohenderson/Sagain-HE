// New in the port: tests of the port of net/sf/saxon/lib/EmptySource.java, and of its uses in
// DocumentFn.makeDoc and UseWhenFilter, checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Lib;
using ResourceRequest = Sagain.Lib.ResourceRequest;
using Source = Sagain.Lib.Source;
using StreamSource = Sagain.Lib.StreamSource;

namespace Sagain.Tests.Functions;

public class EmptySourceTests
{
    private static Processor ProcessorReturningEmptyFor(string uri)
    {
        var proc = new Processor();
        proc.Implementation.ResourceResolver = new EmptyResolver(uri);
        return proc;
    }

    [Fact]
    public void ItIsOneStatelessInstance()
    {
        var s = EmptySource.Instance;
        Assert.Same(s, EmptySource.Instance);
        s.SystemId = "urn:x";
        Assert.Null(s.SystemId);
    }

    [Fact]
    public void DocFailsForItAndDocAvailableIsFalse()
    {
        // Java DocumentFn.makeDoc returns null for an EmptySource; Doc.call then raises FODC0002
        // ("Failed to load document"), and DocAvailable answers false.
        var proc = ProcessorReturningEmptyFor("http://example.com/gone.xml");
        var xpath = proc.NewXPathCompiler();
        var e = Assert.Throws<SaxonApiException>(() => xpath.Evaluate("doc('http://example.com/gone.xml')", null));
        Assert.Contains("FODC0002", e.ErrorCode?.ToString() ?? e.Message, StringComparison.Ordinal);
        Assert.Contains("Failed to load document", e.Message, StringComparison.Ordinal);
        Assert.Equal("false", xpath.EvaluateSingle("doc-available('http://example.com/gone.xml')", null)!.ToString());
    }

    [Fact]
    public void DocumentReturnsAnEmptySequenceForIt()
    {
        var proc = ProcessorReturningEmptyFor("http://example.com/gone.xml");
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:output method='text'/>"
                  + "<xsl:template name='xsl:initial-template'>"
                  + "<xsl:value-of select=\"count(document('http://example.com/gone.xml'))\"/>"
                  + "</xsl:template></xsl:stylesheet>";
        var exec = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), "http://example.com/main.xsl"));
        Assert.Equal("0", exec.Load30().CallTemplate(null).ToString());
    }

    [Fact]
    public void AnIncludeOfItIncludesAnEmptyModule()
    {
        // Java UseWhenFilter: an EmptySource is read as an empty xsl:transform.
        var proc = ProcessorReturningEmptyFor("http://example.com/empty.xsl");
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:include href='empty.xsl'/>"
                  + "<xsl:output method='text'/>"
                  + "<xsl:template name='xsl:initial-template'>ok</xsl:template></xsl:stylesheet>";
        var exec = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), "http://example.com/main.xsl"));
        Assert.Equal("ok", exec.Load30().CallTemplate(null).ToString());
    }

    private sealed class EmptyResolver(string uri) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) => request.Uri == uri ? EmptySource.Instance : null;
    }
}
