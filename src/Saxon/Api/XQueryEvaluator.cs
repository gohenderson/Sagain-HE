// Ported from net/sf/saxon/s9api/XQueryEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Collections;
using Sagain.Api.Streams;
using Saxon;
using Saxon.Event;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Query;
using Saxon.Serialize;
using Saxon.Trans;
using Saxon.Type.Coercion;

namespace Sagain.Api;

/// <summary>
/// Runs a compiled query once: set the context item and external variables, then evaluate the
/// query or run it to a destination. Made by <see cref="XQueryExecutable.Load"/>. It is also a
/// destination: a document sent to it becomes the context item, and the query runs to
/// <see cref="Destination"/> when the document is complete. (Java <c>s9api.XQueryEvaluator</c>.)
/// </summary>
/// <remarks>
/// Not ported: schema validation of the source, JAXP's <c>URIResolver</c>, trace listeners, streamed queries,
/// XQuery Update (Saxon-EE), and a context value that isn't a single item (XQuery 4.0)
/// (ARCHITECTURE.md, "Differences"). By name: <c>setURIResolver</c> and <c>getURIResolver</c>
/// (JAXP; <see cref="ResourceResolver"/> instead), <c>setErrorListener</c> and
/// <c>getErrorListener</c> (JAXP; <see cref="ErrorReporter"/> instead), and
/// <c>getUpdatedDocuments</c> (XQuery Update).
/// </remarks>
public class XQueryEvaluator : AbstractDestination, IEnumerable<XdmItem>
{
    private readonly Processor _processor;
    private readonly XQueryExpression _expression;
    private Controller? _controller;  // used only when making direct calls to global functions
    private IDestination? _destination;

    internal XQueryEvaluator(Processor processor, XQueryExpression expression)
    {
        _processor = processor;
        _expression = expression;
        UnderlyingQueryContext = new DynamicQueryContext(expression.Configuration);
    }

    /// <summary>The dynamic context the query runs with.</summary>
    internal DynamicQueryContext UnderlyingQueryContext { get; }

    /// <summary>Makes a document the context item: a node is used as it is, and anything
    /// else is parsed.</summary>
    /// <param name="source">The document.</param>
    /// <exception cref="SaxonApiException">The document can't be built, or the query's
    /// context item isn't external.</exception>
    public void SetSource(Source source)
    {
        if (source is NodeSource ns)
        {
            SetContextItem(new XdmNode(ns.Node));
        }
        else
        {
            SetContextItem(_processor.NewDocumentBuilder().Build(source));
        }
    }

    /// <summary>Sets the context item for the query body. Null is ignored.</summary>
    /// <param name="item">The item.</param>
    /// <exception cref="SaxonApiException">The query's context item isn't external.</exception>
    public void SetContextItem(XdmItem? item)
    {
        if (item is not null)
        {
            var gcr = _expression.Executable.GlobalContextRequirement;
            if (gcr is not null && !gcr.IsExternal)
            {
                throw new SaxonApiException("The context item for the query is not defined as external");
            }
            UnderlyingQueryContext.SetContextItem(item.UnderlyingValue.Head()!);
        }
    }

    /// <summary>Sets the context value for the query body. Null is ignored. The port supports
    /// only a single item.</summary>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">The query's context value isn't external, or the
    /// value isn't a single item.</exception>
    public void SetContextValue(XdmValue? value)
    {
        if (value is not null)
        {
            var gcr = _expression.Executable.GlobalContextRequirement;
            if (gcr is not null && !gcr.IsExternal)
            {
                throw new SaxonApiException("The context value for the query is not defined as external");
            }
            if (value.Count != 1)
            {
                throw new SaxonApiException("A context value that is not a single item is not supported");
            }
            UnderlyingQueryContext.SetContextItem(value.UnderlyingValue.Head()!);
        }
    }

    /// <summary>The context item for the query body, or null if none was set. Setting it is
    /// <see cref="SetContextItem"/>.</summary>
    /// <exception cref="SaxonApiException">On set: the query's context item isn't external.</exception>
    public XdmItem? ContextItem
    {
        get => XdmItem.WrapItem(UnderlyingQueryContext.ContextItem);
        set => SetContextItem(value);
    }

    /// <summary>The processor that compiled the query.</summary>
    public Processor Processor => _processor;

