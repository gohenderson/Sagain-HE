// Ported from net/sf/saxon/trace/TimingTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Diagnostics;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Value;
using TreeModel = Sagain.Om.TreeModel;

namespace Sagain.Trace;

/// <summary>
/// The trace listener for profiling (the command line's <c>-TP</c>): measures the time spent in
/// each template, function and global variable, and at the end writes an HTML report made by a
/// stylesheet (<c>profile.xsl</c>, or one supplied).
/// </summary>
/// <remarks>
/// Times are read from <see cref="Stopwatch"/> where the Java uses <c>System.nanoTime</c>.
/// </remarks>
internal class TimingTraceListener : ITraceListener
{
    private Uri? _stylesheet;
    private PreparedStylesheet? _reportingStylesheet;
    private readonly Stack<TimingRun> _transformStack = new();
    private Configuration? _config;
    private Logger _out = new StandardLogger();

    private sealed class ComponentMetrics
    {
        public ITraceableComponent Component = null!;
        public IDictionary<string, object?> Properties = null!;
        public long Gross;
        public long Net;
        public long Count;
    }

    /// <inheritdoc/>
    public void SetOutputDestination(Logger stream) => _out = stream ?? throw new ArgumentNullException(nameof(stream));

    /// <summary>Sets the stylesheet that makes the report from the timings, in place of <c>profile.xsl</c>.</summary>
    /// <param name="stylesheet">The stylesheet's URI.</param>
    public void SetStylesheet(Uri stylesheet) => _stylesheet = stylesheet;

    /// <inheritdoc/>
    public void Open(Controller controller)
    {
        _config = (controller ?? throw new ArgumentNullException(nameof(controller))).Configuration;
        var depth = _transformStack.Count;
        _transformStack.Push(new TimingRun(controller, depth));
    }

    /// <inheritdoc/>
    public void Close()
    {
        try
        {
            _reportingStylesheet ??= GetStyleSheet();
            var run = _transformStack.Pop();
            run.Complete(_reportingStylesheet, _out);
        }
        catch (XPathException)
        {
            // As in the Java, a failure to make the report is ignored.
        }
    }

