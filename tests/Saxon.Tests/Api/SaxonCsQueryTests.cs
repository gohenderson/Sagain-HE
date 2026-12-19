// New in the port: tests of the XPath and XQuery compilers and evaluators, the serializer, the
// JSON builder, the destinations and the extension functions of the API, shaped as in SaxonCS's
// published API (ARCHITECTURE.md, "Sagain.Api"). They import only Sagain.Api, as code written for
// SaxonCS does.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;

namespace Sagain.Tests.Api;

public class SaxonCsQueryTests
{
    private readonly Processor _proc = new(false);

    [Fact]
    public void XPathCompilersHaveSaxonCsMembers()
    {
        var xpath = _proc.NewXPathCompiler();
        Assert.Equal("3.1", xpath.XPathLanguageVersion);
        xpath.XPathLanguageVersion = "3.0";
        Assert.Equal("3.0", xpath.XPathLanguageVersion);

        xpath.ContextItemType = XdmAtomicType.Integer;
        Assert.Same(XdmAtomicType.Integer, xpath.ContextItemType);
        Assert.Throws<SaxonApiException>(() => xpath.Compile(". + 1").Load().Also(s => s.ContextItem = new XdmAtomicValue("x")).Evaluate());

        xpath.DeclareNamespace("p", "http://example.com/p");
        xpath.DeclareNamespace("", "http://example.com/default");
        Assert.Equal("http://example.com/p", xpath.GetNamespaceURI("p:local", false));
        Assert.Equal("http://example.com/default", xpath.GetNamespaceURI("local", true));
        Assert.Equal("", xpath.GetNamespaceURI("local", false));
        Assert.Null(xpath.GetNamespaceURI("q:local", false));
    }

    [Fact]
    public void XsltFunctionLibrariesCanBeAddedToXPath()
    {
        var pack = _proc.NewXsltCompiler().CompilePackage(new MemoryStream(Encoding.UTF8.GetBytes(
            "<xsl:package name='http://example.com/lib' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' " +
            "xmlns:f='http://example.com/f' xmlns:xs='http://www.w3.org/2001/XMLSchema'>" +
            "<xsl:function name='f:double' as='xs:integer' visibility='public'><xsl:param name='n' as='xs:integer'/><xsl:sequence select='$n * 2'/></xsl:function>" +
            "<xsl:function name='f:hidden' as='xs:integer' visibility='private'><xsl:sequence select='0'/></xsl:function>" +
            "</xsl:package>")), new Uri("http://example.com/lib.xsl"));
        var xpath = _proc.NewXPathCompiler();
        xpath.AddXsltFunctionLibrary(pack);
        xpath.DeclareNamespace("f", "http://example.com/f");
        Assert.Equal("42", xpath.EvaluateSingle("f:double(21)", null)!.ToString());
        Assert.Throws<SaxonApiException>(() => xpath.Compile("f:hidden()"));
    }

    [Fact]
    public void XPathExecutablesDescribeTheirVariables()
    {
        var xpath = _proc.NewXPathCompiler();
        xpath.DeclareVariable(new QName("a"), XdmAtomicType.Integer, OccurrenceIndicator.OneOrMore);
        xpath.DeclareVariable(new QName("b"));
        var exec = xpath.Compile("$a, $b");
        Assert.Equal(XdmSequenceType.ONE_OR_MORE, exec.GetRequiredCardinalityForVariable(new QName("a")));
        Assert.Equal(XdmSequenceType.ZERO_OR_MORE, exec.GetRequiredCardinalityForVariable(new QName("b")));
        var names = new List<QName>();
        var e = exec.EnumerateExternalVariables();
        while (e.MoveNext())
        {
            names.Add((QName)e.Current!);
        }
        Assert.Equal(["a", "b"], names.Select(n => n.LocalName).OrderBy(n => n, StringComparer.Ordinal));
        var selector = exec.Load();
        Assert.Same(selector.UnderlyingXPathContext, selector.Implementation);
    }

