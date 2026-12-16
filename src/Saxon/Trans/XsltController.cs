// Ported from net/sf/saxon/trans/XsltController.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans.Rules;

namespace Sagain.Trans;

/// <summary>
/// The controller of an XSLT transformation: what a transformation needs beyond what the
/// <see cref="Controller"/> of a query has, such as the stylesheet's modes and the initial mode.
/// </summary>
/// <remarks>
/// The rule manager is given to the controller (by <see cref="PreparedStylesheet.NewController"/>
/// or by a test), and the initial mode is a mode of the rule manager. Not ported yet:
/// the Java's <c>OutputURIResolver</c> (superseded by <see cref="Lib.IResultDocumentResolver"/>),
/// streaming and multithreading.
/// </remarks>
internal class XsltController : Controller
{
    private Component.M? _initialMode;
    private RuleManager? _ruleManager;

    /// <summary>Creates a controller.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="executable">The compiled stylesheet, or null.</param>
    public XsltController(Configuration config, Executable? executable)
        : base(config, executable)
    {
        var smh = new Lib.StandardMessageHandler(config);
        MessageHandler = smh.Accept;
    }

    private readonly Dictionary<StructuredQName, int> _messageCounters = new();

    /// <summary>
    /// What receives the output of <c>xsl:message</c> and <c>xsl:assert</c>; by default a
    /// <see cref="Lib.StandardMessageHandler"/>.
    /// </summary>
    public Action<Sagain.Api.Message> MessageHandler { get; set; }

    /// <summary>What reports the template rules chosen in modes declared with
    /// <c>saxon:trace="yes"</c>, made when first needed.</summary>
    public Trace.TemplateRuleTraceListener? TemplateRuleTraceListener { get; set; }

    /// <inheritdoc/>
    /// <remarks>Also forgets the principal result's destinations and the message counts.</remarks>
    protected override void ClearPerTransformationData()
    {
        base.ClearPerTransformationData();
        lock (this)
        {
            _allOutputDestinations = null;
        }
        lock (_messageCounters)
        {
            _messageCounters.Clear();
        }
    }

    /// <summary>Counts a message with a given error code.</summary>
    /// <param name="code">The message's error code.</param>
    public void IncrementMessageCounter(StructuredQName code)
    {
        lock (_messageCounters)
        {
            _messageCounters.TryGetValue(code, out var n);
            _messageCounters[code] = n + 1;
        }
    }

    /// <summary>How many messages have been written, for each error code.</summary>
    public IDictionary<StructuredQName, int> MessageCounters
    {
        get
        {
            lock (_messageCounters)
            {
                return new Dictionary<StructuredQName, int>(_messageCounters);
            }
        }
    }

    /// <summary>Whether <c>xsl:assert</c> instructions are evaluated; true by default.</summary>
    public bool AssertionsEnabled { get; set; } = true;

    /// <inheritdoc/>
    public override RuleManager? RuleManager => _ruleManager;

    /// <summary>Sets the rule manager (until the compiled stylesheet is ported, which holds it in the Java).</summary>
    /// <param name="ruleManager">The rule manager.</param>
    public void SetRuleManager(RuleManager ruleManager) => _ruleManager = ruleManager;

    /// <summary>Sets the initial mode.</summary>
    /// <param name="expandedModeName">The mode's name: null or <c>xsl:unnamed</c> for the unnamed mode,
    /// <c>xsl:default</c> for the top-level package's default mode.</param>
    /// <exception cref="XPathException">XTDE0045, if there's no such mode, or it isn't eligible.</exception>
    public void SetInitialMode(StructuredQName? expandedModeName)
    {
        var rm = _ruleManager ?? throw new InvalidOperationException("No rule manager");
        if (expandedModeName is null || expandedModeName.Equals(Mode.UnnamedModeName))
        {
            _initialMode = rm.ObtainMode(Mode.UnnamedModeName, true)!.DeclaringComponent;
            return;
        }
        if (Executable?.TopLevelPackage is not Style.StylesheetPackage topLevelPackage)
        {
            // New in the port: a controller with a rule manager but no compiled stylesheet.
            var mode = rm.ObtainMode(expandedModeName, false)
                ?? throw new XPathException("Requested initial mode " + expandedModeName + " is not defined in the stylesheet", "XTDE0045");
            _initialMode = mode.DeclaringComponent;
            return;
        }
        if (expandedModeName.Equals(Mode.DefaultModeName))
        {
            var defaultModeName = topLevelPackage.DefaultMode;
            if (!expandedModeName.Equals(defaultModeName))
            {
                SetInitialMode(defaultModeName);
            }
        }
        else
        {
            var declaredModes = topLevelPackage.IsDeclaredModes;
            var sn = new SymbolicName(StandardNames.XslMode, expandedModeName);
            var c = (Component.M?)topLevelPackage.GetComponent(sn)
                ?? throw new XPathException("Requested initial mode " + expandedModeName + " is not defined in the stylesheet", "XTDE0045");
            if (!((PreparedStylesheet)Executable).IsEligibleInitialMode(c))
            {
                throw new XPathException("Requested initial mode " + expandedModeName + " is private in the top-level package", "XTDE0045");
            }
            _initialMode = c;
            if (!declaredModes && c.Mode.IsEmpty && !expandedModeName.Equals(topLevelPackage.DefaultMode))
            {
                throw new XPathException("Requested initial mode " + expandedModeName + " contains no template rules", "XTDE0045");
            }
        }
    }

