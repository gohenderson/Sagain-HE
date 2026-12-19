// New in the port: tests of Sagain.Api paths that neither the conformance suites nor the other
// API tests reach (the port report's "partial ports the conformance suites don't exercise"),
// and of the s9api members ported with them. Expected values were checked on the Java
// reference build (Saxon-HE 13.1) with the same calls on s9api.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections;
using Sagain.Api;
using Sagain.Api.Streams;
using Sagain.Lib;
using Sagain.Numerics;
using static Sagain.Api.Streams.Steps;

namespace Sagain.Tests.Api;

public class ApiGapTests
{
    private readonly Processor _proc = new();

    private XdmNode Root()
    {
        var doc = _proc.NewDocumentBuilder().Build(new StringReader("<r><a>3</a><a>1</a><a>2</a><a>1</a><b/></r>"));
        return doc.Select(Child("r")).AsNode();
    }

    private static string Join<T>(IEnumerable<T> items)
        where T : XdmItem =>
        string.Concat(items.Select(i => i.StringValue));

    // XdmAtomicValue

    [Fact]
    public void AtomicValuesConvertAsTheJavaDoes()
    {
        // Java: getLongValue 12 and -3, getDoubleValue Infinity, getDecimalValue 1.50 and 2.5,
        // getBooleanValue true, false, false, false, and "Cannot cast item to a boolean".
        Assert.Equal(12L, new XdmAtomicValue("12.7").AsLong());
        Assert.Equal(-3L, new XdmAtomicValue(-3.9).AsLong());
        Assert.Equal(double.PositiveInfinity, new XdmAtomicValue("+INF").AsDouble());
        Assert.Equal("1.50", new XdmAtomicValue("1.50").AsBigDecimal().ToString());
        Assert.Equal("2.5", new XdmAtomicValue(2.5e0).AsBigDecimal().ToString());
        Assert.True(new XdmAtomicValue(" true ").AsBoolean());
        Assert.False(new XdmAtomicValue(0.0).AsBoolean());
        Assert.False(new XdmAtomicValue(double.NaN).AsBoolean());
        Assert.False(new XdmAtomicValue("yes").AsBoolean());
        var e = Assert.Throws<SaxonApiException>(() => new XdmAtomicValue(new QName("a")).AsBoolean());
        Assert.Equal("Cannot cast item to a boolean", e.Message);
        Assert.Null(new XdmAtomicValue("x").AsQName());
    }

    [Fact]
    public void AtomicValuesHaveTheJavasTypes()
    {
        // Java: xs:short, xs:byte, xs:float "1.5", xs:anyURI, and 1.250 as "1.25".
        Assert.Equal("xs:short", new XdmAtomicValue((short)3).TypeName.ToString());
        Assert.Equal("xs:byte", new XdmAtomicValue((sbyte)3).TypeName.ToString());
        Assert.Equal("xs:float", new XdmAtomicValue(1.5f).TypeName.ToString());
        Assert.Equal("1.5", new XdmAtomicValue(1.5f).ToString());
        Assert.Equal("xs:anyURI", new XdmAtomicValue(new Uri("http://a/b")).TypeName.ToString());
        Assert.Equal("1.25", new XdmAtomicValue(BigDecimal.Parse("1.250")).ToString());
        Assert.Equal("xs:integer", new XdmAtomicValue(System.Numerics.BigInteger.Parse("123456789012345678901234567890", System.Globalization.CultureInfo.InvariantCulture)).TypeName.ToString());
    }

    [Fact]
    public void ALexicalFormIsCheckedAgainstItsType()
    {
        // Java: xs:date; "Requested type is an abstract type"; "... is namespace-sensitive";
        // "Cannot convert string "x" to an integer".
        Assert.Equal("xs:date", new XdmAtomicValue("2024-02-29", XdmAtomicType.Date).TypeName.ToString());
        Assert.Equal("Requested type is an abstract type",
            Assert.Throws<SaxonApiException>(() => new XdmAtomicValue("x", XdmAtomicType.Instance)).Message);
        Assert.Equal("Requested type is namespace-sensitive",
            Assert.Throws<SaxonApiException>(() => new XdmAtomicValue("x", XdmAtomicType.QName)).Message);
        Assert.Contains("Cannot convert string \"x\" to an integer",
            Assert.Throws<SaxonApiException>(() => new XdmAtomicValue("x", XdmAtomicType.Integer)).Message);
    }

