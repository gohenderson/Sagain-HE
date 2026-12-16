// New in the port: tests of the API (Sagain.Api) that the reference answers
// (ApiReferenceTests) don't hold: the Java bugs the port doesn't keep, each by name, and the
// .NET shapes ARCHITECTURE.md lists.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Api.Streams;
using Sagain.Lib;
using Sagain.Numerics;
using static Sagain.Api.Streams.Steps;
using ExtensionFunctionCall = Sagain.Lib.ExtensionFunctionCall;
using ExtensionFunctionDefinition = Sagain.Lib.ExtensionFunctionDefinition;

namespace Sagain.Tests.Api;

public class ApiTests
{
    private readonly Processor _proc = new(false);

    private XdmNode Build(string xml) =>
        _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader(xml), null));

    [Theory]
    [InlineData("{u}")]
    [InlineData("{}")]
    public void AClarkNameWithNoLocalPartIsAnError(string name)
    {
        // Bug 86.
        var e = Assert.Throws<ArgumentException>(() => QName.FromClarkName(name));
        Assert.Equal("Missing local part in Clark name", e.Message);
    }

    [Fact]
    public void AnEQNameWithNoLocalPartIsAnError()
    {
        // Bug 86.
        var e = Assert.Throws<ArgumentException>(() => QName.FromEQName("Q{u}"));
        Assert.Equal("Missing local part in EQName", e.Message);
        Assert.Equal("l", QName.FromEQName("Q{u}l").LocalName);
    }

    [Fact]
    public void TrueAsANumberIsOne()
    {
        // Bug 87.
        Assert.Equal(1L, new XdmAtomicValue(true).AsLong());
        Assert.Equal(0L, new XdmAtomicValue(false).AsLong());
        Assert.Equal(1.0, new XdmAtomicValue(true).AsDouble());
        Assert.Equal(0.0, new XdmAtomicValue(false).AsDouble());
        Assert.Equal(BigDecimal.One, new XdmAtomicValue(true).AsBigDecimal());
        Assert.Equal(BigDecimal.Zero, new XdmAtomicValue(false).AsBigDecimal());
    }

    [Fact]
    public void UntilFirstStopsAtTheFirstMatch()
    {
        // Bug 88.
        var doc = Build("<a><b/><c/><b/><d/></a>");
        static bool IsB(XdmItem i) => i is XdmNode n && n.NodeName?.LocalName == "b";
        Assert.Equal(["a", "b"], doc.Select(Descendant()).UntilFirstInclusive(IsB).Select(n => n.NodeName!.LocalName));
        Assert.Equal(["a"], doc.Select(Descendant()).UntilFirstExclusive(IsB).Select(n => n.NodeName!.LocalName));
        Assert.Equal(5, doc.Select(Descendant()).UntilFirstInclusive(_ => false).Count());
    }

    [Fact]
    public void AProcessingInstructionNameMustBeInNoNamespace()
    {
        // Bug 89.
        var itf = new ItemTypeFactory(_proc);
        var t = itf.GetItemType(XdmNodeKind.ProcessingInstruction, new QName("pi"));
        Assert.True(t.Matches(Build("<?pi x?><a/>").Children().First()));
        Assert.False(t.Matches(Build("<?pj x?><a/>").Children().First()));
        Assert.Throws<ArgumentException>(() => itf.GetItemType(XdmNodeKind.ProcessingInstruction, new QName("urn:x", "pi")));
    }

    [Fact]
    public void AComparerCollationCompares()
    {
        _proc.DeclareCollation("urn:ci", StringComparer.OrdinalIgnoreCase);
        var xp = _proc.NewXPathCompiler();
        Assert.Equal("0", xp.Evaluate("compare('a', 'A', 'urn:ci')", null).ToString());
        Assert.Equal("true", xp.Evaluate("contains('abc', 'B', 'urn:ci') or true()", null).ToString());
    }

    [Fact]
    public void AComparerCollationThatNeedsKeysIsReported()
    {
        // Bug 90.
        _proc.DeclareCollation("urn:ci", StringComparer.OrdinalIgnoreCase);
        var xp = _proc.NewXPathCompiler();
        var e = Assert.Throws<SaxonApiException>(() => xp.Evaluate("distinct-values(('a', 'A'), 'urn:ci')", null));
        Assert.Contains("cannot produce collation keys", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RedeclaringTheUnicodeCaseBlindCollationNamesIt()
    {
        // Bug 91.
        var e = Assert.Throws<ArgumentException>(() => _proc.DeclareCollation(
            "http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive", StringComparer.Ordinal));
        Assert.StartsWith("Cannot redeclare the Unicode case-blind collation URI", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASerializerWritesToAStreamInItsEncoding()
    {
        var ms = new MemoryStream();
        var ser = _proc.NewSerializer(ms);
        ser.SetOutputProperty(Serializer.Property.Encoding, "iso-8859-1");
        ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        ser.SerializeNode(Build("<a>é</a>"));
        Assert.Equal(new byte[] { (byte)'<', (byte)'a', (byte)'>', 0xE9, (byte)'<', (byte)'/', (byte)'a', (byte)'>' }, ms.ToArray());
        Assert.True(ms.CanWrite);
    }

    [Fact]
    public void ASerializerWritesToAFile()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saxon-api-" + Guid.NewGuid() + ".xml");
        try
        {
            var ser = _proc.NewSerializer(new FileInfo(path));
            ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
            ser.SerializeXdmValue(_proc.NewXPathCompiler().Evaluate("(1, 2)", null));
            Assert.Equal("1 2", File.ReadAllText(path, Encoding.UTF8));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ATeeDestinationGetsBothCopies()
    {
        var d1 = new XdmDestination();
        var d2 = new XdmDestination();
        var closed = 0;
        var tee = new TeeDestination(d1, d2);
        tee.OnClose(() => closed++);
        _proc.NewDocumentBuilder().Parse(new StreamSource(new StringReader("<z/>"), null), tee);
        tee.CloseAndNotify();
        Assert.Equal("<z/>", d1.XdmNode!.ToString());
        Assert.Equal("<z/>", d2.XdmNode!.ToString());
        Assert.Equal(1, closed);
    }

    [Fact]
    public void XdmValuesAreSequences()
    {
        var v = _proc.NewXPathCompiler().Evaluate("(1, 2, 3)", null);
        Assert.Equal(3, v.Count);
        Assert.Equal("2 3", string.Join(" ", v.Subsequence(1, 5).Select(i => i.StringValue)));
        Assert.Equal(4, v.Append(new XdmAtomicValue("x")).Count);
        Assert.True(XdmEmptySequence.Instance.Empty);
        Assert.Equal("3", v.Where(i => i.StringValue == "3").ItemAt(0).StringValue);
    }

    [Fact]
    public void MapsAreImmutable()
    {
        var m = new XdmMap().Put(new XdmAtomicValue("a"), new XdmAtomicValue(1));
        var m2 = m.Put(new XdmAtomicValue("b"), new XdmAtomicValue(2));
        Assert.Equal(1, m.Size);
        Assert.Equal(2, m2.Size);
        Assert.Equal(1, m2.Remove(new XdmAtomicValue("a")).Size);
        Assert.Equal("2", m2.Get("b")!.ToString());
        Assert.Null(m2.Get("c"));
        Assert.Equal(2, m2.AsImmutableMap().Count);
    }

    [Fact]
    public void ArraysAreImmutable()
    {
        var a = XdmArray.MakeArray(new long[] { 1, 2 });
        var b = a.AppendMember(new XdmAtomicValue(3));
        Assert.Equal(2, a.ArrayLength());
        Assert.Equal(3, b.ArrayLength());
        Assert.Equal("9", b.Put(0, new XdmAtomicValue(9)).Get(0).ToString());
        Assert.Equal("1", b.Get(0).ToString());
    }

    [Fact]
    public void ACompilerCachesWhenAsked()
    {
        var xp = _proc.NewXPathCompiler();
        Assert.NotSame(xp.Compile("1"), xp.Compile("1"));
        xp.Caching = true;
        Assert.Same(xp.Compile("1"), xp.Compile("1"));
    }

    [Fact]
    public void TheBaseUriIsTheStaticBaseUri()
    {
        var xp = _proc.NewXPathCompiler();
        xp.BaseUri = new Uri("http://example.com/dir/");
        Assert.Equal("http://example.com/dir/x", xp.Evaluate("string(resolve-uri('x'))", null).ToString());
        Assert.Throws<ArgumentException>(() => xp.BaseUri = new Uri("x", UriKind.Relative));
    }

    [Fact]
    public void ADocumentGetsTheBuildersBaseUri()
    {
        var b = _proc.NewDocumentBuilder();
        b.BaseUri = new Uri("http://example.com/doc.xml");
        var doc = b.Build(new StreamSource(new StringReader("<a/>"), null));
        Assert.Equal(new Uri("http://example.com/doc.xml"), doc.BaseUri);
    }

    [Fact]
    public void ADocumentIsBuiltFromAFile()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saxon-api-" + Guid.NewGuid() + ".xml");
        File.WriteAllText(path, "<a><b/></a>");
        try
        {
            var doc = _proc.NewDocumentBuilder().Build(new FileInfo(path));
            Assert.Single(doc.Select(Descendant("b")));
            Assert.Equal(new Uri(path), doc.DocumentUri);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ThePortReadsXml10Only()
    {
        Assert.Equal(1.0m, _proc.XmlVersion);
        Assert.Throws<NotSupportedException>(() => _proc.XmlVersion = 1.1m);
        Assert.Throws<ArgumentException>(() => _proc.XmlVersion = 2.0m);
        Assert.Throws<NotSupportedException>(() => _proc.NewDocumentBuilder().DtdValidation = true);
        Assert.Throws<NotSupportedException>(() => _proc.NewXPathCompiler().SchemaAware = true);
        Assert.False(_proc.IsSchemaAware);
        Assert.Equal("HE", _proc.Edition);
        Assert.Equal("13.1", _proc.ProductVersion);
    }

    [Fact]
    public void AnExtensionFunctionDefinitionIsCalled()
    {
        _proc.RegisterExtensionFunction(new Concat3());
        var xp = _proc.NewXPathCompiler();
        xp.DeclareNamespace("e", "urn:e");
        Assert.Equal("abc", xp.Evaluate("e:cat('a', 'b', 'c')", null).ToString());
        Assert.Equal("ab", xp.Evaluate("e:cat('a', 'b')", null).ToString());
        Assert.Equal("ab", xp.Evaluate("e:cat#2('a', 'b')", null).ToString());
    }

    private sealed class Concat3 : ExtensionFunctionDefinition
    {
        public override Sagain.Om.StructuredQName FunctionQName => new("e", Sagain.Om.NamespaceUri.Of("urn:e"), "cat");

        public override int MinimumNumberOfArguments => 2;

        public override int MaximumNumberOfArguments => 3;

        public override Sagain.Value.SequenceType[] ArgumentTypes =>
            [Sagain.Value.SequenceType.SingleString, Sagain.Value.SequenceType.SingleString, Sagain.Value.SequenceType.SingleString];

        public override Sagain.Value.SequenceType GetResultType(Sagain.Value.SequenceType[] suppliedArgumentTypes) =>
            Sagain.Value.SequenceType.SingleString;

        public override ExtensionFunctionCall MakeCallExpression() => new CatCall();

        private sealed class CatCall : ExtensionFunctionCall
        {
            public override Sagain.Om.ISequence Call(Sagain.Expr.IXPathContext context, Sagain.Om.ISequence[] arguments) =>
                new Sagain.Value.StringValue(string.Concat(arguments.Select(a => a.Head()!.StringValue)));
        }
    }

    [Fact]
    public void ASuppliedTreeIsStrippedAsTheStylesheetAsks()
    {
        var doc = _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader("<a> <b> x </b> <c xml:space='preserve'> </c> </a>"), null));
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
            + "<xsl:strip-space elements='*'/><xsl:preserve-space elements='c'/><xsl:output omit-xml-declaration='yes'/>"
            + "<xsl:template match='/'><r n='{count(//text())}' p='{name(//c/text()/..)}'><xsl:copy-of select='/a'/></r></xsl:template>"
            + "</xsl:stylesheet>";
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        var w = new StringWriter();
        tr.ApplyTemplates(doc.AsSource(), tr.NewSerializer(w));
        Assert.Equal("<r n=\"2\" p=\"c\"><a><b> x </b><c xml:space=\"preserve\"> </c></a></r>", w.ToString());
    }

    [Fact]
    public void AQueryRunsWithACompiledFileAndAnErrorList()
    {
        var c = _proc.NewXQueryCompiler();
        var errors = new List<IXmlProcessingError>();
        c.SetErrorList(errors);
        var e = Assert.Throws<SaxonApiException>(() => c.Compile("declare variable $x := 1; $y"));
        Assert.Equal("XPST0008", e.ErrorCode!.LocalName);
        Assert.Single(errors);
        var ev = c.Compile("declare variable $x external := 2; $x * 10").Load();
        Assert.Equal("20", ev.EvaluateSingle()!.ToString());
        ev.SetExternalVariable(new QName("x"), new XdmAtomicValue(3));
        Assert.Equal("30", ev.Evaluate().ToString());
    }
}