    /// <summary>The name of the initial mode, or null if none has been set.</summary>
    public StructuredQName? InitialModeName => _initialMode?.Mode.ModeName;

    /// <summary>The initial mode: the top-level package's default mode if none has been set.</summary>
    public Mode InitialMode
    {
        get
        {
            if (_initialMode is null)
            {
                if (Executable?.TopLevelPackage is Style.StylesheetPackage top)
                {
                    var defaultMode = top.DefaultMode ?? Mode.UnnamedModeName;
                    _initialMode = (Component.M?)top.GetComponent(new SymbolicName(StandardNames.XslMode, defaultMode));
                }
                // New in the port: a controller with a rule manager but no compiled stylesheet.
                _initialMode ??= (_ruleManager ?? throw new InvalidOperationException("No rule manager")).UnnamedMode.DeclaringComponent!;
            }
            return _initialMode.Mode;
        }
    }

    /// <summary>
    /// Applies templates in the initial mode to a sequence of items, writing the result to an
    /// outputter (the core of a transformation's <c>applyTemplates</c>).
    /// </summary>
    /// <param name="selection">The items to apply templates to.</param>
    /// <param name="output">The destination.</param>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="tunnelParameters">The tunnel parameters, or null.</param>
    public void ApplyTemplates(ISequence selection, Event.IOutputter output, ParameterSet? parameters = null,
        ParameterSet? tunnelParameters = null)
    {
        if (selection is null)
        {
            throw new ArgumentNullException(nameof(selection));
        }
        var mode = InitialMode;
        var context = NewXPathContext();
        context.TrackFocus(selection.Iterate());
        context.SetCurrentMode(mode.DeclaringComponent);
        context.SetCurrentComponent(mode.DeclaringComponent);
        Expression.DispatchTailCall(mode.ApplyTemplates(parameters, tunnelParameters, null, output, context, Expr.Parser.Loc.None));
    }

    // The Java's getInputPreprocessor: checks a supplied node, wraps it to strip whitespace as
    // the stylesheet asks (unless its tree was built that way), and sets its applicable
    // accumulators. Null drops a node that stripping removes.
    private IItem? PreprocessInput(IItem item, Mode finalMode)
    {
        if (item is not INodeInfo node)
        {
            return item;
        }
        if (!node.Configuration.IsCompatible(Executable!.Configuration))
        {
            throw new XPathException("Source document and stylesheet must use the same or compatible Configurations", "SXXP0004");
        }
        var spaceStrippingRule = SpaceStrippingRule;
        if (IsStylesheetContainingStripSpace && node is not Tree.Wrapper.SpaceStrippedNode
            && !ReferenceEquals(node, GlobalContextValue) && node.TreeInfo.SpaceStrippingRule != spaceStrippingRule)
        {
            var strippedDoc = new Tree.Wrapper.SpaceStrippedDocument(node.TreeInfo, spaceStrippingRule);
            if (!Tree.Wrapper.SpaceStrippedNode.IsPreservedNode(node, strippedDoc, node.Parent as INodeInfo))
            {
                return null;
            }
            node = strippedDoc.Wrap(node);
        }
        AccumulatorManager.SetApplicableAccumulators(node.TreeInfo, finalMode.Accumulators);
        return node;
    }

    private Dictionary<StructuredQName, ISequence>? _initialTemplateParams;
    private Dictionary<StructuredQName, ISequence>? _initialTemplateTunnelParams;

    /// <summary>Sets the parameters for the initial template or initial mode.</summary>
    /// <param name="parameters">The parameters, by name.</param>
    /// <param name="tunnel">Whether they are tunnel parameters.</param>
    public void SetInitialTemplateParameters(IDictionary<StructuredQName, ISequence> parameters, bool tunnel)
    {
        var copy = new Dictionary<StructuredQName, ISequence>(parameters ?? throw new ArgumentNullException(nameof(parameters)));
        if (tunnel)
        {
            _initialTemplateTunnelParams = copy;
        }
        else
        {
            _initialTemplateParams = copy;
        }
    }