    /// <summary>
    /// Whether to validate source documents against a schema. Saxon-HE has no schema processor,
    /// so <see cref="SchemaValidationMode.Strict"/> and <see cref="SchemaValidationMode.Lax"/>
    /// throw <see cref="NotSupportedException"/>.
    /// </summary>
    public SchemaValidationMode SchemaValidationMode
    {
        get => _schemaValidationMode;
        set => _schemaValidationMode = SchemaValidationModes.Check(value);
    }

    private SchemaValidationMode _schemaValidationMode = SchemaValidationMode.Unspecified;

    /// <summary>
    /// Runs an updating query and gives the documents it changed. XQuery Update needs Saxon-EE,
    /// so this throws <see cref="NotSupportedException"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
#pragma warning disable CA1822 // An instance member, as in SaxonCS
    public XdmNode[] RunUpdate() =>
        throw new NotSupportedException("XQuery Update is not available in this port");

    /// <summary>
    /// Runs the query in streaming mode over a document read from a stream. Streaming needs
    /// Saxon-EE, so this throws <see cref="NotSupportedException"/>.
    /// </summary>
    /// <param name="input">The document.</param>
    /// <param name="baseUri">Its base URI.</param>
    /// <param name="destination">Where the result would go.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void RunStreamed(Stream input, Uri baseUri, IDestination destination)
#pragma warning restore CA1822
    {
        _ = input ?? throw new ArgumentNullException(nameof(input));
        _ = baseUri;
        _ = destination ?? throw new ArgumentNullException(nameof(destination));
        throw new NotSupportedException("Streaming is not available in this port");
    }

    /// <summary>The context value, or null if none was set.</summary>
    public XdmValue? ContextValue =>
        UnderlyingQueryContext.ContextValue is { } v ? XdmValue.Wrap(v) : null;

    /// <summary>Supplies the value of an external variable.</summary>
    /// <param name="name">The variable's name.</param>
    /// <param name="value">The value, or null to remove a value supplied earlier.</param>
    public void SetExternalVariable(QName name, XdmValue? value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        UnderlyingQueryContext.SetParameter(name.StructuredQName, value?.UnderlyingValue.Materialize());
    }

    /// <summary>The value supplied for an external variable, or null.</summary>
    /// <param name="name">The variable's name.</param>
    /// <returns>The value, or null.</returns>
    public XdmValue? GetExternalVariable(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var v = UnderlyingQueryContext.Parameters.Get(name.StructuredQName);
        return v is null ? null : XdmValue.Wrap(v);
    }

    /// <summary>
    /// The resource resolver for the documents the query reads (with <c>doc()</c> and its
    /// relatives), asked before the configuration's; null (the default) for the
    /// configuration's alone.
    /// </summary>
    internal IResourceResolver? ResourceResolver
    {
        get => UnderlyingQueryContext.ResourceResolver;
        set => UnderlyingQueryContext.ResourceResolver = value;
    }

    /// <summary>
    /// The resource resolver for the documents read while running, as a
    /// <see cref="Api.ResourceResolver"/>: SaxonCS's shape of <see cref="ResourceResolver"/>.
    /// </summary>
    public ResourceResolver? XmlDocumentResolver
    {
        get => ResourceResolverWrapper.Unwrap(ResourceResolver, _processor);
        set => ResourceResolver = ResourceResolverWrapper.Wrap(value);
    }

    /// <summary>
    /// The resource resolver for <c>unparsed-text()</c> and its relatives, asked before the
    /// UnparsedTextResolver; null (the default) for that alone.
    /// </summary>
    public ResourceResolver? TextResolver
    {
        get => (UnparsedTextResolver as TextResolverWrapper)?.Resolver;
        set
        {
            var fallback = (UnparsedTextResolver as TextResolverWrapper)?.Fallback ?? UnparsedTextResolver ?? _processor.Implementation.UnparsedTextUriResolver;
            UnparsedTextResolver = value is null ? fallback : new TextResolverWrapper(value, fallback);
        }
    }

    /// <summary>The resolver for <c>unparsed-text()</c>, or null for the configuration's. (Java <c>getUnparsedTextURIResolver()</c> and <c>setUnparsedTextURIResolver</c>.)</summary>
    internal IUnparsedTextUriResolver? UnparsedTextResolver
    {
        get => UnderlyingQueryContext.UnparsedTextUriResolver;
        set => UnderlyingQueryContext.UnparsedTextUriResolver = value;
    }