    [Fact]
    public void ADateTimeWithATimezoneIsADateTimeOffset()
    {
        // Java: getOffsetDateTime 2024-03-01T10:00+02:00 (getInstant 08:00Z), and null without
        // a timezone.
        var dt = new XdmAtomicValue("2024-03-01T10:00:00+02:00", XdmAtomicType.DateTime);
        Assert.Equal(new DateTimeOffset(2024, 3, 1, 10, 0, 0, TimeSpan.FromHours(2)), dt.GetDateTimeOffset());
        Assert.Equal(new DateTime(2024, 3, 1, 8, 0, 0, DateTimeKind.Utc), dt.GetDateTimeOffset()!.Value.UtcDateTime);
        Assert.Null(new XdmAtomicValue("2024-03-01T10:00:00", XdmAtomicType.DateTime).GetDateTimeOffset());
        Assert.Equal(new DateTime(2024, 3, 1, 10, 0, 0), new XdmAtomicValue("2024-03-01T10:00:00", XdmAtomicType.DateTime).GetLocalDateTime());
        Assert.Equal(new DateTime(2024, 2, 29), new XdmAtomicValue("2024-02-29", XdmAtomicType.Date).GetLocalDate());
    }

    [Fact]
    public void MakeAtomicValueConvertsDotNetValues()
    {
        Assert.Equal("xs:boolean", XdmAtomicValue.MakeAtomicValue(true).TypeName.ToString());
        Assert.Equal("xs:long", XdmAtomicValue.MakeAtomicValue(5L).TypeName.ToString());
        Assert.Equal("xs:string", XdmAtomicValue.MakeAtomicValue("s").TypeName.ToString());
        Assert.Equal("xs:double", XdmAtomicValue.MakeAtomicValue(1.0).TypeName.ToString());
        Assert.Equal("xs:dateTimeStamp", XdmAtomicValue.MakeAtomicValue(new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)).TypeName.ToString());
        var same = new XdmAtomicValue(1);
        Assert.Same(same, XdmAtomicValue.MakeAtomicValue(same));
        Assert.Throws<ArgumentException>(() => XdmAtomicValue.MakeAtomicValue(new object()));
        Assert.Equal(new System.Numerics.BigInteger(7), new XdmAtomicValue(7).Value);
        Assert.Equal(true, new XdmAtomicValue(true).Value);
        Assert.Equal("s", new XdmAtomicValue("s").Value);
    }

    // XdmMap

    [Fact]
    public void MapsAreLookedUpByEachKindOfKey()
    {
        // Java: get(1L) "one", get(1.0) "one", get("k") "kay", get(2L) null; mapSize 2,
        // isEmptyMap false, and true for a new map.
        var m = new XdmMap().Put(new XdmAtomicValue(1), new XdmAtomicValue("one"))
            .Put(new XdmAtomicValue("k"), new XdmAtomicValue("kay"));
        Assert.Equal("one", m.Get(1L)!.ToString());
        Assert.Equal("one", m.Get(1.0)!.ToString());
        Assert.Equal("kay", m.Get("k")!.ToString());
        Assert.Null(m.Get(2L));
        Assert.Null(m.Get(new XdmAtomicValue(2.5)));
        Assert.Equal(2, m.Size);
        Assert.False(m.IsEmptyMap());
        Assert.True(new XdmMap().IsEmptyMap());
        Assert.True(m.ContainsKey(new XdmAtomicValue("k")));
        Assert.Equal(1, m.Remove(new XdmAtomicValue("k")).Size);
    }

    [Fact]
    public void MapsAreMadeFromDictionaries()
    {
        // Java: new XdmMap(Map) get("a") 1; makeMap get("x") 5, get(2L) "two", mapSize 2.
        var fromPairs = new XdmMap(new Dictionary<XdmAtomicValue, XdmValue> { [new XdmAtomicValue("a")] = new XdmAtomicValue(1) });
        Assert.Equal("1", fromPairs.Get("a")!.ToString());
        var made = XdmMap.MakeMap(new Hashtable { ["x"] = 5, [2L] = "two" });
        Assert.Equal("5", made.Get("x")!.ToString());
        Assert.Equal("two", made.Get(2L)!.ToString());
        Assert.Equal(2, made.Size);
        Assert.Equal(2, made.AsMap().Count);
        Assert.Equal(2, made.EntrySet().Count);
    }

    [Fact]
    public void AnImmutableViewReadsTheMap()
    {
        var m = new XdmMap().Put(new XdmAtomicValue("a"), new XdmAtomicValue(1));
        var view = m.AsImmutableMap();
        Assert.Single((IEnumerable<KeyValuePair<XdmAtomicValue, XdmValue>>)view);
        Assert.Equal("1", view[new XdmAtomicValue("a")].ToString());
        Assert.True(view.ContainsKey(new XdmAtomicValue("a")));
        Assert.True(view.TryGetValue(new XdmAtomicValue("a"), out var v));
        Assert.Equal("1", v!.ToString());
        Assert.False(view.TryGetValue(new XdmAtomicValue("b"), out _));
        Assert.Throws<KeyNotFoundException>(() => view[new XdmAtomicValue("b")]);
        Assert.Single(view.Keys);
        Assert.Single(view.Values);
        Assert.Single(view);
    }

    // XdmStream

    [Fact]
    public void StreamOperationsKeepTheStreamsOwnMethods()
    {
        // Java: limit(2) "31", skip(2) "21", distinct "312", sorted "1123".
        var r = Root();
        Assert.Equal("31", Join(r.Select(Child("a")).Limit(2)));
        Assert.Equal("21", Join(r.Select(Child("a")).Skip(2)));
        Assert.Equal("312", Join(r.Select(Child("a").Then(Child())).Select(n => new XdmAtomicValue(n.StringValue))
            .Pipe(items => new XdmStream<XdmAtomicValue>(items)).Distinct()));
        Assert.Equal("1123", Join(r.Select(Child("a")).Sorted(Comparer<XdmNode>.Create((x, y) => string.CompareOrdinal(x.StringValue, y.StringValue)))));
        Assert.Equal("", Join(r.Select(Child("a")).Limit(0)));
        Assert.Equal("3121", Join(r.Select(Child("a")).Skip(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Select(Child("a")).Limit(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Select(Child("a")).Skip(-1));
        var seen = new List<string>();
        Assert.Equal("3", r.Select(Child("a")).Peek(n => seen.Add(n.StringValue)).First().AsNode().StringValue);
        Assert.Equal(["3"], seen);
        Assert.Equal(["1", "2"], r.Select(Child("a")).Select(n => n.StringValue).Distinct().OrderBy(s => s, StringComparer.Ordinal).Skip(0).Take(2));
    }

    [Fact]
    public void StreamsAreSubsettedAsTheJavaDoes()
    {
        // Java: subStream(1,3) "a1a2", subStream(-1,2) count 2, last b, at(1) "1", at(9) absent,
        // exists false, asOptionalString absent.
        var r = Root();
        Assert.Equal("a1a2", string.Concat(r.Select(Child()).SubStream(1, 3).Select(n => n.NodeName!.LocalName + n.StringValue)));
        Assert.Equal(2, r.Select(Child()).SubStream(-1, 2).Count());
        Assert.Equal("b", r.Select(Child()).Last().AsNode().NodeName!.LocalName);
        Assert.Equal("1", r.Select(Child()).At(1)!.StringValue);
        Assert.Null(r.Select(Child()).At(9));
        Assert.False(r.Select(Child("zz")).Exists());
        Assert.Null(r.Select(Child("zz")).AsOptionalString());
        Assert.Null(r.Select(Child("zz")).AsOptionalNode());
        Assert.Equal("3", r.Select(Child("a")).First().AsString());
        Assert.Equal(4, r.Select("a").Count());
        Assert.Equal(4, r.Select("", "a").Count());
        Assert.Equal(4, new XdmStream<XdmNode>(r).Select(new QName("a")).Count());
        Assert.Equal(4, r.Select(Child("a")).AsXdmValue().Count);
        Assert.Equal(4, r.Select(Child()).FlatMapToXdm(Child()).Count());
    }

    // XQuery

    [Fact]
    public void AQueryEvaluatorSetsVariablesAndCallsFunctions()
    {
        // Java: evaluate (5, "ctx"); with $x 7, (7, "ctx"), getExternalVariable 7 and null for
        // an unknown name; callFunction local:f(21) 42; evaluateSingle of () null.
        var qc = _proc.NewXQueryCompiler();
        var ev = qc.Compile("declare variable $x external := 5; declare function local:f($a) { $a * 2 }; ($x, .)").Load();
        ev.ContextItem = new XdmAtomicValue("ctx");
        Assert.Equal("5 ctx", string.Join(" ", ev.Evaluate().Select(i => i.ToString())));
        ev.SetExternalVariable(new QName("x"), new XdmAtomicValue(7));
        Assert.Equal("7 ctx", string.Join(" ", ev.Evaluate().Select(i => i.ToString())));
        Assert.Equal("7", ev.GetExternalVariable(new QName("x"))!.ToString());
        Assert.Null(ev.GetExternalVariable(new QName("y")));
        Assert.Equal("42", ev.CallFunction(new QName("http://www.w3.org/2005/xquery-local-functions", "f"), new XdmAtomicValue(21)).ToString());
        Assert.Equal(["7", "ctx"], ev.Stream().Select(i => i.StringValue));
        Assert.Null(qc.Compile("()").Load().EvaluateSingle());
    }

    [Fact]
    public void AQueryRunsToADestination()
    {
        var ev = _proc.NewXQueryCompiler().Compile("<out>{. * 2}</out>").Load();
        ev.ContextItem = new XdmAtomicValue(21);
        var dest = new XdmDestination();
        ev.Run(dest);
        Assert.Equal("<out>42</out>", dest.XdmNode!.ToString());
    }

    [Fact]
    public void QueriesAreCompiledFromFilesStreamsAndReaders()
    {
        var qc = _proc.NewXQueryCompiler();
        var file = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "1 + 1");
            Assert.Equal("2", qc.Compile(new FileInfo(file)).Load().Evaluate().ToString());
        }
        finally
        {
            File.Delete(file);
        }
        Assert.Equal("3", qc.Compile(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("1 + 2"))).Load().Evaluate().ToString());
        Assert.Equal("4", qc.Compile(new StringReader("2 + 2")).Load().Evaluate().ToString());
    }

    [Fact]
    public void LibraryModulesCantBeCompiledSeparately()
    {
        // Java: compileLibrary(File) of a missing file is FileNotFoundException; of a file,
        // UnsupportedOperationException "Separate compilation of query libraries requires
        // Saxon-EE", as for an InputStream.
        var qc = _proc.NewXQueryCompiler();
        Assert.ThrowsAny<IOException>(() => qc.CompileLibrary(new FileInfo(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".xq"))));
        var file = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "module namespace m='m'; declare function m:f(){1};");
            var e = Assert.Throws<NotSupportedException>(() => qc.CompileLibrary(new FileInfo(file)));
            Assert.Equal("Separate compilation of query libraries requires Saxon-EE", e.Message);
        }
        finally
        {
            File.Delete(file);
        }
        Assert.Throws<SaxonApiException>(() => qc.CompileLibrary(new StringReader("module namespace m='m';")));
        Assert.Throws<NotSupportedException>(() => qc.CompileLibrary(new MemoryStream()));
    }

    // XSLT

    [Fact]
    public void ExportedPackagesCantBeLoaded()
    {
        // The Java's Saxon-HE fails too (with "Package cannot be loaded: incorrect checksum" for
        // this input); loading SEF packages isn't ported (ARCHITECTURE.md).
        var xc = _proc.NewXsltCompiler();
        Assert.Throws<SaxonApiException>(() => xc.LoadExecutablePackage(new StreamSource(new StringReader("<x/>"), null)));
        Assert.Throws<SaxonApiException>(() => xc.LoadExecutablePackage(new Uri("file:///nonexistent.sef")));
    }

    private const string LibraryPackage =
        "<xsl:package name='urn:lib' package-version='1.2' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' "
        + "xmlns:f='urn:f' xmlns:xs='http://www.w3.org/2001/XMLSchema'>"
        + "<xsl:function name='f:twice' as='xs:integer' visibility='public'><xsl:param name='n' as='xs:integer'/>"
        + "<xsl:sequence select='$n * 2'/></xsl:function></xsl:package>";

    private const string UsingStylesheet =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:f='urn:f'>"
        + "<xsl:use-package name='urn:lib' package-version='1.*'/>"
        + "<xsl:template name='xsl:initial-template'><xsl:sequence select='f:twice(21)'/></xsl:template>"
        + "</xsl:stylesheet>";

    [Fact]
    public void ImportedPackagesAreFoundByNameAndVersion()
    {
        var xc = _proc.NewXsltCompiler();
        var pack = xc.CompilePackage(new StreamSource(new StringReader(LibraryPackage), "file:///lib.xsl"));
        Assert.Equal("urn:lib", pack.PackageName);
        xc.ImportPackage(pack);
        Assert.Same(pack.UnderlyingPreparedPackage, xc.ObtainPackage("urn:lib", "1.*")!.UnderlyingPreparedPackage);
        Assert.Null(xc.ObtainPackage("urn:other", "*"));
        var result = xc.Compile(new StreamSource(new StringReader(UsingStylesheet), "file:///main.xsl")).Load30().CallTemplate(null);
        Assert.Equal("42", result.ToString());

        // Under another name and version.
        var xc2 = _proc.NewXsltCompiler();
        xc2.ImportPackage(pack, "urn:renamed", "2.0");
        Assert.NotNull(xc2.ObtainPackage("urn:renamed", "2"));
        Assert.Null(xc2.ObtainPackage("urn:lib", "*"));
        Assert.Throws<SaxonApiException>(() => xc2.ObtainPackageWithAlias("nothing"));

        // A package from another processor is refused.
        Assert.Throws<SaxonApiException>(() => new Processor().NewXsltCompiler().ImportPackage(pack));
    }

    [Fact]
    public void StaticParametersAreSetOnTheCompiler()
    {
        var xc = _proc.NewXsltCompiler();
        xc.SetParameter(new QName("p"), new XdmAtomicValue("static"));
        const string xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                           + "<xsl:param name='p' static='yes' select=\"'default'\"/>"
                           + "<xsl:template name='xsl:initial-template'><xsl:sequence select='$p'/></xsl:template></xsl:stylesheet>";
        Assert.Equal("static", xc.Compile(new StreamSource(new StringReader(xsl), null)).Load30().CallTemplate(null).ToString());
        xc.ClearParameters();
        Assert.Equal("default", xc.Compile(new StreamSource(new StringReader(xsl), null)).Load30().CallTemplate(null).ToString());
    }

    [Fact]
    public void ResultDocumentsGoWhereTheHandlerSays()
    {
        const string xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                           + "<xsl:template name='xsl:initial-template'>"
                           + "<xsl:result-document href='one.xml'><one/></xsl:result-document>"
                           + "<xsl:result-document href='sub/two.xml'><two/></xsl:result-document>"
                           + "</xsl:template></xsl:stylesheet>";
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        tr.BaseOutputURI = "file:///out/main.xml";
        var results = new Dictionary<string, XdmDestination>();
        tr.SetResultDocumentHandler(uri =>
        {
            var d = new XdmDestination();
            results[uri.ToString()] = d;
            return d;
        });
        tr.CallTemplate(null, new NullDestination());
        Assert.Equal(["file:///out/one.xml", "file:///out/sub/two.xml"], results.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("<one/>", results["file:///out/one.xml"].XdmNode!.ToString());
        Assert.Equal("<two/>", results["file:///out/sub/two.xml"].XdmNode!.ToString());
    }

    [Fact]
    public void ATransformerIsADestinationThatTransformsWhatItReceives()
    {
        const string xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                           + "<xsl:template match='/'><count><xsl:value-of select='count(//a)'/></count></xsl:template></xsl:stylesheet>";
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        var result = new XdmDestination();
        _proc.NewDocumentBuilder().Parse(new StreamSource(new StringReader("<r><a/><a/></r>"), null), tr.AsDocumentDestination(result));
        Assert.Equal("<count>2</count>", result.XdmNode!.ToString());
    }

    // Processor

    [Fact]
    public void ACollectionCanBeRegistered()
    {
        var proc = new Processor();
        var doc = proc.NewDocumentBuilder().Build(new StringReader("<d/>"));
        proc.RegisterCollection(new Uri("http://example.com/c"), [new NodeResource(doc)]);
        var q = proc.NewXQueryCompiler().Compile("count(collection('http://example.com/c'))").Load();
        Assert.Equal("1", q.Evaluate().ToString());
    }

    [Fact]
    public void AnExtensionFunctionCanBeADelegate()
    {
        var proc = new Processor();
        var name = new QName("urn:ext", "add");
        proc.RegisterExtensionFunction(name, proc.ParseItemType("function(xs:integer, xs:integer) as xs:integer"), args =>
            new XdmAtomicValue(((XdmAtomicValue)args[0]).AsLong() + ((XdmAtomicValue)args[1]).AsLong()));
        var xp = proc.NewXPathCompiler();
        xp.DeclareNamespace("e", "urn:ext");
        Assert.Equal("5", xp.EvaluateSingle("e:add(2, 3)", null)!.ToString());
    }

    [Fact]
    public void AValueCanBeWrittenToADestination()
    {
        var proc = new Processor();
        var dest = new XdmDestination();
        proc.WriteXdmValue(proc.NewDocumentBuilder().Build(new StringReader("<a>x</a>")), dest);
        Assert.Equal("<a>x</a>", dest.XdmNode!.ToString());
    }
}

internal static class PipeExtensions
{
    public static TResult Pipe<T, TResult>(this T value, Func<T, TResult> f) => f(value);
}
