// Ported from net/sf/saxon/trace/CoverageTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Style;
using Sagain.Trans;

namespace Sagain.Trace;

/// <summary>
/// The trace listener for coverage (the command line's <c>-TC</c>): counts how often each
/// traceable line of the stylesheet or query is executed, and at the end writes an XML report
/// with a <c>T</c> element for each line, executed or not.
/// </summary>
internal class CoverageTraceListener : ITraceListener
{
    private Configuration? _config;
    private readonly Dictionary<string, CoverageRecord> _histograms = [];
    private readonly Dictionary<string, CoverageRecord>? _queryMap;
    private int _openCount;
    private Logger _out = new StandardLogger();

    /// <summary>A listener that finds the traceable lines of a stylesheet when it opens.</summary>
    public CoverageTraceListener()
    {
    }

    /// <summary>A listener for a query, whose traceable lines the code injector found.</summary>
    /// <param name="queryMap">The lines, by module.</param>
    public CoverageTraceListener(Dictionary<string, CoverageRecord> queryMap)
    {
        _queryMap = queryMap;
    }

    /// <inheritdoc/>
    public void SetOutputDestination(Logger stream) => _out = stream ?? throw new ArgumentNullException(nameof(stream));

    /// <summary>Does nothing, as in the Java.</summary>
    /// <param name="stylesheet">The stylesheet.</param>
#pragma warning disable CA1822 // An instance member, as in the Java
    public void SetStylesheet(Uri stylesheet)
#pragma warning restore CA1822
    {
    }

    /// <inheritdoc/>
    public void Open(Controller controller)
    {
        _openCount++;
        _config = (controller ?? throw new ArgumentNullException(nameof(controller))).Configuration;
        if (_queryMap is not null)
        {
            foreach (var e in _queryMap)
            {
                _histograms[e.Key] = e.Value;
            }
        }
        else
        {
            GetAllTracePoints(controller);
        }
    }

    /// <inheritdoc/>
    public void Close()
    {
        _openCount--;
        if (_openCount > 0)
        {
            return;
        }
        try
        {
            var props = new SerializationProperties();
            props.SetProperty("method", "xml");
            props.SetProperty("indent", "yes");
            var result = _config!.SerializerFactory.GetReceiver(LoggerOutput.For(_out), props, _config.MakePipelineConfiguration());
            var push = new PushToReceiver(result);
            var doc = push.Document(true);
            var root = doc.Element("coverage");
            foreach (var entry in AbstractTraceListener.JavaHashMapOrder(_histograms))
            {
                var module = entry.Key;
                var group = root.Element(new QName("module")).Attribute(new QName("module"), module);
                var record = entry.Value;
                foreach (var lineno in record.CoveredLines())
                {
                    group.Element(new QName("T"))
                        .Attribute(new QName("line"), lineno.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .Attribute(new QName("count"), record.GetCover(lineno).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            doc.Close();
        }
        catch (Exception e) when (e is SaxonApiException or XPathException)
        {
            // As in the Java, a failure to write the report is ignored.
        }
    }

    /// <inheritdoc/>
    public void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context)
    {
        if (instruction is ComponentTracer ct)
        {
            var body = ct.Body;
            Enter(body is TraceExpression te ? te.Body : body, properties, context);
            return;
        }
        var loc = instruction?.Location;
        if (loc?.SystemId is null || loc.LineNumber <= 0)
        {
            return;
        }
        if (!_histograms.TryGetValue(loc.SystemId, out var record))
        {
            record = new CoverageRecord();
            _histograms[loc.SystemId] = record;
        }
        record.AddCover(loc.LineNumber);
    }

    /// <inheritdoc/>
    public void Leave(ITraceable instruction)
    {
    }

    /// <inheritdoc/>
    public void StartCurrentItem(IItem currentItem)
    {
    }

    /// <inheritdoc/>
    public void EndCurrentItem(IItem currentItem)
    {
    }

    /// <summary>Does nothing: null.</summary>
    public object? Checkpoint() => null;

    /// <summary>Does nothing.</summary>
    /// <param name="checkpoint">The checkpoint.</param>
    /// <param name="err">The error.</param>
    public void Recover(object? checkpoint, XPathException err)
    {
    }

    /// <summary>Does nothing.</summary>
    public void StartRuleSearch()
    {
    }

    /// <summary>Does nothing.</summary>
    /// <param name="rule">The rule.</param>
    /// <param name="mode">The mode.</param>
    /// <param name="item">The item.</param>
    public void EndRuleSearch(object rule, Mode mode, IItem item)
    {
    }

    private void GetAllTracePoints(Controller controller)
    {
        var exec = controller.Executable!;
        foreach (var pack in exec.Packages)
        {
            if (pack is StylesheetPackage ssPack)
            {
                foreach (var component in ssPack.ComponentIndex.Values)
                {
                    if (component.Actor is Mode mode)
                    {
                        mode.ProcessRules(rule =>
                        {
                            if (rule.Action is TemplateRule t)
                            {
                                UpdateHistograms(t);
                                GatherTracePoints(t.Body);
                            }
                        });
                    }
                    else if (component.Actor is ITraceable traceable)
                    {
                        UpdateHistograms(traceable);
                        GatherTracePoints(component.Actor.Body);
                    }
                }
            }
        }
    }

    private void GatherTracePoints(Expression? expr)
    {
        if (expr is not null)
        {
            if (expr is TraceExpression te)
            {
                if (te.Body is ComponentTracer ct)
                {
                    GatherTracePoints(ct.Body);
                }
                else
                {
                    UpdateHistograms(te.Body);
                }
            }
            foreach (var o in expr.Operands())
            {
                GatherTracePoints(o.ChildExpression);
            }
        }
    }

    private void UpdateHistograms(ITraceable traceable)
    {
        var loc = traceable.Location;
        if (loc?.SystemId is null || loc.LineNumber <= 0)
        {
            return;
        }
        if (!_histograms.TryGetValue(loc.SystemId, out var record))
        {
            record = new CoverageRecord();
            _histograms[loc.SystemId] = record;
        }
        record.AddLocation(loc.LineNumber);
    }
}
