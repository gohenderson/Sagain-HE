// New in the port: tests of the XSLT compiler, executables, packages and transformers of the
// API, shaped as in SaxonCS's published API (ARCHITECTURE.md, "Sagain.Api"). They import only
// Sagain.Api, as code written for SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Xml;
using Sagain.Api;

namespace Sagain.Tests.Api;

public sealed class SaxonCsXsltTests : IDisposable
{
    private readonly Processor _proc = new(false);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "saxoncs-xslt-" + Guid.NewGuid().ToString("N"));

    private const string Identity =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:template match='/'><out base='{static-base-uri()}' n='{count(//*)}'><xsl:copy-of select='/*'/></out></xsl:template>" +
        "<xsl:template name='main'><g><xsl:value-of select='name(/*)'/></g></xsl:template>" +
        "</xsl:stylesheet>";

    private const string Doc = "<doc><a/></doc>";

    public SaxonCsXsltTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private static MemoryStream Bytes(string s) => new(Encoding.UTF8.GetBytes(s));

    [Fact]
    public void StylesheetsCompileFromStreamsReadersUrisAndXmlReaders()
    {
        var compiler = _proc.NewXsltCompiler();
        compiler.BaseUri = new Uri("http://example.com/base.xsl");
        var fromReader = compiler.Compile(new StringReader(Identity));
        Assert.Contains("base=\"http://example.com/base.xsl\"",
            fromReader.Load30().ApplyTemplates(new StringReader(Doc), new Uri("http://example.com/d.xml")).ToString());

        var fromStream = compiler.Compile(Bytes(Identity), new Uri("http://example.com/stream.xsl"));
        Assert.Contains("http://example.com/stream.xsl", fromStream.Load30().ApplyTemplates(new StringReader(Doc), new Uri("http://example.com/d.xml")).ToString());
        Assert.NotNull(compiler.Compile(Bytes(Identity)));

        var path = Path.Combine(_dir, "s.xsl");
        File.WriteAllText(path, Identity);
        var uri = new Uri(path);
        Assert.Contains(uri.AbsoluteUri, compiler.Compile(uri).Load30().ApplyTemplates(new StringReader(Doc), uri).ToString());
        Assert.Throws<ArgumentException>(() => compiler.Compile(new Uri("s.xsl", UriKind.Relative)));

        using var xr = XmlReader.Create(new StringReader(Identity), null, "http://example.com/xr.xsl");
        Assert.Contains("http://example.com/xr.xsl", compiler.Compile(xr).Load30().ApplyTemplates(new StringReader(Doc), uri).ToString());

        Assert.Same(compiler.UnderlyingCompilerInfo, compiler.GetUnderlyingCompilerInfo());
    }

    [Fact]
    public void AssociatedStylesheetsAreFound()
    {
        var xsl = Path.Combine(_dir, "assoc.xsl");
        File.WriteAllText(xsl, Identity);
        var xml = Path.Combine(_dir, "doc.xml");
        File.WriteAllText(xml, "<?xml-stylesheet type='text/xsl' href='assoc.xsl'?>" + Doc);
        var compiler = _proc.NewXsltCompiler();

        var exec = compiler.CompileAssociatedStylesheet(new Uri(xml), null);
        Assert.Contains("n=\"2\"", exec.Load30().ApplyTemplates(new StringReader(Doc), new Uri(xml)).ToString());

        var node = _proc.NewDocumentBuilder().Build(new Uri(xml));
        Assert.NotNull(compiler.CompileAssociatedStylesheet(node));
        Assert.Throws<SaxonApiException>(() => compiler.CompileAssociatedStylesheet(_proc.NewDocumentBuilder().Build(new StringReader(Doc))));
    }

    [Fact]
    public void TheDefaultCollationCanBeNamed()
    {
        var compiler = _proc.NewXsltCompiler();
        Assert.Null(compiler.DefaultCollationName);
        const string blind = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
        compiler.DefaultCollationName = blind;
        Assert.Equal(blind, compiler.DefaultCollationName);
        // The Java ignores the compiler's default collation (SAXON-BUGS.md); the port uses it
        // where the stylesheet doesn't say.
        var exec = compiler.Compile(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template name='xsl:initial-template'><xsl:value-of select=\"'A' = 'a', default-collation()\"/></xsl:template></xsl:stylesheet>"));
        Assert.Equal("true " + blind, exec.Load30().CallTemplate(null).ToString());
        exec = compiler.Compile(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' " +
            "default-collation='http://www.w3.org/2005/xpath-functions/collation/codepoint'>" +
            "<xsl:template name='xsl:initial-template'><xsl:value-of select=\"'A' = 'a'\"/></xsl:template></xsl:stylesheet>"));
        Assert.Equal("false", exec.Load30().CallTemplate(null).ToString());
        Assert.Throws<InvalidOperationException>(() => compiler.DefaultCollationName = "http://example.com/no-such-collation");
        compiler.DefaultCollationName = null;
        Assert.Null(compiler.DefaultCollationName);
    }

    [Fact]
    public void PackagesCompileFromStreams()
    {
        var compiler = _proc.NewXsltCompiler();
        var pack = compiler.CompilePackage(Bytes(
            "<xsl:package name='http://example.com/p' package-version='1.2' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>"),
            new Uri("http://example.com/p.xsl"));
        Assert.Equal("http://example.com/p", pack.PackageName);
        Assert.Equal("1.2", pack.Version);
        Assert.Same(pack.UnderlyingPreparedPackage, pack.getUnderlyingPreparedPackage());
        Assert.Throws<NotSupportedException>(() => pack.Save(new MemoryStream()));
    }

    [Fact]
    public void Xslt30TransformersReadStreamsReadersAndXmlReaders()
    {
        var exec = _proc.NewXsltCompiler().Compile(new StringReader(Identity));
        var t = exec.Load30();

        var dest = new XdmDestination();
        t.ApplyTemplates(Bytes(Doc), dest);
        Assert.Equal("2", dest.XdmNode!.Children().First().GetAttributeValue("n"));

        dest = new XdmDestination();
        t.ApplyTemplates(new StringReader(Doc), new Uri("http://example.com/d.xml"), dest);
        Assert.Equal("2", dest.XdmNode!.Children().First().GetAttributeValue("n"));

        Assert.Contains("n=\"2\"", t.ApplyTemplates(Bytes(Doc), new Uri("http://example.com/d2.xml")).ToString());

        using (var xr = XmlReader.Create(new StringReader(Doc)))
        {
            Assert.Contains("<a/>", t.ApplyTemplates(xr).ToString());
        }

        var writer = new StringWriter();
        var serializer = _proc.NewSerializer(writer);
        exec.Load30().Transform(Bytes(Doc), new Uri("http://example.com/d3.xml"), serializer);
        Assert.Contains("<out", writer.ToString());
    }

    [Fact]
    public void Xslt30TransformersHaveSaxonCsProperties()
    {
        var exec = _proc.NewXsltCompiler().Compile(new StringReader(Identity));
        var t = exec.Load30();
        var doc = _proc.NewDocumentBuilder().Build(new StringReader(Doc));
        t.GlobalContextItem = doc;
        Assert.Same(doc.UnderlyingValue, t.GlobalContextItem!.UnderlyingValue);
        Assert.Equal("doc", t.CallTemplate(new QName("main")).ToString().Replace("<g>", "").Replace("</g>", ""));

        t.BaseOutputURI = "http://example.com/out.xml";
        Assert.Equal("http://example.com/out.xml", t.BaseOutputURI);
        Assert.Same(t.UnderlyingController, t.GetUnderlyingController);

        t.SchemaValidationMode = SchemaValidationMode.None;
        Assert.Throws<NotSupportedException>(() => t.SchemaValidationMode = SchemaValidationMode.Strict);

        var trace = new StringWriter();
        var traced = _proc.NewXsltCompiler().Compile(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template name='xsl:initial-template'><xsl:value-of select=\"trace(1, 'traced')\"/></xsl:template></xsl:stylesheet>")).Load30();
        traced.TraceFunctionDestination = trace;
        Assert.Same(trace, traced.TraceFunctionDestination);
        traced.CallTemplate(null);
        Assert.Contains("traced", trace.ToString());
    }

    [Fact]
    public void XsltTransformersRunOverStreamsAndReaders()
    {
        var exec = _proc.NewXsltCompiler().Compile(new StringReader(Identity));
        var t = exec.Load();
        Assert.Same(t.UnderlyingController, t.Implementation);
        Assert.Same(t, t.UnderlyingDestination);

        t.SetInputTextReader(new StringReader(Doc), new Uri("http://example.com/d.xml"));
        var dest = new XdmDestination();
        t.Run(dest);
        Assert.Same(dest, t.Destination);
        Assert.Equal("2", dest.XdmNode!.Children().First().GetAttributeValue("n"));

        t = exec.Load();
        t.SetInputStream(Bytes(Doc), new Uri("http://example.com/d.xml"));
        t.BaseOutputUri = new Uri("http://example.com/out.xml");
        Assert.Equal(new Uri("http://example.com/out.xml"), t.BaseOutputUri);
        var raw = new RawDestination();
        t.Destination = raw;
        t.Run();
        Assert.Contains("n=\"2\"", raw.XdmValue.ToString());
    }

    [Fact]
    public void ExecutablesHaveSaxonCsMethods()
    {
        var exec = _proc.NewXsltCompiler().Compile(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:strip-space elements='*'/></xsl:stylesheet>"));
        var policy = exec.getWhitespaceStrippingPolicy();
        Assert.NotSame(WhitespacePolicy.Unspecified, policy);
        var builder = _proc.NewDocumentBuilder();
        builder.WhitespacePolicy = policy;
        Assert.Single(builder.Build(new StringReader("<r> <a/> </r>")).Children().First().Children());
        Assert.Empty(exec.GetGlobalParameters());
        var explained = new StringWriter();
        exec.Explain(_proc.NewSerializer(explained));
        Assert.Contains("<stylesheet", explained.ToString(), StringComparison.Ordinal);
    }
}