    /// <summary>Where dynamic errors and warnings are reported, or null for the configuration's
    /// error reporter.</summary>
    public ErrorReporter? ErrorReporter
    {
        get => ErrorReporterWrapper.Unwrap(UnderlyingErrorReporter);
        set => UnderlyingErrorReporter = ErrorReporterWrapper.Wrap(value);
    }

    /// <summary>The engine's error reporter that <see cref="ErrorReporter"/> sets.</summary>
    internal IErrorReporter? UnderlyingErrorReporter
    {
        get => UnderlyingQueryContext.ErrorReporter;
        set => UnderlyingQueryContext.ErrorReporter = value;
    }

    /// <summary>The trace listener told of the execution, or null for none: the stylesheet or
    /// query must have been compiled with tracing for it to hear much.</summary>
    internal Saxon.Lib.ITraceListener? TraceListener
    {
        get => UnderlyingQueryContext.TraceListener;
        set => UnderlyingQueryContext.TraceListener = value;
    }

    /// <summary>
    /// Where <c>fn:trace</c> writes: the processor's <see cref="Processor.ErrorWriter"/> unless
    /// set. Setting null writes nothing (when there is no trace listener). Null is also given
    /// when <see cref="TraceFunctionLogger"/> is a logger that isn't a writer's.
    /// </summary>
    public TextWriter? TraceFunctionDestination
    {
        get => (UnderlyingQueryContext.TraceFunctionDestination as StandardLogger)?.Writer;
        set => UnderlyingQueryContext.TraceFunctionDestination = value is null ? null : new StandardLogger(value);
    }

    /// <summary>The engine's <see cref="Logger"/> for <c>fn:trace</c>, or null to write nothing.</summary>
    public Logger? TraceFunctionLogger
    {
        get => UnderlyingQueryContext.TraceFunctionDestination;
        set => UnderlyingQueryContext.TraceFunctionDestination = value;
    }

