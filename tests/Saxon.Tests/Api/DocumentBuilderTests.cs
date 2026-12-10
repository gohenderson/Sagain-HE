// New in the port: tests of DocumentBuilder.Build for a Uri, a Stream, a TextReader and an
// XmlReader, the overloads SaxonCS has and the Java's s9api doesn't.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Xml;
using Saxon.Api;
using static Saxon.Api.Streams.Steps;

namespace Saxon.Tests.Api;

public sealed class DocumentBuilderTests : IDisposable
{
    private readonly Processor _proc = new(false);
    private readonly string _dir = Directory.CreateDirectory(
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saxon-builder-" + Guid.NewGuid())).FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private string Eval(string xpath, XdmNode doc) => _proc.NewXPathCompiler().EvaluateSingle(xpath, doc)!.ToString();

    private static MemoryStream Utf8(string xml) => new(Encoding.UTF8.GetBytes(xml));

    [Fact]
    public void ADocumentIsBuiltFromAUri()
    {
        var path = System.IO.Path.Combine(_dir, "a.xml");
        File.WriteAllText(path, "<a><b/></a>");
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/ignored.xml");
        var doc = b.Build(new Uri(path));
        Assert.Single(doc.Select(Descendant("b")));
        Assert.Equal(new Uri(path), doc.BaseUri);
        Assert.Equal(new Uri(path), doc.DocumentUri);
    }

    [Fact]
    public void AUrisFragmentIsIgnored()
    {
        var path = System.IO.Path.Combine(_dir, "a.xml");
        File.WriteAllText(path, "<a/>");
        var doc = _proc.NewDocumentBuilder().Build(new Uri(new Uri(path).AbsoluteUri + "#x"));
        Assert.Equal(new Uri(path), doc.BaseUri);
    }

    [Fact]
    public void ARelativeUriIsRefused()
    {
        Assert.Throws<ArgumentException>(() => _proc.NewDocumentBuilder().Build(new Uri("a.xml", UriKind.Relative)));
    }

    [Fact]
    public void AMissingFileIsASaxonApiException()
    {
        var e = Assert.Throws<SaxonApiException>(() => _proc.NewDocumentBuilder().Build(new Uri(System.IO.Path.Combine(_dir, "none.xml"))));
        Assert.Equal("SXXP0003", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void ADocumentIsBuiltFromAStreamWhichStaysOpen()
    {
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/s.xml");
        using var input = Utf8("<?xml version='1.0' encoding='UTF-8'?><a>é</a>");
        var doc = b.Build(input);
        Assert.Equal("é", doc.StringValue);
        Assert.Equal(new Uri("http://example.com/s.xml"), doc.BaseUri);
        Assert.True(input.CanRead);
    }

    [Fact]
    public void AStreamDocumentHasNoBaseUriUnlessTheBuilderHasOne()
    {
        // As the Java's build(new StreamSource(stream)); SaxonCS's documentation says it takes
        // the current directory (ARCHITECTURE.md, "Differences").
        var doc = _proc.NewDocumentBuilder().Build(Utf8("<a/>"));
        Assert.True(string.IsNullOrEmpty(doc.BaseUri?.ToString()));
    }

    [Fact]
    public void ADocumentIsBuiltFromATextReader()
    {
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/t.xml");
        using var input = new StringReader("<a>t</a>");
        var doc = b.Build(input);
        Assert.Equal("t", doc.StringValue);
        Assert.Equal(new Uri("http://example.com/t.xml"), doc.BaseUri);
        Assert.Equal(-1, input.Peek());
    }

    [Fact]
    public void ABadDocumentIsASaxonApiException()
    {
        var e = Assert.Throws<SaxonApiException>(() => _proc.NewDocumentBuilder().Build(new StringReader("<a>")));
        Assert.Equal("SXXP0003", e.ErrorCode?.LocalName);
        e = Assert.Throws<SaxonApiException>(() => _proc.NewDocumentBuilder().Build(Utf8("<a></b>")));
        Assert.Equal("SXXP0003", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void ADocumentIsBuiltFromAnXmlReader()
    {
        using var reader = XmlReader.Create(new StringReader("<a x='1'><!--c--><b>t</b></a>"), null, "http://example.com/r.xml");
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/builder.xml");
        var doc = b.Build(reader);
        Assert.Equal("1", Eval("string(a/@x)", doc));
        Assert.Equal("comment element", Eval("string-join(a/node() ! (if (. instance of comment()) then 'comment' else 'element'), ' ')", doc));
        Assert.Equal("t", doc.StringValue);
        Assert.Equal(new Uri("http://example.com/r.xml"), doc.BaseUri);
    }

    [Fact]
    public void AnXmlReaderWithNoBaseUriTakesTheBuilders()
    {
        using var reader = XmlReader.Create(new StringReader("<a/>"));
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/builder.xml");
        Assert.Equal(new Uri("http://example.com/builder.xml"), b.Build(reader).BaseUri);
    }

    [Fact]
    public void AnXmlReadersEntityReferencesAreExpanded()
    {
        const string xml = "<!DOCTYPE a [<!ENTITY e '<b>x</b>'>]><a>&e;</a>";
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        Assert.Equal("x", Eval("string(a/b)", _proc.NewDocumentBuilder().Build(reader)));
    }

    [Fact]
    public void TheBuildersSettingsApplyToAnXmlReader()
    {
        using var reader = XmlReader.Create(new StringReader("<a>\n  <b/>\n</a>"));
        var b = _proc.NewDocumentBuilder();
        b.WhitespaceStrippingPolicy = WhitespaceStrippingPolicy.All;
        b.LineNumbering = true;
        var doc = b.Build(reader);
        Assert.Equal("0", Eval("count(//text())", doc));
        Assert.Equal(2, doc.Select(Descendant("b")).AsNode().LineNumber);
    }

    [Fact]
    public void ABadXmlReaderDocumentIsASaxonApiException()
    {
        using var reader = XmlReader.Create(new StringReader("<a><b></a>"));
        var e = Assert.Throws<SaxonApiException>(() => _proc.NewDocumentBuilder().Build(reader));
        Assert.Equal("SXXP0003", e.ErrorCode?.LocalName);
    }
}
