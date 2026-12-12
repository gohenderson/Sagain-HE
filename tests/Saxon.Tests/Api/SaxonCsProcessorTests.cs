// New in the port: tests of the constants, enums, Processor and DocumentBuilder of the API,
// shaped as in SaxonCS's published API (ARCHITECTURE.md, "Saxon.Api"). They import only
// Saxon.Api, as code written for SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Xml;
using Saxon.Api;

namespace Saxon.Tests.Api;

public class SaxonCsProcessorTests
{
    private readonly Processor _proc = new(false);

    private XdmNode Parse(string xml, DocumentBuilder? builder = null) =>
        (builder ?? _proc.NewDocumentBuilder()).Build(new StringReader(xml));

    [Fact]
    public void FeaturesSetAndGetProperties()
    {
        Assert.Equal(Saxon.Lib.Feature.LineNumbering.Code, Feature.LINE_NUMBERING.Code);
        Assert.Equal(FeatureKeys.LINE_NUMBERING, Feature.LINE_NUMBERING.ToString());
        Assert.Equal("http://saxon.sf.net/feature/linenumbering", FeatureKeys.LINE_NUMBERING);

        _proc.SetProperty(Feature.LINE_NUMBERING, true);
        Assert.Equal(true, _proc.GetProperty(Feature.LINE_NUMBERING));
        Assert.Equal("true", _proc.GetProperty(FeatureKeys.LINE_NUMBERING));
        _proc.SetProperty(FeatureKeys.LINE_NUMBERING, "false");
        Assert.Equal(false, _proc.GetProperty(Feature.LINE_NUMBERING));

        _proc.SetProperty(Feature.DEFAULT_COLLATION, "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive");
        Assert.Equal("true", _proc.NewXPathCompiler().EvaluateSingle("'A' = 'a'", null)!.ToString());
        Assert.Throws<ArgumentException>(() => _proc.SetProperty("http://saxon.sf.net/feature/no-such-thing", "x"));
    }

    [Fact]
    public void NamespaceConstantsHaveSaxonCsNames()
    {
        Assert.Equal("http://www.w3.org/2005/xpath-functions", NamespaceConstant.FN);
        Assert.Equal("http://www.w3.org/2005/xpath-functions/map", NamespaceConstant.MAP);
        Assert.Equal("http://www.w3.org/1999/XSL/Transform", NamespaceConstant.XSLT);
        Assert.Equal("", NamespaceConstant.NULL);
        Assert.True(NamespaceConstant.IsReserved(NamespaceConstant.FN));
        Assert.False(NamespaceConstant.IsReserved("http://example.com/"));
        Assert.True(NamespaceConstant.IsReservedInQuery31(NamespaceConstant.XQUERY));
    }

    [Fact]
    public void HostLanguagesHaveSaxonCsNames()
    {
        Assert.Equal(
            ["UNKNOWN", "XSLT", "XQUERY", "XML_SCHEMA", "XPATH", "XSLT_PATTERN"],
            Enum.GetNames(typeof(HostLanguage)));
        var errors = new List<Error>();
        var compiler = _proc.NewXQueryCompiler();
        compiler.ErrorReporter = errors.Add;
        Assert.Throws<SaxonApiException>(() => compiler.Compile("1 +"));
        // As in the Java, an error outside XSLT reports XPATH
        Assert.Equal(HostLanguage.XPATH, errors[0].HostLanguage);
    }

    [Fact]
    public void TheTreeModelPicksTheTree()
    {
        var builder = _proc.NewDocumentBuilder();
        Assert.Equal(TreeModel.TinyTree, builder.TreeModel);
        builder.TreeModel = TreeModel.LinkedTree;
        Assert.Equal(TreeModel.LinkedTree, builder.TreeModel);
        Assert.IsType<Saxon.Tree.Linked.DocumentImpl>(Parse("<a/>", builder).Implementation);
        builder.TreeModel = TreeModel.TinyTreeCondensed;
        Assert.IsType<Saxon.Tree.Tiny.TinyDocumentImpl>(Parse("<a/>", builder).Implementation);

        // Unspecified: the configuration's default
        _proc.SetProperty(Feature.TREE_MODEL_NAME, "linkedTree");
        builder.TreeModel = TreeModel.Unspecified;
        Assert.IsType<Saxon.Tree.Linked.DocumentImpl>(Parse("<a/>", builder).Implementation);

        var dest = new XdmDestination { TreeModel = TreeModel.LinkedTree };
        _proc.WriteXdmValue(Parse("<a/>"), dest);
        Assert.IsType<Saxon.Tree.Linked.DocumentImpl>(dest.XdmNode!.Implementation);
        Assert.Equal(TreeModel.LinkedTree, dest.TreeModel);
    }