    [Fact]
    public void XQueryCompilersHaveSaxonCsMembers()
    {
        var xq = _proc.NewXQueryCompiler();
        Assert.Equal("3.1", xq.XQueryLanguageVersion);
        Assert.False(xq.StreamingEnabled);
        Assert.Throws<NotSupportedException>(() => xq.StreamingEnabled = true);
        xq.DefaultCollationName = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
        Assert.Equal("true", xq.Compile("'A' = 'a'").Load().EvaluateSingle()!.ToString());
        xq.ContextItemType = XdmAtomicType.String;
        Assert.Same(XdmAtomicType.String, xq.ContextItemType);
    }

    [Fact]
    public void QueriesDescribeTheirExternalVariables()
    {
        var exec = _proc.NewXQueryCompiler().Compile(
            "declare variable $n as xs:integer external;\ndeclare variable $s external := 'x'; $n, $s");
        var vars = exec.GetExternalVariables();
        Assert.True(vars[new QName("n")].Required);
        Assert.Equal(XdmSequenceType.ONE, vars[new QName("n")].DeclaredType.OccurrenceIndicator);
        Assert.False(vars[new QName("s")].Required);
        Assert.Same(_proc, exec.Processor);
    }

    [Fact]
    public void XQueryEvaluatorsHaveSaxonCsMembers()
    {
        var eval = _proc.NewXQueryCompiler().Compile("., trace(1, 'traced')").Load();
        Assert.Same(_proc, eval.Processor);
        eval.ContextItem = new XdmAtomicValue("ctx");
        Assert.Equal("ctx", eval.ContextItem!.ToString());
        var trace = new StringWriter();
        eval.TraceFunctionDestination = trace;
        Assert.Same(trace, eval.TraceFunctionDestination);
        Assert.Equal(2, eval.Evaluate().Count);
        Assert.Contains("traced", trace.ToString());

        eval.SchemaValidationMode = SchemaValidationMode.Preserve;
        Assert.Throws<NotSupportedException>(() => eval.SchemaValidationMode = SchemaValidationMode.Lax);
        Assert.Throws<NotSupportedException>(() => eval.RunUpdate());
        Assert.Throws<NotSupportedException>(() => eval.RunStreamed(new MemoryStream(), new Uri("http://example.com/d.xml"), new NullDestination()));
    }

