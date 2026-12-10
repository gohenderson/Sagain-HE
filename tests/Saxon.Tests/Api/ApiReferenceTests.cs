// New in the port: checks the API (Saxon.Api) against Saxon-HE's own Java s9api.
// tools/reference/ApiReference.java makes a fixed list of s9api calls and wrote what they answer
// to ApiReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This makes the same calls on the port, in the same order and format, and expects the same
// answers, apart from the Java bugs the port doesn't keep (SAXON-BUGS.md) and the differences
// ARCHITECTURE.md lists, each named below. Keep the two in step.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections;
using System.Globalization;
using Saxon.Api;
using Saxon.Api.Streams;
using Saxon.Lib;
using static Saxon.Api.Streams.Steps;
using ResourceRequest = Saxon.Lib.ResourceRequest;

namespace Saxon.Tests.Api;

public class ApiReferenceTests
{
    private const string Fn = "http://www.w3.org/2005/xpath-functions";

    // Where the port answers differently, and why: the port's answer, or a prefix of it ending
    // in "*" where only the start is compared (a parser's own message).
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 47: the Java's XPath 3.1 takes a decimal format's "marker:rendition" value as XPath 4.0's.
        ["xp.decfmtBad"] = "!SaxonApiException Decimal format property decimal-separator must be a single character",
        // Bug 86: the Java makes a name with an empty local part.
        ["qname.clarkMissing"] = "!ArgumentException Missing local part in Clark name",
        ["qname.eqMissing"] = "!ArgumentException Missing local part in EQName",
        // Bug 87: the Java gives 0 for true (and a Java double prints as 0.0).
        ["atomic.trueLong"] = "1",
        ["atomic.trueDouble"] = "1",
        ["atomic.trueDecimal"] = "1",
        // Bug 88: the Java's untilFirst... don't stop.
        ["stream.untilInc"] = "[ELEMENT, ELEMENT]",
        ["stream.untilExc"] = "[ELEMENT]",
        // Bug 89: the Java rejects every name in no namespace, and accepts names in one.
        ["itf.piNoNs"] = "processing-instruction(Q{}pi)",
        ["itf.piNs"] = "!ArgumentException The name of a processing instruction must not be in a namespace*",
        // Bug 90: the Java casts any comparator to java.text.Collator.
        ["coll.distinct"] = "!SaxonApiException The collation urn:ci is a comparer only, so it cannot produce collation keys",
        // Bug 91: the Java's message names the wrong collation.
        ["coll.redeclare"] = "!ArgumentException Cannot redeclare the Unicode case-blind collation URI*",
        // The port's parser is System.Xml's, whose messages differ from Xerces's.
        ["db.notWf"] = "!SaxonApiException *",
        // Bug 92: the Java closes and notifies the final destination again, so its listeners run more than once.
        ["xq.asDest"] = "2 2",
        // Bug 94: when MapType is initialized before SequenceType, the Java's SINGLE_MAP has no item type.
        ["tr.mapOption"] = "<r/>",
        // Bug 93: the Java leaves the file's URI as the compiler's base URI when the query has errors.
        ["xq.fileBase"] = "null",
    };

    private readonly List<string> _out = [];

    private static string Fmt(object? v) => v switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        XdmNodeKind k => typeof(XdmNodeKind).GetFields().First(f => ReferenceEquals(f.GetValue(null), k)).Name.ToUpperInvariant(),
        string s => s,
        IEnumerable e and not XdmValue => "[" + string.Join(", ", e.Cast<object?>().Select(Fmt)) + "]",
        _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "null",
    };

    private void T(string key, Func<object?> f)
    {
        string v;
        try
        {
            v = Fmt(f());
        }
        catch (Exception e)
        {
            v = "!" + e.GetType().Name + " " + e.Message;
        }
        _out.Add(key + ": " + v.Replace("\r\n", "\n").Replace("\n", "\\n"));
    }

    private static XdmNode Build(DocumentBuilder b, string xml) => b.Build(new StreamSource(new StringReader(xml), null));

    private sealed class Twice : IExtensionFunction
    {
        public QName Name => new("urn:ext", "twice");

        public XdmSequenceType ResultType => XdmSequenceType.MakeSequenceType(XdmAtomicType.Integer, OccurrenceIndicator.One);

        public XdmSequenceType[] ArgumentTypes => [XdmSequenceType.MakeSequenceType(XdmAtomicType.Integer, OccurrenceIndicator.One)];

        public XdmValue Call(XdmValue[] arguments) => new XdmAtomicValue(((XdmAtomicValue)arguments[0].ItemAt(0)).AsLong() * 2);
    }

    private static bool IsB(XdmItem i) => i is XdmNode n && n.NodeKind == XdmNodeKind.Element && n.NodeName!.LocalName == "b";

    private void RunAll()
    {
        var dir = System.IO.Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Api");
        var xml = File.ReadAllLines(System.IO.Path.Combine(dir, "ApiReference.inputs.txt"))[0];
        var proc = new Processor(false);
        var db = proc.NewDocumentBuilder();
        var doc = Build(db, xml);
        T("qname.clark", () => new QName("p", "u", "l").ClarkName);
        T("qname.eq", () => QName.FromClarkName("{u}l").EQName);
        T("qname.str", () => new QName("p", "u", "l").ToString());
        T("qname.clarkMissing", () => QName.FromClarkName("{u}").LocalName.Length);
        T("qname.eqMissing", () => QName.FromEQName("Q{u}").LocalName.Length);
        T("atomic.int", () => new XdmAtomicValue(42).PrimitiveTypeName);
        T("atomic.lex", () => new XdmAtomicValue("12", XdmAtomicType.Integer).AsLong());
        T("atomic.badlex", () => new XdmAtomicValue("x", XdmAtomicType.Integer));
        T("atomic.trueLong", () => new XdmAtomicValue(true).AsLong());
        T("atomic.trueDouble", () => new XdmAtomicValue(true).AsDouble());
        T("atomic.trueDecimal", () => new XdmAtomicValue(true).AsBigDecimal());
        T("atomic.str", () => new XdmAtomicValue(3.5e0).ToString());
        T("doc.str", () => doc.ToString());
        T("doc.kind", () => doc.NodeKind);
        T("doc.outer", () => doc.OutermostElement!.NodeName);
        T("doc.attr", () => doc.OutermostElement!.GetAttributeValue(new QName("x")));
        var xp = proc.NewXPathCompiler();
        T("xp.count", () => xp.Evaluate("count(//b)", doc));
        T("xp.single", () => xp.EvaluateSingle("//b[2]/@y", doc)!.StringValue);
        T("xp.seq", () => xp.Evaluate("(1, 2.5, 'a', true())", null));
        var xpv = proc.NewXPathCompiler();
        xpv.DeclareVariable(new QName("v"), XdmAtomicType.Integer, OccurrenceIndicator.One);
        T("xp.var", () =>
        {
            var s = xpv.Compile("$v * 2").Load();
            s.SetVariable(new QName("v"), new XdmAtomicValue(21));
            return s.Evaluate();
        });
        T("xp.varType", () =>
        {
            var s = xpv.Compile("$v * 2").Load();
            s.SetVariable(new QName("v"), new XdmAtomicValue("x"));
            return s.Evaluate();
        });
        T("xp.undeclared", () =>
        {
            var s = xpv.Compile("1").Load();
            s.SetVariable(new QName("w"), new XdmAtomicValue(1));
            return s.Evaluate();
        });
        T("xp.static", () => xp.Compile("1 +"));
        T("xp.dynamic", () => xp.Evaluate("1 div 0", null));
        T("xp.missingVar", () => xpv.Evaluate("$v", null));
        T("xp.ebv", () =>
        {
            var s = xp.Compile("//b").Load();
            s.ContextItem = doc;
            return s.EffectiveBooleanValue();
        });
        T("xp.resultType", () =>
        {
            var e = xp.Compile("//b");
            return e.ResultItemType + " " + e.ResultCardinality.ToDisplayString();
        });
        T("xp.vars", () => xpv.Compile("$v").ExternalVariables.Select(q => q.ToString()).ToList());
        T("xp.pattern", () =>
        {
            var s = xp.CompilePattern("b[@y]").Load();
            s.ContextItem = xp.EvaluateSingle("//b[2]", doc);
            var r1 = s.EffectiveBooleanValue();
            s.ContextItem = xp.EvaluateSingle("//b[1]", doc);
            return Fmt(r1) + " " + Fmt(s.EffectiveBooleanValue());
        });
        T("xp.iter", () => xp.Compile("//b/string()").Load().Select(i => i.StringValue).ToList());
        xp.DeclareNamespace("q", "urn:q");
        T("xp.ns", () => xp.Evaluate("QName('urn:q', 'q:z') eq xs:QName('q:z')", null));
        T("xp.version", () => xp.LanguageVersion);
        T("xp.decfmt", () =>
        {
            var c = proc.NewXPathCompiler();
            c.SetDecimalFormatProperty("decimal-separator", ",");
            c.SetDecimalFormatProperty("grouping-separator", ".");
            return c.Evaluate("format-number(1234.5, '#.##0,00')", null);
        });
        T("xp.decfmtBad", () =>
        {
            var c = proc.NewXPathCompiler();
            c.SetDecimalFormatProperty("decimal-separator", "ab");
            return "ok";
        });
        var ser = proc.NewSerializer();
        ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        T("ser.node", () => ser.SerializeNodeToString(doc));
        var ser2 = proc.NewSerializer();
        ser2.SetOutputProperty(Serializer.Property.Method, "json");
        T("ser.json", () => ser2.SerializeToString(xp.Evaluate("map{'a': [1, 'x']}", null)));
        T("ser.indent", () =>
        {
            var w = new StringWriter();
            var s = proc.NewSerializer(w);
            s.SetOutputProperty(Serializer.Property.Indent, "yes");
            s.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
            s.SerializeNode(doc);
            return w.ToString();
        });
        // A .NET enum has no toString of its own: PropertyClarkName gives the Java's toString.
        T("ser.prop", () => Serializer.PropertyClarkName(Serializer.GetProperty(new QName("indent"))));
        T("map.get", () =>
        {
            var x = XdmMap.MakeMap(new Dictionary<string, int> { ["a"] = 1 });
            return x.Get("a") + " " + x.Size + " " + Fmt(x.ContainsKey(new XdmAtomicValue("b")));
        });
        T("map.str", () => XdmMap.MakeMap(new Dictionary<string, string> { ["k"] = "v" }).ToString());
        T("arr.str", () => XdmArray.MakeArray(new object[] { 1, "b", true }).ToString());
        T("arr.get", () => XdmArray.MakeArray(new object[] { 1, "b" }).Get(1));
        T("stream.count", () => doc.Select(Descendant("b")).AsListOfNodes().Count);
        T("stream.attr", () => doc.Select(Descendant().Then(Saxon.Api.Streams.Steps.Attribute("y"))).AsString());
        T("stream.path", () => doc.Select(Path("a", "b")).AsList().Count);
        T("stream.text", () => doc.Select(Descendant(n => Saxon.Api.Streams.Predicates.IsText()(n))).AsList().Count);
        T("stream.untilInc", () => doc.Select(Descendant()).UntilFirstInclusive(IsB).Select(n => Fmt(n.NodeKind)).ToList());
        T("stream.untilExc", () => doc.Select(Descendant()).UntilFirstExclusive(IsB).Select(n => Fmt(n.NodeKind)).ToList());
        T("stream.atomize", () => doc.Select(Descendant("b").Then(Atomize())).AsListOfAtomic());
        proc.RegisterExtensionFunction(new Twice());
        var xp2 = proc.NewXPathCompiler();
        xp2.DeclareNamespace("e", "urn:ext");
        T("ext.call", () => xp2.Evaluate("e:twice(21)", null));
        T("ext.untyped", () => xp2.Evaluate("e:twice(xs:untypedAtomic('4'))", null));
        T("ext.badArg", () => xp2.Evaluate("e:twice('x')", null));
        var itf = new ItemTypeFactory(proc);
        T("itf.atomic", () => itf.GetAtomicType(new QName("http://www.w3.org/2001/XMLSchema", "integer")));
        T("itf.matches", () => Fmt(XdmAtomicType.Decimal.Matches(new XdmAtomicValue(3))) + " " + Fmt(XdmAtomicType.String.Matches(new XdmAtomicValue(3))));
        T("itf.parse", () => itf.ParseItemType("element(b)"));
        T("itf.piNoNs", () => itf.GetItemType(XdmNodeKind.ProcessingInstruction, new QName("pi")));
        T("itf.piNs", () => itf.GetItemType(XdmNodeKind.ProcessingInstruction, new QName("urn:x", "pi")));
        T("itf.map", () => itf.GetMapType(XdmAtomicType.String, XdmSequenceType.MakeSequenceType(XdmAtomicType.Integer, OccurrenceIndicator.One)));
        T("fn.call", () => XdmFunctionItem.GetSystemFunction(proc, new QName(Fn, "upper-case"), 1)!.Call(proc, new XdmAtomicValue("abc")));
        T("value.str", () => xp.Evaluate("(1, 'a', parse-xml-fragment('<e/>'))", null).ToString());
        T("value.size", () => xp.Evaluate("(1, 'a', parse-xml-fragment('<e/>'))", null).Count);
        T("dest.xdm", () =>
        {
            var d = new XdmDestination();
            db.Parse(new StreamSource(new StringReader("<z>1</z>"), null), d);
            return d.XdmNode;
        });
        T("dest.raw", () =>
        {
            var d = new RawDestination();
            proc.WriteXdmValue(xp.Evaluate("(1, 2)", null), d);
            return d.XdmValue;
        });
        T("ws.all", () =>
        {
            var b = proc.NewDocumentBuilder();
            b.WhitespaceStrippingPolicy = WhitespaceStrippingPolicy.All;
            return Build(b, "<a> <b/> </a>");
        });
        T("ws.custom", () =>
        {
            var b = proc.NewDocumentBuilder();
            b.WhitespaceStrippingPolicy = WhitespaceStrippingPolicy.MakeCustomPolicy(q => q.LocalName == "a");
            return Build(b, "<a> <b> </b> </a>");
        });
        T("db.notWf", () => Build(db, "<a>"));
        T("db.lines", () =>
        {
            var b = proc.NewDocumentBuilder();
            b.LineNumbering = true;
            var d = Build(b, "<a>\n<b/></a>");
            return xp.EvaluateSingle("//b", d) is XdmNode n ? n.LineNumber : -1;
        });
        proc.DeclareCollation("urn:ci", StringComparer.OrdinalIgnoreCase);
        T("coll.compare", () => xp.Evaluate("compare('a', 'A', 'urn:ci')", null));
        T("coll.distinct", () => xp.Evaluate("count(distinct-values(('a', 'A'), 'urn:ci'))", null));
        T("coll.redeclare", () =>
        {
            proc.DeclareCollation("http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive", StringComparer.OrdinalIgnoreCase);
            return "ok";
        });
        T("seqtype", () => XdmSequenceType.MakeSequenceType(XdmAtomicType.String, OccurrenceIndicator.ZeroOrMore).Occurrence.ToDisplayString());
        T("node.axis", () =>
        {
            var l = new List<string>();
            using var it = doc.OutermostElement!.EnumerateAxis(XdmAxis.Child);
            while (it.MoveNext())
            {
                l.Add(Fmt(it.Current.NodeKind));
            }
            return l;
        });
        T("node.parent", () => doc.OutermostElement!.Parent!.NodeKind);
        T("node.typed", () => doc.OutermostElement!.TypedValue);
        RunXsltAndXQuery(proc, db, doc, xml);
    }

    private const string Xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f' exclude-result-prefixes='#all'>"
        + "<xsl:param name='p' select='0'/><xsl:strip-space elements='*'/><xsl:output omit-xml-declaration='yes'/>"
        + "<xsl:template match='/'><out n='{count(//b)}' p='{$p}' t='{count(//text())}'/></xsl:template>"
        + "<xsl:template name='main'><m><xsl:value-of select='$p + 1'/></m></xsl:template>"
        + "<xsl:function name='f:double' visibility='public'><xsl:param name='x' as='xs:integer'/><xsl:sequence select='$x * 2'/></xsl:function>"
        + "</xsl:stylesheet>";

    private const string Local = "http://www.w3.org/2005/xquery-local-functions";

    private static StreamSource Src(string text) => new(new StringReader(text), null);

    private void RunXsltAndXQuery(Processor proc, DocumentBuilder db, XdmNode doc, string xml)
    {
        var xc = proc.NewXsltCompiler();
        var xe = xc.Compile(Src(Xsl));
        T("xslt.apply", () =>
        {
            var tr = xe.Load30();
            var w = new StringWriter();
            tr.ApplyTemplates(doc.AsSource(), tr.NewSerializer(w));
            return w;
        });
        T("xslt.globalItem", () =>
        {
            var tr = xe.Load30();
            tr.SetGlobalContextItem(doc);
            var w = new StringWriter();
            tr.ApplyTemplates(doc, tr.NewSerializer(w));
            return w;
        });
        T("xslt.param", () =>
        {
            var tr = xe.Load30();
            tr.SetStylesheetParameters(new Dictionary<QName, XdmValue> { [new QName("p")] = new XdmAtomicValue(5) });
            var w = new StringWriter();
            tr.ApplyTemplates(doc.AsSource(), tr.NewSerializer(w));
            return w;
        });
        T("xslt.callTemplate", () => xe.Load30().CallTemplate(new QName("main")));
        T("xslt.callFunction", () => xe.Load30().CallFunction(new QName("urn:f", "double"), [new XdmAtomicValue(21)]));
        T("xslt.callFunctionBad", () => xe.Load30().CallFunction(new QName("urn:f", "triple"), [new XdmAtomicValue(21)]));
        T("xslt.params", () => xe.GlobalParameters.Keys.Select(q => q.ToString()).OrderBy(q => q, StringComparer.Ordinal).ToList());
        T("xslt.legacy", () =>
        {
            var tr = xe.Load();
            tr.Source = Src(xml);
            tr.SetParameter(new QName("p"), new XdmAtomicValue(2));
            var d = new XdmDestination();
            tr.Destination = d;
            tr.Transform();
            return d.XdmNode;
        });
        T("xslt.docDest", () =>
        {
            var tr = xe.Load30();
            var d = new XdmDestination();
            db.Parse(Src(xml), tr.AsDocumentDestination(d));
            return d.XdmNode;
        });
        T("xslt.static", () =>
        {
            var c = proc.NewXsltCompiler();
            var errs = new List<IXmlProcessingError>();
            c.SetErrorList(errs);
            try
            {
                c.Compile(Src("<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:template match='/'><xsl:value-of select='1 +'/></xsl:template></xsl:stylesheet>"));
                return "ok";
            }
            catch (SaxonApiException)
            {
                return errs.Count + " " + errs[0].ErrorCode!.LocalPart;
            }
        });
        T("xslt.version", () => xc.XsltLanguageVersion);
        T("xslt.edition", () =>
        {
            proc.NewXsltCompiler().TargetEdition = "XX";
            return "ok";
        });
        T("xslt.package", () =>
        {
            var c = proc.NewXsltCompiler();
            var pk = c.CompilePackage(Src("<xsl:package name='urn:pk' package-version='1.2' version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:g='urn:g'><xsl:function name='g:hi' visibility='public'><xsl:sequence select='\"hi\"'/></xsl:function></xsl:package>"));
            c.ImportPackage(pk);
            var e = c.Compile(Src("<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:g='urn:g'><xsl:use-package name='urn:pk' package-version='1.*'/><xsl:template name='xsl:initial-template'><r><xsl:value-of select='g:hi()'/></r></xsl:template></xsl:stylesheet>"));
            return pk.Name + " " + pk.Version + " " + e.Load30().CallTemplate(null);
        });
        var xq = proc.NewXQueryCompiler();
        T("xq.eval", () =>
        {
            var ev = xq.Compile("for $b in //b return string($b)").Load();
            ev.SetContextItem(doc);
            return ev.Evaluate();
        });
        T("xq.ext", () =>
        {
            var ev = xq.Compile("declare variable $v external; $v + 1").Load();
            ev.SetExternalVariable(new QName("v"), new XdmAtomicValue(41));
            return ev.EvaluateSingle();
        });
        T("xq.run", () =>
        {
            var ev = xq.Compile("<r>{1 to 3}</r>").Load();
            var w = new StringWriter();
            var s = proc.NewSerializer(w);
            s.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
            ev.Run(s);
            return w;
        });
        T("xq.static", () =>
        {
            var c = proc.NewXQueryCompiler();
            var errs = new List<IXmlProcessingError>();
            c.SetErrorList(errs);
            try
            {
                c.Compile("1 +");
                return "ok";
            }
            catch (SaxonApiException e)
            {
                return errs.Count + " " + e.ErrorCode!.LocalName;
            }
        });
        T("xq.dynamic", () => xq.Compile("1 div 0").Load().Evaluate());
        T("xq.call", () => xq.Compile("declare function local:f($x as xs:integer) { $x * 2 }; 0").Load()
            .CallFunction(new QName(Local, "f"), new XdmAtomicValue("4", XdmAtomicType.UntypedAtomic)));
        T("xq.callMissing", () => xq.Compile("1").Load().CallFunction(new QName(Local, "g")));
        T("xq.resultType", () =>
        {
            var e = xq.Compile("1 to 3");
            return e.ResultItemType + " " + e.ResultCardinality;
        });
        T("xq.version", () => xq.LanguageVersion);
        T("xq.notExternal", () =>
        {
            var ev = xq.Compile("declare context item := 1; .").Load();
            ev.SetContextItem(new XdmAtomicValue(2));
            return "ok";
        });
        T("xq.iter", () =>
        {
            var l = new List<string>();
            foreach (var i in xq.Compile("('x', 'y')").Load())
            {
                l.Add(i.StringValue);
            }
            return l;
        });
        T("xq.asDest", () =>
        {
            var ev = xq.Compile("count(//b)").Load();
            var d = new RawDestination();
            var n = 0;
            d.OnClose(() => n++);
            ev.Destination = d;
            db.Parse(Src(xml), ev);
            return d.XdmValue + " " + n;
        });
        T("xq.library", () =>
        {
            xq.CompileLibrary("module namespace m = 'urn:m'; declare function m:f() { 1 };");
            return "ok";
        });
        T("tr.mapOption", () => proc.NewXPathCompiler().Evaluate("transform(map{'stylesheet-text': '<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template name=\"xsl:initial-template\"><r/></xsl:template></xsl:stylesheet>', 'stylesheet-params': map{}})?output", null));
        T("xq.fileBase", () =>
        {
            var c = proc.NewXQueryCompiler();
            var f = System.IO.Path.GetTempFileName();
            try
            {
                File.WriteAllText(f, "1 +");
                try
                {
                    c.Compile(new FileInfo(f));
                }
                catch (SaxonApiException)
                {
                    // expected
                }
                return c.BaseUri is null ? "null" : "file";
            }
            finally
            {
                File.Delete(f);
            }
        });
        const string du = "http://example.com/d.xml";
        const string docXp = "doc('" + du + "')/d/string()";
        T("rr.selector", () =>
        {
            var s = proc.NewXPathCompiler().Compile(docXp).Load();
            s.ResourceResolver = Supply(du, "<d>sel</d>");
            return s.Evaluate();
        });
        T("rr.selectorNone", () => proc.NewXPathCompiler().Compile("doc-available('" + du + "')").Load().Evaluate());
        T("rr.selectorFirst", () =>
        {
            var p2 = new Processor(false);
            p2.UnderlyingConfiguration.ResourceResolver = Supply(du, "<d>config</d>");
            var s = p2.NewXPathCompiler().Compile(docXp).Load();
            s.ResourceResolver = Supply(du, "<d>sel</d>");
            return s.Evaluate();
        });
        T("rr.selectorFallback", () =>
        {
            var p2 = new Processor(false);
            p2.UnderlyingConfiguration.ResourceResolver = Supply(du, "<d>config</d>");
            var s = p2.NewXPathCompiler().Compile(docXp).Load();
            s.ResourceResolver = Supply("http://example.com/other.xml", "<d>other</d>");
            return s.Evaluate();
        });
        T("rr.xslt", () =>
        {
            var e = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
                "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:template name='xsl:initial-template'><r><xsl:value-of select=\"doc('" + du + "')/d, document('" + du + "')/d\"/></r></xsl:template></xsl:stylesheet>"), null));
            var tr = e.Load30();
            tr.ResourceResolver = Supply(du, "<d>x</d>");
            return tr.CallTemplate(null);
        });
        T("rr.xquery", () =>
        {
            var ev = proc.NewXQueryCompiler().Compile("declare function local:f() { " + docXp + " }; local:f#0()").Load();
            ev.ResourceResolver = Supply(du, "<d>q</d>");
            return ev.Evaluate();
        });
        T("rr.transform", () =>
        {
            var s = proc.NewXPathCompiler().Compile("string(transform(map{'stylesheet-location': 'http://example.com/s.xsl', 'initial-template': QName('http://www.w3.org/1999/XSL/Transform', 'initial-template')})?output)").Load();
            var st = Supply("http://example.com/s.xsl", "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:template name='xsl:initial-template'><xsl:value-of select=\"doc('" + du + "')/d\"/></xsl:template></xsl:stylesheet>");
            var dr = Supply(du, "<d>inner</d>");
            s.ResourceResolver = new Chain(st, dr);
            return s.Evaluate();
        });
    }

    // A resource resolver that supplies one document by its absolute URI, and null for others.
    private static Supplier Supply(string uri, string text) => new(uri, text);

    private sealed class Supplier(string uri, string text) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) =>
            request.Uri == uri ? new StreamSource(new StringReader(text), uri) : null;
    }

    private sealed class Chain(IResourceResolver a, IResourceResolver b) : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) => a.Resolve(request) ?? b.Resolve(request);
    }

    [Fact]
    public void TheApiAnswersAsTheJavaDoes()
    {
        RunAll();
        var dir = System.IO.Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Api");
        var expected = File.ReadAllLines(System.IO.Path.Combine(dir, "ApiReference.expected.txt"));
        var failures = new List<string>();
        Assert.Equal(expected.Length, _out.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            // The Java's exceptions have .NET names in the port.
            var want = expected[i]
                .Replace("!IllegalArgumentException ", "!ArgumentException ")
                .Replace("!IllegalStateException ", "!InvalidOperationException ")
                .Replace("!UnsupportedOperationException ", "!NotSupportedException ");
            var got = _out[i];
            if (Differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, key + ": " + diff.TrimEnd('*'));
                want = key + ": " + diff;
            }
            var ok = want.EndsWith("*", StringComparison.Ordinal) ? got.StartsWith(want.TrimEnd('*'), StringComparison.Ordinal) : got == want;
            if (!ok)
            {
                failures.Add("expected " + want + "\n     got " + got);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