    /// <summary>Where <see cref="Run()"/>, and a document sent to this evaluator, send the
    /// result. A serializer is told the query's XQuery version, unless it has one.</summary>
    public IDestination? Destination
    {
        get => _destination;
        set
        {
            _destination = value;
            if (value is Serializer serializer &&
                serializer.GetOutputProperty(Serializer.Property.SaxonSpecVersion) is null)
            {
                serializer.SetOutputProperty(
                    Serializer.Property.SaxonSpecVersion,
                    _expression.PackageData.HostLanguageVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }

    /// <summary>Runs the query, sending the result to <see cref="Destination"/>.</summary>
    /// <exception cref="InvalidOperationException">No destination was set.</exception>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void Run()
    {
        if (_destination is null)
        {
            throw new InvalidOperationException("No destination supplied");
        }
        Run(_destination);
    }

    /// <summary>Runs the query, sending the result to a destination, which is then closed.</summary>
    /// <param name="destination">The destination.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void Run(IDestination destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        try
        {
            var output = GetDestinationReceiver(destination);
            _expression.Run(UnderlyingQueryContext, output);
            destination.CloseAndNotify();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Evaluates the query, giving its whole result.</summary>
    /// <returns>The result.</returns>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmValue Evaluate()
    {
        try
        {
            var iter = _expression.Iterator(UnderlyingQueryContext);
            return XdmValue.Wrap(SequenceTool.ToGroundedValue(iter));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Evaluates the query, giving the first item of its result.</summary>
    /// <returns>The first item, or null if the result is empty.</returns>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmItem? EvaluateSingle()
    {
        try
        {
            using var iter = _expression.Iterator(UnderlyingQueryContext);
            return XdmItem.WrapItem(iter.Next());
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Evaluates the query lazily.</summary>
    /// <exception cref="SaxonApiUncheckedException">A dynamic error.</exception>
    public XdmSequenceIterator<XdmItem> GetEnumerator()
    {
        try
        {
            return new XdmSequenceIterator<XdmItem>(_expression.Iterator(UnderlyingQueryContext));
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    IEnumerator<XdmItem> IEnumerable<XdmItem>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Evaluates the query lazily, as a stream.</summary>
    /// <exception cref="SaxonApiUncheckedException">A dynamic error.</exception>
    public XdmStream<XdmItem> Stream() => new(Drain(GetEnumerator()));

    private static IEnumerable<XdmItem> Drain(XdmSequenceIterator<XdmItem> iterator)
    {
        using (iterator)
        {
            while (iterator.MoveNext())
            {
                yield return iterator.Current;
            }
        }
    }

    private IReceiver GetDestinationReceiver(IDestination destination)
    {
        var exec = _expression.Executable;
        var pipe = _expression.Configuration.MakePipelineConfiguration();
        pipe.SetHostLanguage(HostLanguage.XQUERY, exec.TopLevelPackage!.HostLanguageVersion);
        return destination.GetReceiver(pipe, exec.PrimarySerializationProperties);
    }

    /// <summary>
    /// The receiver for this evaluator as a destination: it builds a document from the events
    /// it is sent and, when it is closed, runs the query with that document as the context
    /// item, sending the result to <see cref="Destination"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">No destination was set.</exception>
    /// <exception cref="SaxonApiException">The dynamic context's values are wrong.</exception>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        if (_destination is null)
        {
            throw new InvalidOperationException("No destination has been supplied");
        }
        var controller = PrimeController();
        var sourceTreeBuilder = controller.MakeBuilder();
        sourceTreeBuilder.Durability = Durability.Lasting;
        if (sourceTreeBuilder is Saxon.Tree.Tiny.TinyBuilder tiny)
        {
            tiny.Statistics = controller.Configuration.TreeStatistics.SourceDocumentStatistics;
        }
        IReceiver output = controller.MakeStripper(sourceTreeBuilder);
        var sn = properties.MakeSequenceNormalizer(output);
        sn.OnClose(() =>
        {
            var doc = sourceTreeBuilder.CurrentRoot
                ?? throw new SaxonApiException("No source document has been built by the previous pipeline stage");
            doc.TreeInfo.SpaceStrippingRule = controller.SpaceStrippingRule;
            SetSource(new NodeSource(doc));
            Run(_destination);
            // The Java closes and notifies the destination again here, so its listeners are
            // called twice (SAXON-BUGS.md); Run has already done it.
        });
        return sn;
    }

    /// <summary>Does nothing: the evaluator holds no resources.</summary>
    public override void Close()
    {
    }

    /// <summary>Calls a function declared in the query's main module.</summary>
    /// <param name="function">The function's name.</param>
    /// <param name="arguments">The arguments, converted to the declared types as for a
    /// function call.</param>
    /// <returns>The function's result.</returns>
    /// <exception cref="SaxonApiException">There is no such function, or a dynamic error.</exception>
    public XdmValue CallFunction(QName function, params XdmValue[] arguments)
    {
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var fn = _expression.MainModule.GetUserDefinedFunction(
            function.StructuredQName.NamespaceUri, function.LocalName, arguments.Length)
            ?? throw new SaxonApiException("No function with name " + function.EQName +
                                           " and arity " + arguments.Length + " has been declared in the query");
        var version = _expression.MainModule.XPathVersion;
        var config = _processor.Implementation;
        var coercionRules = CoercionRules.ForVersion(config, version);
        try
        {
            var controller = PrimeController();
            var vr = new ISequence[arguments.Length];
            for (var i = 0; i < arguments.Length; i++)
            {
                var type = fn.ParameterDefinitions[i].RequiredType;
                IGroundedValue gVal = arguments[i].UnderlyingValue;
                if (!type.Matches(gVal))
                {
                    var pos = i;
                    RoleDiagnostic Role() => new(RoleDiagnostic.Function, function.StructuredQName.DisplayName, pos);
                    gVal = coercionRules.Coerce(gVal, type, Saxon.Value.SequenceType.AnySequence, config, Role, Loc.None).Materialize();
                }
                vr[i] = gVal;
            }
            var result = fn.Call(controller.NewXPathContext(), vr);
            return XdmValue.Wrap(result.Materialize());
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    private Controller PrimeController()
    {
        try
        {
            if (_controller is null)
            {
                _controller = _expression.NewController(UnderlyingQueryContext);
            }
            else
            {
                UnderlyingQueryContext.InitializeController(_controller);
            }
            return _controller;
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }
}