    [Fact]
    public void WhitespacePoliciesStripWhitespace()
    {
        const string xml = "<r> <a> </a> <b> </b> </r>";
        var builder = _proc.NewDocumentBuilder();
        Assert.Same(WhitespacePolicy.Unspecified, builder.WhitespacePolicy);
        Assert.Equal(5, Parse(xml, builder).Children().First().Children().Count());

        builder.WhitespacePolicy = WhitespacePolicy.StripAll;
        Assert.Empty(Parse(xml, builder).Children().First().Children(n => n.NodeKind == XdmNodeKind.Text));
        Assert.NotNull(WhitespacePolicy.StripAll.Implementation);

        builder.WhitespacePolicy = WhitespacePolicy.PreserveAll;
        Assert.Equal(5, Parse(xml, builder).Children().First().Children().Count());

        builder.WhitespacePolicy = WhitespacePolicy.MakeCustomPolicy(q => q.LocalName == "a");
        var r = Parse(xml, builder).Children().First();
        Assert.Empty(r.Children(n => n.NodeName?.LocalName == "a").Single().Children());
        Assert.Single(r.Children(n => n.NodeName?.LocalName == "b").Single().Children());

        var pack = _proc.NewXsltCompiler().CompilePackage(new Saxon.Lib.StreamSource(new StringReader(
            "<xsl:package version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:strip-space elements='b'/></xsl:package>"),
            "http://example.com/p.xsl"));
        builder.WhitespacePolicy = new WhitespacePolicy(pack);
        r = Parse(xml, builder).Children().First();
        Assert.Single(r.Children(n => n.NodeName?.LocalName == "a").Single().Children());
        Assert.Empty(r.Children(n => n.NodeName?.LocalName == "b").Single().Children());
    }

    [Fact]
    public void SchemaValidationNeedsAnotherEdition()
    {
        var builder = _proc.NewDocumentBuilder();
        Assert.Equal(SchemaValidationMode.Unspecified, builder.SchemaValidationMode);
        builder.SchemaValidationMode = SchemaValidationMode.Preserve;
        builder.SchemaValidationMode = SchemaValidationMode.None;
        Assert.Equal(SchemaValidationMode.None, builder.SchemaValidationMode);
        Assert.Throws<NotSupportedException>(() => builder.SchemaValidationMode = SchemaValidationMode.Strict);
        Assert.Throws<NotSupportedException>(() => builder.SchemaValidationMode = SchemaValidationMode.Lax);

        builder.TopLevelElementName = new QName("other");
        Assert.Equal("r", Parse("<r/>", builder).Children().First().NodeName!.LocalName);
    }

    [Fact]
    public void ParseErrorsGoToTheDocumentBuildersReporter()
    {
        var errors = new List<Error>();
        var builder = _proc.NewDocumentBuilder();
        builder.ErrorReporter = errors.Add;
        Assert.Throws<SaxonApiException>(() => Parse("<r>", builder));
        var e = Assert.Single(errors);
        Assert.False(e.IsWarning);
        Assert.Equal("SXXP0003", e.ErrorCode!.LocalName);
    }

    [Fact]
    public void TheDocumentBuildersResolversFindTheDocument()
    {
        var uri = new Uri("http://example.com/doc.xml");
        var builder = _proc.NewDocumentBuilder();
        var requests = new List<ResourceRequest>();
        builder.XmlDocumentResolver = request =>
        {
            requests.Add(request);
            return new TextResource("<from-resolver/>", request.Uri);
        };
        var doc = builder.Build(uri);
        Assert.Equal("from-resolver", doc.Children().First().NodeName!.LocalName);
        Assert.Equal(uri, doc.BaseUri);
        Assert.Equal(ResourceRequest.XML_NATURE, Assert.Single(requests).Nature);

        builder.XmlDocumentResolver = _ => new NodeResource(Parse("<a-node/>"));
        Assert.Equal("a-node", builder.Build(uri).Children().First().NodeName!.LocalName);

        builder.XmlDocumentResolver = _ => null;
        builder.XmlResolver = new StringResolver("<from-xml-resolver/>");
        doc = builder.Build(uri);
        Assert.Equal("from-xml-resolver", doc.Children().First().NodeName!.LocalName);
        Assert.Equal(uri, doc.BaseUri);
    }

