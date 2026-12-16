// Ported from net/sf/saxon/Controller.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain;

/// <summary>
/// The run-time state of one evaluation of a query, stylesheet or XPath expression: the
/// current date and time, the implicit timezone, and how the focus is tracked.
/// </summary>
/// <remarks>
/// <para>A controller can be reused for one transformation after another, but not by two at
/// once: <see cref="CheckReadiness"/> and <see cref="ClearPerTransformationData"/> reset what
/// each run leaves behind. The document pool is kept (<see cref="ClearDocumentPool"/> empties
/// it).</para>
/// <para>Not ported: <c>reset</c> (JAXP's <c>Transformer.reset</c>); turning off whitespace stripping of supplied trees (<c>setStripSourceTrees</c>,
/// <c>isStripSourceTree</c>); schema validation (<c>setSchemaValidationMode</c>,
/// <c>getSchemaValidationMode</c>, <c>isStylesheetStrippingTypeAnnotations</c>), which needs
/// Saxon-EE; and the multi-threaded and memoizing focus trackers
/// (<c>setMultithreadedFocusTrackerFactory</c>, <c>setMemoizingFocusTrackerFactory</c>), which
/// Saxon-EE's optimizer uses. Errors are reported by the API that catches them (for example
/// <see cref="Sagain.Api.Xslt30Transformer"/>). Not ported: <c>handleXPathException</c>, which unwraps
/// errors from a Java SAX parser.</para>
/// </remarks>
internal class Controller : IContextOriginator
{
    private DateTimeValue? _currentDateTime;
    private bool _dateTimePreset;
    private bool _globalContextValuePreset;
    private Func<ISequenceIterator, IFocusIterator> _focusTrackerFactory = FocusTrackingIterator.Track;

    /// <summary>A controller with a dummy XSLT executable, for evaluation outside a stylesheet or
    /// query (Java <c>Controller(Configuration)</c>).</summary>
    /// <param name="config">The configuration.</param>
    public Controller(Configuration config)
        : this(config, new Executable(config ?? throw new ArgumentNullException(nameof(config))))
    {
    }