    [Fact]
    public void SerializersHaveSaxonCsMembers()
    {
        Assert.Equal("method", Serializer.METHOD.LocalName);
        Assert.Equal("", Serializer.METHOD.Uri);
        Assert.Equal(NamespaceConstant.SAXON, Serializer.SAXON_INDENT_SPACES.Uri);
        Assert.Equal("next-in-chain", Serializer.NEXT_IN_CHAIN.LocalName);

        var writer = new StringWriter();
        var serializer = _proc.NewSerializer();
        serializer.OutputWriter = writer;
        serializer.SetOutputProperty(Serializer.METHOD, "xml");
        serializer.SetOutputProperty(Serializer.OMIT_XML_DECLARATION, "yes");
        serializer.SetCharacterMap(new QName("m"), new Dictionary<int, string> { ['a'] = "[A]" });
        serializer.SetOutputProperty(Serializer.USE_CHARACTER_MAPS, "m");
        Assert.Equal("[A]", serializer.GetCharacterMap(new QName("m"))!['a']);
        Assert.Null(serializer.GetCharacterMap(new QName("none")));
        serializer.SerializeXdmNode(_proc.NewDocumentBuilder().Build(new StringReader("<r>abc</r>")));
        Assert.Equal("<r>[A]bc</r>", writer.ToString());
        Assert.Same(serializer, serializer.UnderlyingDestination);

        var stream = new MemoryStream();
        serializer = _proc.NewSerializer();
        serializer.OutputStream = stream;
        serializer.BaseUri = new Uri("http://example.com/out.xml");
        Assert.Equal(new Uri("http://example.com/out.xml"), serializer.BaseUri);
        serializer.SetOutputProperty(Serializer.METHOD, "text");
        serializer.SerializeXdmValue(new XdmAtomicValue("text"));
        Assert.Equal("text", Encoding.UTF8.GetString(stream.ToArray()));

        var path = Path.Combine(Path.GetTempPath(), "saxoncs-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            serializer = _proc.NewSerializer();
            serializer.OutputFile = path;
            serializer.SetOutputProperty(Serializer.METHOD, "text");
            serializer.SerializeXdmValue(new XdmAtomicValue("file"));
            Assert.Equal("file", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DestinationsHaveBaseUris()
    {
        var uri = new Uri("http://example.com/r.xml");
        Assert.Equal(uri, new RawDestination { BaseUri = uri }.BaseUri);
        Assert.Equal(uri, new NullDestination { BaseUri = uri }.BaseUri);
        var xd = new XdmDestination();
        xd.setDestinationBaseURI(uri);
        Assert.Equal(uri, xd.getDestinationBaseURI());
    }

#pragma warning disable CS0618 // SaxonCS's obsolete synonyms
    [Fact]
    public void JsonBuildersKeepTheObsoleteNames() =>
        Assert.Equal(_proc.NewJsonBuilder().ParseJson("[1]").ToString(), _proc.NewJsonBuilder().parseJson("[1]").ToString());
#pragma warning restore CS0618

    private sealed class Repeat : ExtensionFunctionDefinition
    {
        public override QName FunctionName => new("http://example.com/f", "repeat");

        public override int MinimumNumberOfArguments => 1;

        public override int MaximumNumberOfArguments => 2;

        public override XdmSequenceType[] ArgumentTypes => [new(XdmAtomicType.String, XdmSequenceType.ONE), new(XdmAtomicType.Integer, XdmSequenceType.ONE)];

        public override XdmSequenceType ResultType(XdmSequenceType[] argumentTypes) => new(XdmAtomicType.String, XdmSequenceType.ONE);

        public override bool DependsOnFocus => true;

        public override ExtensionFunctionCall MakeFunctionCall() => new RepeatCall();

        private sealed class RepeatCall : ExtensionFunctionCall
        {
            private string? _base;

            public override void SupplyStaticContext(StaticContext context)
            {
                _base = context.BaseUri?.ToString();
                Assert.Equal("http://example.com/f", context.GetNamespaceForPrefix("f"));
                Assert.NotNull(context.Implementation);
            }

            public override XdmValue Call(XdmValue[] arguments, DynamicContext context)
            {
                var times = arguments.Length > 1 ? (int)((XdmAtomicValue)arguments[1]).AsLong() : 1;
                var s = string.Concat(Enumerable.Repeat(arguments[0].ToString(), times));
                return new XdmAtomicValue(s + "|" + context.ContextPosition + "/" + context.ContextSize + "|" + context.ContextItem + "|" + _base);
            }
        }
    }

    [Fact]
    public void ExtensionFunctionsAreWrittenOverXdmValues()
    {
        _proc.RegisterExtensionFunction(new Repeat());
        var xpath = _proc.NewXPathCompiler();
        xpath.BaseUri = new Uri("http://example.com/q");
        xpath.DeclareNamespace("f", "http://example.com/f");
        Assert.Equal("abab|2/3|y|http://example.com/q",
            xpath.Evaluate("('x', 'y', 'z') ! f:repeat('ab', 2)", null)[1].ToString());
        Assert.Equal("ab|1/1|c|http://example.com/q", xpath.EvaluateSingle("f:repeat('ab')", new XdmAtomicValue("c"))!.ToString());
        Assert.Throws<SaxonApiException>(() => xpath.Compile("f:repeat('a', 1, 2)"));
    }
}

internal static class AlsoExtension
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