    private sealed class StringResolver(string xml) : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, System.Type? ofObjectToReturn) =>
            new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
    }

    [Fact]
    public void GlobalParametersHaveTheirDetails()
    {
        var exec = _proc.NewXsltCompiler().Compile(new Saxon.Lib.StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema'>\n" +
            "<xsl:param name='n' as='xs:integer+' required='yes'/>\n<xsl:param name='s' select='\"x\"'/></xsl:stylesheet>"),
            "http://example.com/s.xsl"));
        var n = exec.GetGlobalParameters()[new QName("n")];
        Assert.True(n.Required);
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}integer+", n.DeclaredType.ToString());
        Assert.Equal(XdmSequenceType.ONE_OR_MORE, n.DeclaredType.OccurrenceIndicator);
        Assert.Equal(2, n.Location!.LineNumber);
        Assert.False(exec.GetGlobalParameters()[new QName("s")].Required);
    }

    [Fact]
    public void CommandExitExceptionsCarryTheirCode()
    {
        Saxon.Api.CommandExitException e = new Saxon.CommandExitException(2, "stop");
        Assert.Equal(2, e.getCode());
        Assert.Equal(2, e.Code);
        Assert.Equal("stop", e.Message);
        Assert.Equal(1, new Saxon.Api.CommandExitException("x").getCode());
    }

    [Fact]
    public void EachCommandExitConstructorGivesTheJavasCodeAndMessage()
    {
        var cause = new InvalidOperationException("cause");
        Assert.Equal((1, ""), Of(new Saxon.CommandExitException()));
        Assert.Equal((3, ""), Of(new Saxon.CommandExitException(3)));
        Assert.Equal((4, "four"), Of(new Saxon.CommandExitException(4, "four")));
        Assert.Equal((1, "one"), Of(new Saxon.CommandExitException("one")));
        var withCause = new Saxon.CommandExitException("why", cause);
        Assert.Equal((1, "why"), Of(withCause));
        Assert.Same(cause, withCause.InnerException);

        static (int, string) Of(Saxon.CommandExitException e) => (e.Code, e.Message);
    }

    [Fact]
    public void TheProcessorDescribesItself()
    {
        Assert.Equal("HE", _proc.Edition);
        Assert.Equal("13.1", _proc.ProductVersion);
        Assert.Contains("13.1", _proc.ProductTitle);
        Assert.Equal(1.0m, _proc.XmlVersion);
        Assert.Throws<NotSupportedException>(() => _proc.XmlVersion = 1.1m);
        Assert.IsType<Saxon.Configuration>(_proc.Implementation);
        Assert.Throws<NotSupportedException>(() => new Processor(new MemoryStream()));
        Assert.Throws<NotSupportedException>(() => new Processor(new MemoryStream(), new Uri("file:///c.xml")));
    }

    [Fact]
    public void TheErrorWriterGetsTraceOutput()
    {
        var writer = new StringWriter();
        _proc.ErrorWriter = writer;
        Assert.Same(writer, _proc.ErrorWriter);
        _proc.NewXPathCompiler().Evaluate("trace(1, 'here')", null);
        Assert.Contains("here", writer.ToString());
    }

    [Fact]
    public void CollationsComeFromCompareInfo()
    {
        var uri = new Uri("http://example.com/collation/ignore-case");
        _proc.DeclareCollation(uri, CultureInfo.InvariantCulture.CompareInfo, CompareOptions.IgnoreCase);
        var xpath = _proc.NewXPathCompiler();
        Assert.Equal("true", xpath.EvaluateSingle("compare('ABC', 'abc', '" + uri + "') = 0", null)!.ToString());
        Assert.Throws<ArgumentException>(() => _proc.DeclareCollation(
            new Uri("http://www.w3.org/2005/xpath-functions/collation/codepoint"), CultureInfo.InvariantCulture.CompareInfo, CompareOptions.None));
    }

    [Fact]
    public void TypesAndSystemFunctionsCanBeLookedUp()
    {
        Assert.Same(XdmAtomicType.Integer, _proc.ParseItemType("xs:integer"));
        var st = _proc.ParseSequenceType("element(a)*");
        Assert.Equal(XdmSequenceType.ZERO_OR_MORE, st.OccurrenceIndicator);
        Assert.Equal("element(Q{}a)*", st.ToString());
        Assert.Throws<SaxonApiException>(() => _proc.ParseSequenceType("xs:integer+++"));

        var concat = _proc.GetSystemFunction(new QName(NamespaceConstant.FN, "concat"), 2)!;
        Assert.Equal("ab", concat.Invoke([new XdmAtomicValue("a"), new XdmAtomicValue("b")], _proc).ToString());
        Assert.Null(_proc.GetSystemFunction(new QName(NamespaceConstant.FN, "concat"), 0));
    }

    [Fact]
    public void ExtensionFunctionsCanBeFuncs()
    {
        var name = new QName("http://example.com/f", "twice");
        _proc.RegisterExtensionFunction(name, _proc.ParseItemType("function(xs:integer) as xs:integer"),
            args => new XdmAtomicValue(((XdmAtomicValue)args[0]).AsLong() * 2));
        var xpath = _proc.NewXPathCompiler();
        xpath.DeclareNamespace("f", "http://example.com/f");
        Assert.Equal("42", xpath.EvaluateSingle("f:twice(21)", null)!.ToString());
        Assert.Throws<ArgumentException>(() => _proc.RegisterExtensionFunction(name, XdmAtomicType.Integer, args => args[0]));
    }

    [Fact]
    public void FileExtensionsAndCatalogsCanBeSet()
    {
        _proc.RegisterFileExtension("thing", "application/xml");
        Assert.Equal("application/xml", _proc.GetMediaTypeForFileExtension("thing"));
        Assert.Throws<SaxonApiException>(() => _proc.SetCatalogFiles(["/no/such/catalog.xml"]));
    }
}