    /// <summary>The parameters for the initial template or initial mode, or null.</summary>
    /// <param name="tunnel">Whether to get the tunnel parameters.</param>
    public IReadOnlyDictionary<StructuredQName, ISequence>? GetInitialTemplateParameters(bool tunnel) =>
        tunnel ? _initialTemplateTunnelParams : _initialTemplateParams;

    /// <summary>
    /// Runs the transformation by applying templates in the initial mode to a sequence of
    /// items, sending the principal result to a receiver, which is opened and closed.
    /// </summary>
    /// <remarks>
    /// A supplied node is wrapped to strip whitespace if the stylesheet asks for it and its tree
    /// wasn't built that way, as in the Java; there is no schema validation, so no stripping of
    /// type annotations.
    /// </remarks>
    /// <param name="source">The items to apply templates to.</param>
    /// <param name="destination">Where the principal result goes.</param>
    /// <exception cref="XPathException">A dynamic error (reported to the error reporter first), or XTDE0045 if the initial mode doesn't
    /// exist or isn't public or final.</exception>
    public void ApplyTemplates(ISequence source, Event.IReceiver destination)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        CheckReadiness();
        try
        {
            var dest = PrepareOutputReceiver(destination);
            var initialContext = NewXPathContext();
            initialContext.Origin = this;
            var mode = InitialMode;
            if (Executable is PreparedStylesheet pss && !pss.IsEligibleInitialMode(_initialMode))
            {
                throw new XPathException("Requested initial mode " + mode.ModeName.DisplayName + " is not public or final", "XTDE0045");
            }
            var ordinaryParams = _initialTemplateParams is null ? null : new ParameterSet(_initialTemplateParams);
            var tunnelParams = _initialTemplateTunnelParams is null ? null : new ParameterSet(_initialTemplateTunnelParams);
            // The applicable accumulators of a source document are those of the initial mode
            var finalMode = mode;
            initialContext.TrackFocus(new ItemMappingIterator(source.Iterate(), item => PreprocessInput(item, finalMode)));
            initialContext.SetCurrentMode(_initialMode);
            initialContext.SetCurrentComponent(_initialMode);
            Expression.DispatchTailCall(mode.ApplyTemplates(ordinaryParams, tunnelParams, null, dest, initialContext, Expr.Parser.Loc.None));
            dest.Close();
        }
        catch (XPathException err)
        {
            // Java handleXPathException: report the error (once) and rethrow it.
            ReportFatalError(err);
            throw;
        }
        finally
        {
            InUse = false;
            BaseOutputUri = null;
        }
    }

    /// <summary>
    /// Runs the transformation by calling a named template, sending the principal result to a
    /// receiver, which is opened and closed. The global context item, if there is one, is the
    /// context item.
    /// </summary>
    /// <param name="initialTemplateName">The template's name.</param>
    /// <param name="destination">Where the principal result goes.</param>
    /// <exception cref="XPathException">A dynamic error (reported to the error reporter first), or XTDE0040 if the template doesn't exist
    /// or isn't public or final.</exception>
    public void CallTemplate(StructuredQName initialTemplateName, Event.IReceiver destination)
    {
        if (initialTemplateName is null)
        {
            throw new ArgumentNullException(nameof(initialTemplateName));
        }
        CheckReadiness();
        try
        {
            var dest = PrepareOutputReceiver(destination);
            var initialContext = NewXPathContext();
            initialContext.Origin = this;
            if (GlobalContextValue is not null)
            {
                initialContext.CurrentIterator = new Tree.Iter.ManualIterator(GlobalContextValue.Head());
            }
            var ordinaryParams = _initialTemplateParams is null ? null : new ParameterSet(_initialTemplateParams);
            var tunnelParams = _initialTemplateTunnelParams is null ? null : new ParameterSet(_initialTemplateTunnelParams);
            var pack = (Style.StylesheetPackage)Executable!.TopLevelPackage!;
            var initialComponent = pack.GetComponent(new SymbolicName(StandardNames.XslTemplate, initialTemplateName))
                ?? throw new XPathException("Template " + initialTemplateName.DisplayName + " does not exist", "XTDE0040");
            if (!pack.IsImplicitPackage && initialComponent.Visibility is not (Visibility.Public or Visibility.Final))
            {
                throw new XPathException("Template " + initialTemplateName.DisplayName + " is " +
                                         initialComponent.Visibility.ToString().ToLowerInvariant(), "XTDE0040");
            }
            var t = (NamedTemplate)initialComponent.Actor;
            var c2 = initialContext.NewContext();
            c2.SetCurrentComponent(initialComponent);
            c2.OpenStackFrame(t.StackFrameMap!);
            c2.SetLocalParameters(ordinaryParams);
            c2.SetTunnelParameters(tunnelParams);
            Expression.DispatchTailCall(t.Expand(dest, c2));
            dest.Close();
        }
        catch (XPathException err)
        {
            // Java handleXPathException: report the error (once) and rethrow it.
            ReportFatalError(err);
            throw;
        }
        finally
        {
            InUse = false;
        }
    }

    private Event.ComplexContentOutputter PrepareOutputReceiver(Event.IReceiver destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        PrincipalResult = destination;
        BaseOutputUri ??= destination.SystemId;
        var output = destination;
        if (Executable is { CreatesSecondaryResult: true })
        {
            output = Gatekeeper = new Serialize.PrincipalOutputGatekeeper(this, destination);
        }
        var cco = new Event.ComplexContentOutputter(output) { SystemId = output.SystemId };
        cco.Open();
        return cco;
    }

    /// <summary>
    /// The gatekeeper in front of the principal output destination, or null if the stylesheet
    /// writes no secondary results or the transformation hasn't started.
    /// </summary>
    public Serialize.PrincipalOutputGatekeeper? Gatekeeper { get; private set; }

    /// <summary>
    /// The accumulator manager for the transformation, which holds the values of each
    /// accumulator for each document.
    /// </summary>
    public Expr.Accum.AccumulatorManager AccumulatorManager { get; } = new();

    /// <summary>
    /// Where <c>xsl:result-document</c> sends its secondary results; null means the
    /// <see cref="Lib.StandardResultDocumentResolver"/>, which writes files.
    /// </summary>
    public Lib.IResultDocumentResolver? ResultDocumentResolver { get; set; }

    /// <summary>
    /// Makes a receiver for the principal destination when <c>xsl:result-document</c> writes
    /// to the base output URI, given a pipeline configuration and the serialization
    /// parameters; null if there's none (the result then goes to the
    /// <see cref="ResultDocumentResolver"/>).
    /// </summary>
    /// <remarks>The Java's is an s9api <c>Destination</c>, which comes with the XSLT API.</remarks>
    public Func<Event.PipelineConfiguration, Serialize.SerializationProperties, Event.IReceiver?>? PrincipalDestination { get; set; }

    private HashSet<DocumentKey>? _allOutputDestinations;

    /// <summary>Whether no result document has been written to a URI yet.</summary>
    /// <param name="uri">The URI, or null (an anonymous destination, always unique).</param>
    public bool CheckUniqueOutputDestination(DocumentKey? uri)
    {
        if (uri is null)
        {
            return true;
        }
        lock (this)
        {
            _allOutputDestinations ??= [];
            return !_allOutputDestinations.Contains(uri);
        }
    }

    /// <summary>Records that a URI has been written to, so it can't be written or read again.</summary>
    /// <param name="uri">The URI.</param>
    public void AddUnavailableOutputDestination(DocumentKey uri)
    {
        lock (this)
        {
            _allOutputDestinations ??= [];
            _allOutputDestinations.Add(uri);
        }
    }

    /// <summary>Makes a URI available again, for a result that was abandoned.</summary>
    /// <param name="uri">The URI.</param>
    public void RemoveUnavailableOutputDestination(DocumentKey uri)
    {
        lock (this)
        {
            _allOutputDestinations?.Remove(uri);
        }
    }

    /// <summary>Whether no result document has been written to a URI, so it may be read.</summary>
    /// <param name="uri">The URI.</param>
    public bool IsUnusedOutputDestination(DocumentKey uri)
    {
        lock (this)
        {
            return _allOutputDestinations is null || !_allOutputDestinations.Contains(uri);
        }
    }

    private readonly Dictionary<int, Stack<AttributeSet>> _attributeSetEvaluationStacks = [];

    /// <summary>
    /// The stack of attribute sets being evaluated on the current thread, used to detect an
    /// attribute set that invokes itself.
    /// </summary>
    public Stack<AttributeSet> GetAttributeSetEvaluationStack()
    {
        lock (_attributeSetEvaluationStacks)
        {
            var thread = Environment.CurrentManagedThreadId;
            if (!_attributeSetEvaluationStacks.TryGetValue(thread, out var stack))
            {
                stack = new Stack<AttributeSet>();
                _attributeSetEvaluationStacks[thread] = stack;
            }
            return stack;
        }
    }

    /// <summary>Drops the current thread's stack of attribute sets being evaluated.</summary>
    public void ReleaseAttributeSetEvaluationStack()
    {
        lock (_attributeSetEvaluationStacks)
        {
            _attributeSetEvaluationStacks.Remove(Environment.CurrentManagedThreadId);
        }
    }
}