    /// <summary>A controller for an executable.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="executable">The executable, or null.</param>
    public Controller(Configuration config, Executable? executable)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        Executable = executable;
        TraceFunctionDestination = config.Logger;
        UnparsedTextUriResolver = config.UnparsedTextUriResolver;
        ErrorReporter = config.MakeErrorReporter();
        Model = config.ParseOptions.Model;
        ITraceListener? tracer;
        try
        {
            tracer = config.MakeTraceListener();
        }
        catch (Trans.XPathException err)
        {
            throw new InvalidOperationException(err.Message, err);
        }
        if (tracer is not null)
        {
            AddTraceListener(tracer);
        }
    }

    /// <summary>The trace listener, or null for none (several are joined by a
    /// <see cref="TraceEventMulticaster"/>).</summary>
    public ITraceListener? TraceListener { get; set; }

    private bool _tracingPaused;

    /// <summary>Whether tracing is on: there is a trace listener and tracing isn't paused.</summary>
    public bool IsTracing => TraceListener is not null && !_tracingPaused;

    /// <summary>Pauses or resumes tracing.</summary>
    /// <param name="pause">True to pause, false to resume.</param>
    public void PauseTracing(bool pause) => _tracingPaused = pause;

    /// <summary>Adds a trace listener.</summary>
    /// <param name="trace">The listener; null does nothing.</param>
    public void AddTraceListener(ITraceListener? trace)
    {
        if (trace is not null)
        {
            TraceListener = TraceEventMulticaster.Add(TraceListener, trace);
        }
    }

    /// <summary>Removes a trace listener.</summary>
    /// <param name="trace">The listener.</param>
    public void RemoveTraceListener(ITraceListener? trace) =>
        TraceListener = TraceEventMulticaster.Remove(TraceListener, trace);

    /// <summary>Tells the trace listener, if any, that an evaluation is starting.</summary>
    public void OpenTraceEpisode() => TraceListener?.Open(this);

    /// <summary>Tells the trace listener, if any, that an evaluation has finished.</summary>
    public void CloseTraceEpisode() => TraceListener?.Close();

    /// <summary>
    /// Evaluates every used global variable now, as is done when tracing so that their trace
    /// comes first; an error is kept and raised when the variable is used.
    /// </summary>
    /// <param name="context">The context to evaluate them in.</param>
    public void PreEvaluateGlobals(IXPathContext context)
    {
        foreach (var pack in Executable!.Packages)
        {
            foreach (var var in pack.GlobalVariableList)
            {
                if (!var.IsUnused)
                {
                    try
                    {
                        var.EvaluateVariable(context, var.DeclaringComponent);
                    }
                    catch (Trans.XPathException err)
                    {
                        GetBindery(var.PackageData!).SetFailure(var, err);
                    }
                }
            }
        }
    }

    /// <summary>Where warnings and recoverable errors at run time are reported; the configuration's unless set.</summary>
    public Lib.IErrorReporter ErrorReporter { get; set; }

    /// <summary>
    /// Where <c>fn:trace</c> writes, or null to write nothing; the configuration's logger
    /// unless set.
    /// </summary>
    public Lib.Logger? TraceFunctionDestination { get; set; }

    /// <summary>What reads the text of <c>unparsed-text()</c> and its relatives: the configuration's unless set.</summary>
    public Lib.IUnparsedTextUriResolver UnparsedTextUriResolver { get; set; }

    /// <summary>
    /// The resource resolver for <c>doc()</c>, <c>document()</c> and their relatives, asked
    /// before the configuration's, or null (the default) for the configuration's alone.
    /// </summary>
    public Lib.IResourceResolver? ResourceResolver { get; set; }

    /// <summary>
    /// Makes a pipeline configuration for this controller, whose host language is the
    /// executable's: the configuration's parse options with the controller's error reporter.
    /// </summary>
    /// <remarks>The Java also sets the controller's schema validation mode, which Saxon-HE
    /// leaves as the configuration's (it has no schema validation).</remarks>
    public PipelineConfiguration MakePipelineConfiguration() =>
        new(Configuration, Configuration.ParseOptions.WithErrorReporter(ErrorReporter)) { Controller = this };

    /// <summary>
    /// The tree model for the trees the controller builds (source documents and temporary
    /// trees): the configuration's (<see cref="Sagain.Configuration.DefaultTreeModel"/>) unless set.
    /// </summary>
    public TreeModel Model { get; set; }

    /// <summary>A builder for the controller's tree model, numbering lines if the configuration does.</summary>
    public Builder MakeBuilder()
    {
        var b = Model.MakeBuilder(MakePipelineConfiguration());
        b.IsTiming = Configuration.IsTiming;
        b.LineNumbering = Configuration.LineNumbering;
        return b;
    }

    /// <summary>Makes a collector for the items of a new result sequence.</summary>
    public SequenceCollector AllocateSequenceOutputter() => new(MakePipelineConfiguration(), 20);

    /// <summary>Makes a collector for the items of a new result sequence.</summary>
    /// <param name="size">The expected number of items.</param>
    public SequenceCollector AllocateSequenceOutputter(int size) => new(MakePipelineConfiguration(), size);

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    private Dictionary<int, Dictionary<long, Trans.KeyIndex>>? _localIndexes;
    private readonly object _localIndexesLock = new();

    /// <summary>
    /// The indexes of keys that can't be shared across transformations, by key number and then
    /// by document number.
    /// </summary>
    public Dictionary<int, Dictionary<long, Trans.KeyIndex>> LocalIndexes
    {
        get
        {
            lock (_localIndexesLock)
            {
                return _localIndexes ??= [];
            }
        }
    }

    private readonly Dictionary<string, object> _userDataTable = [];
    private readonly object _userDataLock = new();
    private INodeInfo? _lastRememberedNode;
    private int _lastRememberedNumber = -1;

    private string? _defaultCollectionUri;
    private Lib.CollectionFinder? _collectionFinder;

    /// <summary>
    /// The URI of the default collection, for <c>fn:collection()</c> with no argument: the one
    /// set here, or else the configuration's (<see cref="Configuration.DefaultCollection"/>).
    /// </summary>
    public string? DefaultCollection
    {
        get => _defaultCollectionUri ?? Configuration.DefaultCollection;
        set => _defaultCollectionUri = value;
    }

    /// <summary>
    /// What finds collections for this execution: the one set here, or else the configuration's
    /// (<see cref="Configuration.CollectionFinder"/>).
    /// </summary>
    public Lib.CollectionFinder? CollectionFinder
    {
        get => _collectionFinder ??= Configuration.CollectionFinder;
        set => _collectionFinder = value;
    }

    /// <summary>
    /// Reports a fatal error to the error reporter, unless it has been reported already, and
    /// marks it as reported.
    /// </summary>
    /// <param name="err">The error.</param>
    public void ReportFatalError(Trans.XPathException err)
    {
        if (err is null)
        {
            throw new ArgumentNullException(nameof(err));
        }
        if (!err.HasBeenReported)
        {
            if (err.HostLanguage is null)
            {
                if (Executable?.HostLanguage == Sagain.Api.HostLanguage.XSLT)
                {
                    err.HostLanguage = "XSLT";
                }
                else if (Executable?.HostLanguage == Sagain.Api.HostLanguage.XQUERY)
                {
                    err.HostLanguage = "XQuery";
                }
            }
            ErrorReporter.Report(new Trans.XmlProcessingException(err));
            err.HasBeenReported = true;
        }
    }

    /// <summary>Reports a warning to the controller's error reporter. (Java <c>warning</c>.)</summary>
    /// <param name="message">The message (if null, "Unspecified warning").</param>
    /// <param name="errorCode">The error code (if null, SXWN9000).</param>
    /// <param name="locator">Where, or null.</param>
    public void Warning(string? message, string? errorCode, Sagain.Api.ILocation? locator)
    {
        locator ??= Expr.Parser.Loc.None;
        errorCode ??= Trans.SaxonErrorCode.SXWN9000;
        message ??= "Unspecified warning";
        var warning = new Trans.XmlProcessingIncident(message, errorCode, locator).AsWarning();
        ErrorReporter.Report(warning);
        // The user's error reporter can make the warning fatal by setting a termination message
        if (warning.TerminationMessage is not null)
        {
            throw new Trans.XPathException("Error reporter promoted warning to fatal error: " + warning.TerminationMessage,
                warning.ErrorCode?.LocalPart);
        }
    }

    /// <summary>
    /// Data held for this transformation against an object and a name, such as the last number
    /// that an <c>xsl:number</c> instruction gave (keyed, as in the Java, by the object's hash code
    /// and the name).
    /// </summary>
    /// <param name="key">The object.</param>
    /// <param name="name">The name.</param>
    /// <returns>The data, or null.</returns>
    public object? GetUserData(object key, string name)
    {
        var keyValue = (key ?? throw new ArgumentNullException(nameof(key))).GetHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + name;
        lock (_userDataLock)
        {
            return _userDataTable.TryGetValue(keyValue, out var data) ? data : null;
        }
    }

    /// <summary>Holds data against an object and a name; null removes it. See <see cref="GetUserData"/>.</summary>
    /// <param name="key">The object.</param>
    /// <param name="name">The name.</param>
    /// <param name="data">The data, or null.</param>
    public void SetUserData(object key, string name, object? data)
    {
        var keyVal = (key ?? throw new ArgumentNullException(nameof(key))).GetHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + name;
        lock (_userDataLock)
        {
            if (data is null)
            {
                _userDataTable.Remove(keyVal);
            }
            else
            {
                _userDataTable[keyVal] = data;
            }
        }
    }

    /// <summary>Remembers the number <c>xsl:number</c> gave a node, to speed up numbering its following siblings.</summary>
    /// <param name="node">The node.</param>
    /// <param name="number">Its number.</param>
    public void SetRememberedNumber(INodeInfo node, int number)
    {
        lock (_userDataLock)
        {
            _lastRememberedNode = node;
            _lastRememberedNumber = number;
        }
    }

    /// <summary>The number remembered for this node object (the same object, not just the same node), or -1.</summary>
    /// <param name="node">The node.</param>
    public int GetRememberedNumber(INodeInfo node)
    {
        lock (_userDataLock)
        {
            return ReferenceEquals(_lastRememberedNode, node) ? _lastRememberedNumber : -1;
        }
    }

    /// <summary>The documents this evaluation has loaded (by <c>doc()</c>), by their URIs.</summary>
    public DocumentPool DocumentPool { get; private set; } = new();

    /// <summary>
    /// Empties the document pool, dropping the key indexes built for its documents. The pool isn't
    /// emptied between transformations, as documents they share are worth keeping, but this can
    /// be useful when a controller is reused for unrelated ones.
    /// </summary>
    public void ClearDocumentPool()
    {
        if (Executable is not null)
        {
            foreach (var pack in Executable.Packages)
            {
                DocumentPool.DiscardIndexes(pack.KeyManager);
            }
        }
        DocumentPool = new DocumentPool();
    }

    private Trans.StylesheetCache? _stylesheetCache;
    private readonly object _stylesheetCacheLock = new();

    /// <summary>The stylesheets <c>fn:transform</c> has compiled while this controller ran.</summary>
    public Trans.StylesheetCache StylesheetCache
    {
        get
        {
            lock (_stylesheetCacheLock)
            {
                return _stylesheetCache ??= new Trans.StylesheetCache();
            }
        }
    }

    /// <summary>Adds a document to the document pool, under a URI (or none).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="uri">The URI, or null.</param>
    /// <exception cref="Trans.XPathException">Another document has the same URI.</exception>
    /// <remarks>
    /// The Java first checks that a schema-validated document is only used by a schema-aware
    /// query or stylesheet; there are no schema-validated documents here yet.
    /// </remarks>
    public void RegisterDocument(ITreeInfo doc, DocumentKey? uri)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (uri is not null)
        {
            DocumentPool.Add(doc, uri);
        }
    }

    /// <summary>The executable, or null.</summary>
    public Executable? Executable { get; }

    /// <summary>
    /// The current date and time: fixed for the whole evaluation, set by
    /// <see cref="SetCurrentDateTime"/> or else read from the clock the first time it's asked for.
    /// </summary>
    public DateTimeValue CurrentDateTime => _currentDateTime ??= DateTimeValue.Now();

    /// <summary>Sets the current date and time, which must have a timezone; it can only be set once.</summary>
    /// <param name="dateTime">The date and time.</param>
    /// <exception cref="Trans.XPathException">The value has no timezone.</exception>
    /// <exception cref="InvalidOperationException">The current date and time is already known.</exception>
    public void SetCurrentDateTime(DateTimeValue dateTime)
    {
        if (dateTime is null)
        {
            throw new ArgumentNullException(nameof(dateTime));
        }
        if (_currentDateTime is not null)
        {
            throw new InvalidOperationException("Current date and time can only be set once, and cannot subsequently be changed");
        }
        if (!dateTime.HasTimezone)
        {
            throw new Trans.XPathException("No timezone is present in supplied value of current date/time");
        }
        _currentDateTime = dateTime;
        _dateTimePreset = true;
    }

    /// <summary>
    /// Whether a transformation is running: set by <see cref="CheckReadiness"/> and cleared when
    /// the transformation ends, so a controller isn't used recursively or by two threads at once.
    /// </summary>
    protected bool InUse { get; set; }

    /// <summary>
    /// Readies the controller for a transformation, which must reset <see cref="InUse"/> when it
    /// ends: forgets the data of the previous one (<see cref="ClearPerTransformationData"/>) and,
    /// unless it was set by <see cref="SetCurrentDateTime"/>, the current date and time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The controller is already in use.</exception>
    /// <exception cref="Trans.XPathException">There's no executable.</exception>
    protected void CheckReadiness()
    {
        if (InUse)
        {
            throw new InvalidOperationException("The Controller is being used recursively or concurrently. This is not permitted.");
        }
        if (_binderies is null)
        {
            throw new InvalidOperationException("The Controller has not been initialized");
        }
        InUse = true;
        ClearPerTransformationData();
        if (Executable is null)
        {
            throw new Trans.XPathException("Stylesheet has not been prepared");
        }
        if (!_dateTimePreset)
        {
            _currentDateTime = null; // reset at start of each transformation
        }
    }

    /// <summary>
    /// Forgets what one transformation leaves behind, so a controller can be reused serially: the
    /// user data and remembered <c>xsl:number</c> results, the principal result, paused tracing,
    /// the stylesheet cache, the local key indexes, and the global context item unless it was set
    /// by <see cref="SetGlobalContextItem(IItem?, bool)"/>.
    /// </summary>
    protected virtual void ClearPerTransformationData()
    {
        lock (_userDataLock)
        {
            _userDataTable.Clear();
            _lastRememberedNode = null;
            _lastRememberedNumber = -1;
        }
        PrincipalResult = null;
        _tracingPaused = false;
        lock (_stylesheetCacheLock)
        {
            _stylesheetCache = null;
        }
        lock (_localIndexesLock)
        {
            _localIndexes = null;
        }
        if (!_globalContextValuePreset)
        {
            GlobalContextValue = null;
        }
    }

    /// <summary>The implicit timezone, in minutes: the current date and time's.</summary>
    public int ImplicitTimezone => CurrentDateTime.TimezoneInMinutes;

    /// <summary>
    /// An iterator that tracks the focus over another (the iterator itself, if it does already).
    /// </summary>
    /// <param name="iter">The iterator.</param>
    /// <param name="multithreaded">Whether for multithreaded use (no different here).</param>
    public IFocusIterator MakeFocusTracker(ISequenceIterator iter, bool multithreaded) =>
        iter as IFocusIterator ?? _focusTrackerFactory(iter);

    /// <summary>
    /// Sets the factory that makes focus-tracking iterators, for example to add diagnostics
    /// for a debugger.
    /// </summary>
    /// <param name="factory">The factory.</param>
    public void SetFocusTrackerFactory(Func<ISequenceIterator, IFocusIterator> factory) =>
        _focusTrackerFactory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <summary>
    /// The URI standing for the principal output destination when its URI isn't known.
    /// </summary>
    public const string AnonymousPrincipalOutputUri = "dummy:/anonymous/principal/result";

    /// <summary>
    /// The base output URI: the URI of the principal result, against which the relative URIs
    /// of <c>xsl:result-document</c> are resolved. Null if unknown, when it is taken from the
    /// principal result's system ID once the transformation starts.
    /// </summary>
    public string? BaseOutputUri { get; set; }

    /// <summary>The receiver of the principal result once the transformation has started, or null.</summary>
    public IReceiver? PrincipalResult { get; protected set; }

    /// <summary>
    /// A new dynamic context for evaluating expressions under this controller, whose current
    /// output URI is the base output URI.
    /// </summary>
    public XPathContextMajor NewXPathContext()
    {
        var c = new XPathContextMajor(this);
        c.CurrentOutputUri = BaseOutputUri;
        return c;
    }

    /// <summary>The rule manager of the stylesheet (XSLT), which holds its modes; null for XQuery and XPath.</summary>
    public virtual Trans.Rules.RuleManager? RuleManager => null;

    private Dictionary<PackageData, Bindery>? _binderies; // null until InitializeController
    private readonly object _bindingLock = new();
    private readonly Dictionary<GlobalVariable, HashSet<GlobalVariable>> _globalVariableDependencies = [];
    private GlobalParameterSet _globalParameters = new();
    private bool _convertParameters = true;

    /// <summary>The value supplied for a global parameter, or null.</summary>
    /// <param name="name">The parameter's name.</param>
    public ISequence? GetParameter(StructuredQName name) => _globalParameters.Get(name);

    /// <summary>
    /// The value supplied for a global parameter, converted to its required type (by the
    /// coercion rules, unless they're turned off), or null if none was supplied. A supplied
    /// document with an absolute system ID is added to the document pool.
    /// </summary>
    /// <param name="name">The parameter's name.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">The value isn't of the required type.</exception>
    public IGroundedValue? GetConvertedParameter(StructuredQName name, SequenceType requiredType, IXPathContext context)
    {
        var version = Executable!.TopLevelPackage!.HostLanguageVersion;
        var val = _globalParameters.ConvertParameterValue(name, requiredType, _convertParameters ? version : 0, context);
        if (val is null)
        {
            return null;
        }
        // Check that any nodes belong to the right configuration
        var config = Configuration;
        var iter = val.Iterate();
        for (var next = iter.Next(); next is not null; next = iter.Next())
        {
            if (next is INodeInfo n && !config.IsCompatible(n.Configuration))
            {
                throw new Trans.XPathException("A node supplied in a global parameter must be built using the same Configuration " +
                                               "that was used to compile the stylesheet or query", "SXXP0004");
            }
        }
        // register a supplied document in the pool, so that document-uri() and doc() find it
        if (val is INodeInfo { NodeKind: Type.SaxonType.Document } node)
        {
            var systemId = node.Root.SystemId;
            if (systemId is not null && Uri.TryCreate(systemId, UriKind.Absolute, out _))
            {
                var key = new DocumentKey(systemId);
                if (DocumentPool.Find(key) is null)
                {
                    DocumentPool.Add(node.TreeInfo, key);
                }
            }
        }
        return val.Materialize();
    }

    /// <summary>
    /// Prepares for an evaluation: a new bindery (forgetting variables from earlier runs), the
    /// parameters, and the global context item (its default, then a check against the
    /// requirement).
    /// </summary>
    /// <param name="parameters">The values of the global parameters.</param>
    /// <exception cref="Trans.XPathException">The context item doesn't meet the requirement.</exception>
    public void InitializeController(GlobalParameterSet parameters)
    {
        _binderies = [];
        try
        {
            Executable!.CheckSuppliedParameters(parameters);
        }
        catch (Trans.XPathException e)
        {
            if (!e.HasBeenReported)
            {
                // SAXON-BUGS.md 124: the Java doesn't mark the error reported, so a caller
                // that reports unreported errors (XsltTransformer.transform) reports it again.
                ErrorReporter.Report(new Trans.XmlProcessingException(e));
                e.HasBeenReported = true;
                throw;
            }
        }
        _globalParameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        var gcr = Executable!.GlobalContextRequirement;
        if (gcr is not null && GlobalContextValue is null && gcr.DefaultValue is not null)
        {
            GlobalContextValue = Value.SequenceExtent.From(gcr.DefaultValue.Iterate(NewXPathContext()));
        }
        GlobalContextValue = Executable.CheckInitialContextValue(GlobalContextValue, NewXPathContext());
        if (TraceListener is not null)
        {
            PreEvaluateGlobals(NewXPathContext());
        }
    }

    /// <summary>Whether supplied parameters are converted by the coercion rules (by default, yes).</summary>
    /// <param name="applyConversionRules">Whether to convert them.</param>
    public void SetApplyFunctionConversionRulesToExternalVariables(bool applyConversionRules) =>
        _convertParameters = applyConversionRules;

    /// <summary>The bindery holding a package's global variables, made when first needed.</summary>
    /// <param name="packageData">The package.</param>
    public Bindery GetBindery(PackageData packageData)
    {
        lock (_bindingLock)
        {
            // As in the Java, only after InitializeController.
            if (!_binderies!.TryGetValue(packageData, out var b))
            {
                b = new Bindery(packageData);
                _binderies[packageData] = b;
            }
            return b;
        }
    }

    /// <summary>
    /// Sets the global context item. A node is first given the stylesheet's whitespace
    /// stripping (<see cref="PrepareInputTree"/>).
    /// </summary>
    /// <param name="contextItem">The item, or null for none.</param>
    /// <exception cref="Trans.XPathException">The node belongs to an incompatible configuration (SXXP0004).</exception>
    public void SetGlobalContextItem(IItem? contextItem) => SetGlobalContextItem(contextItem, false);

    /// <summary>Sets the global context item.</summary>
    /// <param name="contextItem">The item, or null for none.</param>
    /// <param name="alreadyStripped">Whether the stylesheet's whitespace stripping has already
    /// been applied to a node.</param>
    /// <exception cref="Trans.XPathException">The node belongs to an incompatible configuration (SXXP0004).</exception>
    public void SetGlobalContextItem(IItem? contextItem, bool alreadyStripped)
    {
        if (!alreadyStripped)
        {
            // Bug 2929 - don't do space-stripping twice
            if (GlobalContextValue is Tree.Wrapper.SpaceStrippedNode ssn && ReferenceEquals(ssn.UnderlyingNode, contextItem))
            {
                return;
            }
            if (contextItem is INodeInfo node)
            {
                contextItem = PrepareInputTree(node);
                if (node.NodeKind == Type.SaxonType.Document && node.SystemId is not null)
                {
                    var key = new DocumentKey(node.SystemId);
                    if (DocumentPool.Find(key) is null)
                    {
                        DocumentPool.Add(node.TreeInfo, key);
                    }
                }
            }
        }
        if (contextItem is INodeInfo startNode && !startNode.Configuration.IsCompatible(Configuration))
        {
            throw new Trans.XPathException(
                "Source document and stylesheet must use the same or compatible Configurations", "SXXP0004");
        }
        GlobalContextValue = (IGroundedValue?)contextItem;
        _globalContextValuePreset = true;
    }

    /// <summary>
    /// Gives a supplied node the stylesheet's whitespace stripping, by wrapping its tree in a
    /// <see cref="Tree.Wrapper.SpaceStrippedDocument"/> unless it was built with that stripping;
    /// null if the node is itself a whitespace text node that is stripped.
    /// </summary>
    /// <param name="start">The node.</param>
    public INodeInfo? PrepareInputTree(INodeInfo start)
    {
        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }
        if (IsStylesheetContainingStripSpace)
        {
            var docInfo = start.TreeInfo;
            var spaceStrippingRule = SpaceStrippingRule;
            if (docInfo.SpaceStrippingRule != spaceStrippingRule)
            {
                var strippedDoc = new Tree.Wrapper.SpaceStrippedDocument(docInfo, spaceStrippingRule);
                // Edge case: the global context item might itself be a whitespace text node that is stripped
                if (!Tree.Wrapper.SpaceStrippedNode.IsPreservedNode(start, strippedDoc, (INodeInfo?)start.Parent))
                {
                    return null;
                }
                start = strippedDoc.Wrap(start);
            }
        }
        return start;
    }

    /// <summary>
    /// Whether the executable is a stylesheet whose top-level package strips whitespace from
    /// source documents (<c>xsl:strip-space</c>).
    /// </summary>
    public bool IsStylesheetContainingStripSpace =>
        Executable is PreparedStylesheet pss &&
        pss.TopLevelStylesheetPackage?.SpaceStrippingRule is { } rule &&
        rule != NoElementsSpaceStrippingRule.Instance;

    /// <summary>
    /// The whitespace-stripping rule for source documents: all elements' if the configuration
    /// strips all whitespace (<see cref="Feature.StripWhitespace"/> <c>all</c>), otherwise the
    /// stylesheet's, or none.
    /// </summary>
    public ISpaceStrippingRule SpaceStrippingRule
    {
        get
        {
            if (Configuration.ParseOptions.SpaceStrippingRule == AllElementsSpaceStrippingRule.Instance)
            {
                return AllElementsSpaceStrippingRule.Instance;
            }
            return (Executable as PreparedStylesheet)?.TopLevelStylesheetPackage?.SpaceStrippingRule
                   ?? NoElementsSpaceStrippingRule.Instance;
        }
    }

    /// <summary>A filter that strips whitespace as <see cref="SpaceStrippingRule"/> says.</summary>
    /// <param name="next">The receiver that gets the stripped events.</param>
    public ProxyReceiver MakeStripper(IReceiver next) => new Stripper(SpaceStrippingRule, next);

    /// <summary>
    /// Gives the tree for a source: a <see cref="NodeSource"/>'s node as it is, or the tree
    /// built from a <see cref="Lib.StreamSource"/> or from a source that is an
    /// <see cref="Lib.IActiveSource"/> (such as a sapling document's).
    /// </summary>
    /// <param name="source">The source.</param>
    /// <returns>The root node.</returns>
    /// <exception cref="Trans.XPathException">The source can't be read, or is of a kind the
    /// port doesn't support (the Java also takes SAX and DOM sources).</exception>
    public INodeInfo MakeSourceTree(Lib.Source source) => source switch
    {
        null => throw new ArgumentNullException(nameof(source)),
        NodeSource ns => ns.Node,
        Lib.StreamSource ss => MakeSourceTree(ss),
        Lib.IActiveSource => MakeActiveSourceTree(source),
        _ => throw new Trans.XPathException("A source of type " + source.GetType().Name + " is not supported"),
    };

    // As the Java's makeSourceTree for a source it sends to a builder (Sender.send): strips
    // whitespace as the stylesheet says, and registers the document under its system ID.
    private INodeInfo MakeActiveSourceTree(Lib.Source source)
    {
        var builder = MakeBuilder();
        builder.UseEventLocation = true;
        IReceiver r = builder;
        ISpaceStrippingRule rule = NoElementsSpaceStrippingRule.Instance;
        if (Configuration.IsStripsAllWhiteSpace || IsStylesheetContainingStripSpace)
        {
            r = MakeStripper(builder);
            rule = SpaceStrippingRule;
        }
        Sender.Send(source, r);
        var doc = builder.CurrentRoot!;
        builder.Reset();
        if (source.SystemId is not null)
        {
            RegisterDocument(doc.TreeInfo, new DocumentKey(source.SystemId));
        }
        doc.TreeInfo.SpaceStrippingRule = rule;
        return doc;
    }

    /// <summary>
    /// Builds a source document from a stream source, stripping whitespace as the stylesheet
    /// says, and registers it in the document pool under its system ID. (Java
    /// <c>makeSourceTree</c>, for a <see cref="Lib.StreamSource"/>.)
    /// </summary>
    /// <param name="source">The source: a stream, a reader, or a system ID to read from.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="Trans.XPathException">The document can't be read or isn't well-formed.</exception>
    public INodeInfo MakeSourceTree(Lib.StreamSource source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var systemId = source.SystemId;
        if (source.Stream is null && source.Reader is null && systemId is not null)
        {
            var existing = DocumentPool.Find(new DocumentKey(systemId));
            if (existing is not null)
            {
                return existing.RootNode;
            }
        }
        var rule = Configuration.IsStripsAllWhiteSpace || IsStylesheetContainingStripSpace ? SpaceStrippingRule : null;
        ITreeInfo doc;
        if (source.Stream is null && source.Reader is null)
        {
            using var stream = Resource.ResourceLoader.UrlStream(Configuration,
                systemId ?? throw new Trans.XPathException("The source has no input and no system ID"));
            doc = Configuration.BuildDocumentTree(null, stream, systemId, rule, Model);
        }
        else
        {
            doc = Configuration.BuildDocumentTree(source.Reader, source.Stream, systemId, rule, Model);
        }
        if (systemId is not null)
        {
            RegisterDocument(doc, new DocumentKey(systemId));
        }
        doc.SpaceStrippingRule = rule ?? NoElementsSpaceStrippingRule.Instance;
        return doc.RootNode;
    }

    /// <summary>Removes the global context item.</summary>
    public void ClearGlobalContextItem()
    {
        GlobalContextValue = null;
        _globalContextValuePreset = false;
    }

    /// <summary>The global context item, or null.</summary>
    /// <exception cref="InvalidOperationException">The global context value isn't a single item.</exception>
    public IItem? GlobalContextItem => GlobalContextValue is null
        ? null
        : GlobalContextValue.Length == 1
            ? GlobalContextValue.Head()
            : throw new InvalidOperationException("Global context value is not a single item");

    /// <summary>The global context value, or null.</summary>
    public IGroundedValue? GlobalContextValue { get; private set; }

    /// <summary>
    /// Registers that one global variable depends on another, failing if that makes a cycle.
    /// </summary>
    /// <param name="one">The variable that depends on the other.</param>
    /// <param name="two">The variable it depends on.</param>
    /// <exception cref="Trans.XPathException.Circularity">The dependency makes a cycle.</exception>
    public void RegisterGlobalVariableDependency(GlobalVariable one, GlobalVariable two)
    {
        if (one is null)
        {
            throw new ArgumentNullException(nameof(one));
        }
        if (two is null)
        {
            throw new ArgumentNullException(nameof(two));
        }
        lock (_bindingLock)
        {
            if (ReferenceEquals(one, two))
            {
                throw new Trans.XPathException.Circularity("Circular dependency among global variables: $"
                                                           + one.VariableQName.DisplayName + " depends on its own value");
            }
            if (_globalVariableDependencies.TryGetValue(two, out var transitiveDependencies))
            {
                if (transitiveDependencies.Contains(one))
                {
                    throw new Trans.XPathException.Circularity("Circular dependency among variables: $"
                                                               + one.VariableQName.DisplayName + " depends on the value of $"
                                                               + two.VariableQName.DisplayName + ", which depends directly or indirectly on the value of "
                                                               + one.VariableQName.DisplayName);
                }
                foreach (var var in new List<GlobalVariable>(transitiveDependencies))
                {
                    // register the transitive dependencies
                    RegisterGlobalVariableDependency(one, var);
                }
            }
            if (!_globalVariableDependencies.TryGetValue(one, out var existingDependencies))
            {
                existingDependencies = [];
                _globalVariableDependencies[one] = existingDependencies;
            }
            existingDependencies.Add(two);
        }
    }
}