    /// <inheritdoc/>
    public void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context) =>
        _transformStack.Peek().Enter(instruction, properties);

    /// <inheritdoc/>
    public void Leave(ITraceable instruction) => _transformStack.Peek().Leave(instruction);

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

    /// <summary>Compiles the stylesheet that makes the report.</summary>
    /// <exception cref="XPathException">It has static errors.</exception>
    protected PreparedStylesheet GetStyleSheet()
    {
        using var input = GetStylesheetInputStream();
        var ss = new StreamSource(input, _stylesheet is null ? "profile.xsl" : _stylesheet.ToString());
        var info = _config!.DefaultXsltCompilerInfo;
        return Compilation.CompileSingletonPackage(_config, info, ss);
    }

    /// <summary>The text of the stylesheet that makes the report: the one supplied, if it can be
    /// read, otherwise <c>profile.xsl</c>.</summary>
    protected Stream GetStylesheetInputStream()
    {
        if (_stylesheet is not null)
        {
            try
            {
                return Resource.ResourceLoader.UrlStream(_config, _stylesheet.AbsoluteUri);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("Unable to read " + _stylesheet + "; using default stylesheet for -TP output");
            }
        }
        return typeof(TimingTraceListener).Assembly.GetManifestResourceStream("Saxon.Data.profile.xsl")
               ?? throw new InvalidOperationException("The profile.xsl resource is missing");
    }

    private sealed class TimingRun
    {
        private long _tTotal;
        private readonly Stack<ComponentMetrics> _metrics = new();
        private readonly Dictionary<ITraceable, ComponentMetrics> _instructMap = new(Z.IdentityComparer<ITraceable>.Instance);
        private readonly Configuration _config;
        private readonly DateTimeValue _startTime;
        private string? _executableUri;
        private readonly int _depth;
        private readonly Dictionary<ITraceable, int> _recursionDepth = new(Z.IdentityComparer<ITraceable>.Instance);
        private readonly HostLanguage _lang;

        public TimingRun(Controller controller, int depth)
        {
            _config = controller.Configuration;
            _lang = controller.Executable!.HostLanguage;
            _tTotal = Stopwatch.GetTimestamp();
            _startTime = controller.CurrentDateTime;
            _depth = depth;
        }

        // Stopwatch ticks as nanoseconds
        private static long Nanos(long ticks) => (long)(ticks * (1_000_000_000.0 / Stopwatch.Frequency));

        public void Enter(ITraceable instruction, IDictionary<string, object?> properties)
        {
            if (_executableUri is null && instruction.Location.SystemId is not null)
            {
                _executableUri = instruction.Location.SystemId;
            }
            if (IsTarget(instruction))
            {
                var start = Stopwatch.GetTimestamp();
                var metric = new ComponentMetrics
                {
                    Component = (ITraceableComponent)instruction,
                    Properties = properties,
                    Gross = start,
                };
                _metrics.Push(metric);
                _recursionDepth[instruction] = _recursionDepth.TryGetValue(instruction, out var depth) ? depth + 1 : 0;
            }
        }

        public void Leave(ITraceable instruction)
        {
            if (IsTarget(instruction))
            {
                var metric = _metrics.Peek();
                var duration = Nanos(Stopwatch.GetTimestamp() - metric.Gross);
                metric.Net = duration - metric.Net;
                metric.Gross = duration;
                if (!_instructMap.TryGetValue(instruction, out var foundInstructDetails))
                {
                    metric.Count = 1;
                    _instructMap[instruction] = metric;
                }
                else
                {
                    foundInstructDetails.Count++;
                    var depth = --_recursionDepth[instruction];
                    if (depth == 0)
                    {
                        foundInstructDetails.Gross += metric.Gross;
                    }
                    foundInstructDetails.Net += metric.Net;
                }
                _metrics.Pop();
                if (_metrics.Count > 0)
                {
                    var parentInstruct = _metrics.Peek();
                    parentInstruct.Net += duration;
                }
            }
        }

        private static bool IsTarget(ITraceable traceable) =>
            traceable is UserFunction or GlobalVariable or NamedTemplate or TemplateRule;

        public void Complete(PreparedStylesheet sheet, Logger output)
        {
            _tTotal = Nanos(Stopwatch.GetTimestamp() - _tTotal);
            try
            {
                var controller = sheet.NewController();
                var props = new SerializationProperties();
                props.SetProperty("method", "html");
                props.SetProperty("indent", "yes");
                controller.TraceListener = null;
                var parameters = new GlobalParameterSet();
                parameters.Put(NamespaceUri.Null.QName("lang"), StringValue.Bmp(_lang == HostLanguage.XSLT ? "XSLT" : "XQuery"));
                parameters.Put(NamespaceUri.Null.QName("startTime"), _startTime);
                parameters.Put(NamespaceUri.Null.QName("executableUri"), StringValue.Bmp(_executableUri ?? ""));
                parameters.Put(NamespaceUri.Null.QName("nested"), BooleanValue.Get(_depth > 0));
                controller.InitializeController(parameters);
                // The Java's TransformerReceiver: build the document, then transform it.
                var builder = TreeModel.TinyTree.MakeBuilder(controller.MakePipelineConfiguration());
                var stripper = controller.MakeStripper(builder);
                var push = new PushToReceiver(stripper);
                var doc = push.Document(true);
                var trace = doc.Element("trace")
                    .Attribute("t-total", JavaNumbers.DoubleToString((double)_tTotal / 1000000));
                foreach (var ins in _instructMap.Values)
                {
                    var fn = trace.Element("fn");
                    string name;
                    if (ins.Component.ObjectName is not null)
                    {
                        name = ins.Component.ObjectName.DisplayName;
                        fn.Attribute("name", name);
                    }
                    else if (Get(ins.Properties, "name") is { } n)
                    {
                        fn.Attribute("name", n.ToString());
                    }
                    if (Get(ins.Properties, "match") is { } m)
                    {
                        fn.Attribute("match", m.ToString());
                    }
                    if (Get(ins.Properties, "mode") is { } md)
                    {
                        fn.Attribute("mode", md.ToString());
                    }
                    fn.Attribute("construct", ins.Component.TracingTag)
                        .Attribute("file", ins.Component.Location.SystemId)
                        .Attribute("count", ins.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .Attribute("t-sum-net", JavaNumbers.DoubleToString((double)ins.Net / 1000000))
                        .Attribute("t-avg-net", JavaNumbers.DoubleToString(ins.Net / (double)ins.Count / 1000000))
                        .Attribute("t-sum", JavaNumbers.DoubleToString((double)ins.Gross / 1000000))
                        .Attribute("t-avg", JavaNumbers.DoubleToString(ins.Gross / (double)ins.Count / 1000000))
                        .Attribute("line", ins.Component.Location.LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .Close();
                }
                doc.Close();
                var root = builder.CurrentRoot ?? throw new XPathException("No source document has been built");
                var result = _config.SerializerFactory.GetReceiver(LoggerOutput.For(output), props,
                                                                   controller.MakePipelineConfiguration());
                controller.SetGlobalContextItem(root);
                controller.ApplyTemplates(root, result);
            }
            catch (XPathException e)
            {
                Console.Error.WriteLine("Unable to transform timing profile information: " + e.Message);
            }
            catch (SaxonApiException e)
            {
                Console.Error.WriteLine("Unable to generate timing profile information: " + e.Message);
            }
        }

        private static object? Get(IDictionary<string, object?> map, string key) =>
            map.TryGetValue(key, out var v) ? v : null;
    }
}
