// New in the port: tests of trace listeners that the reference answers (TraceReferenceTests)
// don't hold: the Java bugs the port doesn't keep, each by name, and the API's listeners.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Tests.Trace;

public class TraceTests
{
    private readonly Processor _proc = new(false);

    // Records what it is told, as "event:tag" strings.
    private sealed class Recorder : ITraceListener
    {
        public List<string> Events { get; } = [];

        public void SetOutputDestination(Logger stream)
        {
        }

        public void Open(Controller controller) => Events.Add("open");

        public void Close() => Events.Add("close");

        public void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context) =>
            Events.Add("enter:" + Tag(instruction));

        public void Leave(ITraceable instruction) => Events.Add("leave:" + Tag(instruction));

        public void StartCurrentItem(IItem currentItem) => Events.Add("item");

        public void EndCurrentItem(IItem currentItem) => Events.Add("/item");

        public object? Checkpoint() => null;

        public void Recover(object? checkpoint, XPathException err)
        {
        }

        public void StartRuleSearch() => Events.Add("search");

        public void EndRuleSearch(object rule, Mode mode, IItem item) => Events.Add("found");

        private static string Tag(ITraceable t) => t is Expression e ? e.TracingTag : t.GetType().Name;
    }

    [Fact]
    public void AMulticasterForwardsTheEndOfARuleSearch()
    {
        // Bug 108.
        var a = new Recorder();
        var b = new Recorder();
        var m = TraceEventMulticaster.Add(a, b)!;
        Assert.IsType<TraceEventMulticaster>(m);
        m.StartRuleSearch();
        m.EndRuleSearch("rule", new SimpleMode(new StructuredQName("", "", "m")), new Sagain.Value.StringValue("x"));
        Assert.Equal(["search", "found"], a.Events);
        Assert.Equal(["search", "found"], b.Events);
        Assert.Same(a, TraceEventMulticaster.Remove(m, b));
    }

    [Fact]
    public void ATransformerTellsItsListenerWhatRuns()
    {
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
            + "<xsl:template match='/'><r><xsl:apply-templates select='a/b'/></r></xsl:template>"
            + "<xsl:template match='b'><xsl:value-of select='.'/></xsl:template>"
            + "</xsl:stylesheet>";
        var compiler = _proc.NewXsltCompiler();
        compiler.CompileWithTracing = true;
        var tr = compiler.Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        var recorder = new Recorder();
        tr.TraceListener = recorder;
        var w = new StringWriter();
        var doc = _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader("<a><b>1</b><b>2</b></a>"), null));
        tr.ApplyTemplates(doc.AsSource(), _proc.NewSerializer(w));
        Assert.EndsWith("<r>12</r>", w.ToString(), StringComparison.Ordinal);
        Assert.Equal("open", recorder.Events[0]);
        Assert.Equal("close", recorder.Events[recorder.Events.Count - 1]);
        Assert.Equal(1, recorder.Events.Count(e => e == "enter:xsl:apply-templates"));
        Assert.Equal(3, recorder.Events.Count(e => e == "enter:TemplateRule"));
        Assert.Equal(2, recorder.Events.Count(e => e == "enter:xsl:value-of"));
        Assert.Equal(recorder.Events.Count(e => e.StartsWith("enter:", StringComparison.Ordinal)),
                     recorder.Events.Count(e => e.StartsWith("leave:", StringComparison.Ordinal)));
        Assert.Equal(3, recorder.Events.Count(e => e == "found"));
    }

    [Fact]
    public void AQueryTellsItsListenerWhatRuns()
    {
        var compiler = _proc.NewXQueryCompiler();
        compiler.CompileWithTracing = true;
        var ev = compiler.Compile("declare function local:f($x) { <e>{$x}</e> }; <r>{local:f(1), local:f(2)}</r>").Load();
        var recorder = new Recorder();
        ev.TraceListener = recorder;
        Assert.Equal("<r><e>1</e><e>2</e></r>", ev.EvaluateSingle()!.ToString().Replace("\n", "").Replace(" ", ""));
        Assert.Equal(2, recorder.Events.Count(e => e == "enter:UserFunction"));
        Assert.Equal(3, recorder.Events.Count(e => e.StartsWith("enter:", StringComparison.Ordinal) && e.EndsWith("element", StringComparison.Ordinal)));
    }

    [Fact]
    public void CoverageOfAQueryWithOrderByOrGroupBy()
    {
        // Bug 109.
        var injector = new XQueryCoverageCodeInjector();
        var compiler = _proc.NewXQueryCompiler();
        compiler.UnderlyingStaticContext.CodeInjector = injector;
        var q = compiler.Compile("let $d := <a><b>3</b><b>1</b><b>2</b></a> for $i in $d/b let $k := $i mod 2 group by $k order by $k return sum($i)");
        Assert.Equal("2 4", string.Join(" ", q.Load().Evaluate().Select(i => i.ToString())));
    }
}
