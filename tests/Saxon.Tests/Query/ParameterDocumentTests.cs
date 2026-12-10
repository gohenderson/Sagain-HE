// New in the port: tests of XQuery's "declare option output:parameter-document"
// (XQueryParser.parseOutputDeclaration), with serialization parameter documents in files. The
// answers were checked against Saxon-HE 13.1's Java, which the reference queries can't do, as
// they have no files to read.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Saxon.Api;
using Saxon.Query;
using Saxon.Trans;

namespace Saxon.Tests.Query;

public sealed class ParameterDocumentTests : IDisposable
{
    private readonly Configuration _config = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "xsltsharp-paramdocs-" + Guid.NewGuid().ToString("N"));

    public ParameterDocumentTests()
    {
        Directory.CreateDirectory(_dir);
        Write("params.xml", """
            <serialization-parameters xmlns="http://www.w3.org/2010/xslt-xquery-serialization">
              <omit-xml-declaration value="yes"/>
              <indent value="no"/>
              <use-character-maps>
                <character-map character="x" map-string="[X]"/>
              </use-character-maps>
            </serialization-parameters>
            """);
        Write("method-text.xml", """
            <serialization-parameters xmlns="http://www.w3.org/2010/xslt-xquery-serialization">
              <method value="text"/>
            </serialization-parameters>
            """);
        Write("bad.xml", """
            <serialization-parameters xmlns="http://www.w3.org/2010/xslt-xquery-serialization">
              <indent value="perhaps"/>
            </serialization-parameters>
            """);
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text);

    private string BaseUri => new Uri(Path.Combine(_dir, "query.xq")).AbsoluteUri;

    // Compiles the query with a base URI in the folder, and serializes its result as its
    // prolog says.
    private string Serialize(string query)
    {
        var sqc = new StaticQueryContext(_config) { WarningHandler = (message, code, location) => { }, BaseUri = BaseUri };
        var exp = sqc.CompileQuery(query);
        var exec = exp.Executable;
        var pipe = _config.MakePipelineConfiguration();
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var serializer = new Processor(_config).NewSerializer(writer);
        exp.Run(new DynamicQueryContext(_config), serializer.GetReceiver(pipe, exec.PrimarySerializationProperties));
        return writer.ToString();
    }

    [Fact]
    public void TheParametersAndCharacterMapOfTheDocumentAreUsed()
    {
        var result = Serialize("""
            declare namespace output = "http://www.w3.org/2010/xslt-xquery-serialization";
            declare option output:parameter-document "params.xml";
            <a>xyz</a>
            """);
        Assert.Equal("<a>[X]yz</a>", result);
    }

    [Fact]
    public void AnOutputDeclarationInTheQueryWinsOverTheDocument()
    {
        // The document's parameters are the defaults of the query's own, whichever comes first.
        var result = Serialize("""
            declare namespace output = "http://www.w3.org/2010/xslt-xquery-serialization";
            declare option output:method "xml";
            declare option output:parameter-document "method-text.xml";
            <a>xyz</a>
            """);
        Assert.StartsWith("<?xml", result, StringComparison.Ordinal);
        Assert.EndsWith("<a>xyz</a>", result, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDocumentsParametersApplyWhenTheQueryHasNone()
    {
        var result = Serialize("""
            declare namespace output = "http://www.w3.org/2010/xslt-xquery-serialization";
            declare option output:parameter-document "method-text.xml";
            <a>xyz</a>
            """);
        Assert.Equal("xyz", result);
    }

    [Fact]
    public void TwoParameterDocumentsAreAnError()
    {
        var e = Assert.Throws<XPathException>(() => Serialize("""
            declare namespace output = "http://www.w3.org/2010/xslt-xquery-serialization";
            declare option output:parameter-document "params.xml";
            declare option output:parameter-document "method-text.xml";
            1
            """));
        Assert.Equal("XQST0110", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void AnInvalidParameterValueInTheDocumentIsAnError()
    {
        var e = Assert.Throws<XPathException>(() => Serialize("""
            declare namespace output = "http://www.w3.org/2010/xslt-xquery-serialization";
            declare option output:parameter-document "bad.xml";
            1
            """));
        Assert.Equal("SEPM0017", e.ErrorCodeQName?.LocalPart);
    }
}
