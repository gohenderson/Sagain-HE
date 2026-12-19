// Ported from net/sf/saxon/trans/Mode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans.Rules;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Trans;

/// <summary>
/// An XSLT mode: a collection of template rules, and what to do with an item that none of them
/// match (its built-in rule set).
/// </summary>
/// <remarks>
/// <c>setStreamable</c> is the setter of
/// <see cref="IsDeclaredStreamable"/>; <c>RuleFilter</c> and <c>RuleAction</c> are delegates;
/// <c>handleRuleNotNull</c> and its <c>RuleInfo</c> result are inlined in
/// <see cref="ApplyTemplates"/>; and the Java's <c>checkMustByUntyped</c> is
/// <c>CheckMustBeUntyped</c>. Where the Java catches a <c>StackOverflowError</c> in
/// <c>ApplyTemplates</c> to raise SXLM0001, <see cref="ApplyTemplates"/> checks there is stack
/// left before applying templates, and raises SXLM0001 when there isn't (.NET can't catch a
/// stack overflow).
/// </remarks>
internal abstract class Mode : Actor
{
    /// <summary>The name of <c>#all</c>, which isn't a real mode.</summary>
    public static readonly StructuredQName OmniModeName = new("saxon", NamespaceUri.Saxon, "_omniMode");

    /// <summary>The name of the unnamed mode.</summary>
    public static readonly StructuredQName UnnamedModeName = new("xsl", NamespaceUri.Xslt, "unnamed");

    /// <summary>The name that stands for the default mode (<c>#default</c>).</summary>
    public static readonly StructuredQName DefaultModeName = new("xsl", NamespaceUri.Xslt, "default");

    /// <summary>Creates a mode.</summary>
    /// <param name="modeName">The mode's name.</param>
    protected Mode(StructuredQName modeName)
    {
        ModeName = modeName;
    }

    /// <summary>The mode's name.</summary>
    public StructuredQName ModeName { get; protected set; }

    /// <summary>Whether the mode requires typed nodes (<c>typed="yes"</c>, <c>"strict"</c> or <c>"lax"</c>).</summary>
    public bool MustBeTyped { get; set; }

    /// <summary>Whether the mode reports the template rule chosen for each item
    /// (<c>saxon:trace="yes"</c>, a Saxon extension).</summary>
    public bool IsModeTracing { get; set; }

    /// <summary>Whether the mode requires untyped nodes (<c>typed="no"</c>).</summary>
    public bool MustBeUntyped { get; set; }

    /// <summary>Whether the mode has template rules, or was declared.</summary>
    public bool HasRules { get; set; }

    /// <summary>Whether the binding slots of the mode's component references have been allocated.</summary>
    protected internal bool BindingSlotsAllocated { get; set; }

    private ISet<Expr.Accum.Accumulator>? _accumulators;

    /// <summary>
    /// The accumulators named in <c>xsl:mode/@use-accumulators</c>: those applicable to the
    /// source when this is the initial mode. Empty if not set.
    /// </summary>
    public ISet<Expr.Accum.Accumulator> Accumulators
    {
        get => _accumulators ?? new HashSet<Expr.Accum.Accumulator>();
        set => _accumulators = value;
    }

    /// <summary>Whether the mode is declared streamable.</summary>
    public bool IsDeclaredStreamable { get; set; }

    /// <summary>What to do when more than one rule matches an item with the same precedence and priority.</summary>
    public RecoveryPolicy RecoveryPolicy { get; set; } = RecoveryPolicy.RecoverWithWarnings;

    /// <summary>The default type of the result of the mode's template rules, or null.</summary>
    public SequenceType? DefaultResultType { get; set; }

    /// <summary>Whether this is a mode that encloses others (an XSLT 4.0 enclosing mode).</summary>
    public bool IsEnclosingMode { get; set; }

    /// <summary>The component the mode is the code of.</summary>
    public new Component.M? DeclaringComponent => (Component.M?)base.DeclaringComponent;

    /// <summary>What to do with an item that no rule matches.</summary>
    public abstract IBuiltInRuleSet BuiltInRuleSet { get; }

    /// <summary>Whether this is the unnamed mode.</summary>
    public bool IsUnnamedMode => ModeName.Equals(UnnamedModeName);

    /// <summary>The simple mode that holds the rules (the mode itself, except for a compound mode).</summary>
    public abstract SimpleMode ActivePart { get; }

    /// <summary>The highest import precedence of the mode's rules.</summary>
    public abstract int MaxPrecedence { get; }

    /// <summary>The highest rank of the mode's rules.</summary>
    public abstract int MaxRank { get; }

    /// <summary>Allocates ranks to the rules, from their precedences and priorities.</summary>
    /// <param name="start">The lowest rank.</param>
    public abstract void ComputeRankings(int start);

    /// <summary>The mode's title, for messages: "the unnamed mode", or "mode m".</summary>
    /// <param name="initialCaps">Whether to start with a capital letter.</param>
    /// <returns>The title.</returns>
    public string GetModeTitle(bool initialCaps)
    {
        if (initialCaps)
        {
            return IsUnnamedMode ? "The unnamed mode" : "Mode " + ModeName.DisplayName;
        }
        return IsUnnamedMode ? "the unnamed mode" : "mode " + ModeName.DisplayName;
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new(StandardNames.XslMode, ModeName);

    /// <summary>The mode's name, as the name of the object it is (for diagnostics).</summary>
    public StructuredQName ObjectName => ModeName;

    /// <summary>Whether the mode has no rules, and wasn't declared.</summary>
    public abstract bool IsEmpty { get; }

    /// <summary>The namespaces of the element names that the mode's rules match by name.</summary>
    /// <param name="pool">The name pool.</param>
    /// <returns>The namespaces.</returns>
    public abstract ISet<NamespaceUri> GetExplicitNamespaces(NamePool pool);

    /// <summary>Whether the built-in rules copy namespaces (<c>copy-namespaces</c>).</summary>
    public abstract bool IsCopyNamespaces { get; }

    /// <summary>The number of stack frame slots the mode's patterns need.</summary>
    public abstract int StackFrameSlotsNeeded { get; }

    /// <summary>Does something with every rule of the mode.</summary>
    /// <param name="action">What to do with each rule.</param>
    public abstract void ProcessRules(Action<Rule> action);

    /// <summary>Makes a context for matching patterns that use local variables.</summary>
    /// <param name="context">The current context.</param>
    /// <returns>The new context, with a stack frame for the patterns.</returns>
    public IXPathContext MakeNewContext(IXPathContext context)
    {
        var c2 = context.NewContext();
        c2.Origin = context.Controller;
        c2.OpenStackFrame(StackFrameSlotsNeeded);
        if (context.CurrentComponent?.Actor is not Expr.Accum.Accumulator)
        {
            c2.SetCurrentComponent(context.CurrentMode); // bug 3706
        }
        return c2;
    }

    /// <summary>The best rule that matches an item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The rule, or null if none matches.</returns>
    public abstract Rule? GetRule(IItem item, IXPathContext context);

    /// <summary>The best rule that matches an item, of those that pass a filter.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="filter">The filter, or null for all rules.</param>
    /// <returns>The rule, or null if none matches.</returns>
    public abstract Rule? GetRule(IItem item, IXPathContext context, Func<Rule, bool>? filter);

    /// <summary>The best rule that matches an item, of those whose import precedence is in a range
    /// (for <c>xsl:apply-imports</c>).</summary>
    /// <param name="item">The item.</param>
    /// <param name="min">The lowest precedence.</param>
    /// <param name="max">The highest precedence.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The rule, or null if none matches.</returns>
    public Rule? GetRule(IItem item, int min, int max, IXPathContext context) =>
        GetRule(item, context, r => r.Precedence >= min && r.Precedence <= max);

    /// <summary>The best rule that matches an item and ranks below the current rule
    /// (for <c>xsl:next-match</c>).</summary>
    /// <param name="item">The item.</param>
    /// <param name="currentRule">The current rule.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The rule, or null if none matches.</returns>
    public Rule? GetNextMatchRule(IItem item, Rule currentRule, IXPathContext context) =>
        GetRule(item, context, r =>
        {
            var comp = r.CompareRank(currentRule);
            if (comp < 0)
            {
                return true;
            }
            if (comp == 0)
            {
                var seqComp = r.Sequence.CompareTo(currentRule.Sequence);
                if (seqComp < 0)
                {
                    return true;
                }
                if (seqComp == 0)
                {
                    return r.PartNumber < currentRule.PartNumber;
                }
            }
            return false;
        });

    /// <summary>
    /// Applies the mode's template rules to each item of the context's current iterator,
    /// in turn (the work of <c>xsl:apply-templates</c>).
    /// </summary>
    /// <param name="parameters">The parameters to pass.</param>
    /// <param name="tunnelParameters">The tunnel parameters to pass.</param>
    /// <param name="separator">A node to write between the results for each item, or null.</param>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context, whose current iterator gives the items.</param>
    /// <param name="locationId">The location of the instruction, for errors.</param>
    /// <returns>
    /// Null, or the tail call left by the template applied to the last item, which the caller
    /// must make (<see cref="Expression.DispatchTailCall"/>).
    /// </returns>
    public ITailCall? ApplyTemplates(
        ParameterSet? parameters,
        ParameterSet? tunnelParameters,
        INodeInfo? separator,
        IOutputter output,
        XPathContextMajor context,
        ILocation locationId)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        // The Java catches a StackOverflowError around this call (ApplyTemplates) and raises
        // SXLM0001. .NET can't catch a stack overflow (it ends the process), so check there is
        // stack left before going deeper. The check is here rather than in the instruction so
        // that it also covers the built-in rules (shallow-copy and the rest), which recurse
        // through this method without an xsl:apply-templates instruction.
        StackGuard.Check("Too many nested apply-templates calls. Possible infinite recursion.",
            SaxonErrorCode.SXLM0001, locationId, context);
        var controller = context.Controller!;
        var iterator = context.CurrentIterator ?? throw new InvalidOperationException("No current iterator");
        var traceListener = controller.IsTracing ? controller.TraceListener : null;
        ITailCall? tc = null;
        // Look ahead where the iterator can, so that the last item's tail call can be returned
        // and made further down the stack.
        var lookaheadIter = iterator is ILookaheadIterator li && li.SupportsHasNext ? li : null;
        TemplateRule? previousTemplate = null;
        var first = true;
        while (true)
        {
            // Process any tail call left by the previous item. This must be done before the
            // context changes: if the iterator is known to be at its end, the tail call is
            // returned to the caller instead.
            if (tc is not null)
            {
                if (lookaheadIter is not null && !lookaheadIter.HasNext)
                {
                    break;
                }
                do
                {
                    tc = tc.ProcessLeavingTail();
                }
                while (tc is not null);
            }
            var item = iterator.Next();
            if (item is null)
            {
                break;
            }
            if (separator is not null)
            {
                if (first)
                {
                    first = false;
                }
                else
                {
                    output.Append(separator);
                }
            }
            if (MustBeTyped)
            {
                CheckMustBeTyped(item);
            }
            else if (MustBeUntyped)
            {
                CheckMustBeUntyped(item);
            }
            // find the template rule for this item
            traceListener?.StartRuleSearch();
            var rule = GetRule(item, context);
            if (traceListener is not null)
            {
                HandleTraceListener(rule, item, traceListener);
            }
            Trace.TemplateRuleTraceListener? ruleTraceListener = null;
            if (IsModeTracing)
            {
                ruleTraceListener = HandleRuleTraceListener(controller, locationId, item, rule);
            }
            if (rule is null)
            {
                // Use the default action for the item
                BuiltInRuleSet.Process(item, parameters, tunnelParameters, output, context, locationId);
            }
            else
            {
                var template = (TemplateRule)rule.Action;
                if (template != previousTemplate)
                {
                    previousTemplate = template;
                    template.Initialize();
                    context.OpenStackFrame(template.StackFrameMap ?? SlotManager.Empty);
                    context.SetLocalParameters(parameters);
                    context.SetTunnelParameters(tunnelParameters);
                    context.SetCurrentMergeGroupIterator(null);
                }
                context.SetCurrentTemplateRule(rule);
                if (traceListener is not null)
                {
                    traceListener.StartCurrentItem(item);
                    // no tail calls while tracing
                    template.Apply(output, context);
                    traceListener.EndCurrentItem(item);
                }
                else
                {
                    tc = template.ApplyLeavingTail(output, context);
                }
            }
            ruleTraceListener?.Leave();
        }
        // return the tail call left by the last item
        return tc;
    }

    private static Trace.TemplateRuleTraceListener HandleRuleTraceListener(
        Controller controller, ILocation locationId, IItem item, Rule? rule)
    {
        var xc = (XsltController)controller;
        var ruleTraceListener = xc.TemplateRuleTraceListener;
        if (ruleTraceListener is null)
        {
            ruleTraceListener = new Trace.TemplateRuleTraceListener(controller.Configuration.Logger);
            xc.TemplateRuleTraceListener = ruleTraceListener;
        }
        ruleTraceListener.Enter("apply-templates", locationId, item, (TemplateRule?)rule?.Action);
        return ruleTraceListener;
    }

    private void HandleTraceListener(Rule? rule, IItem item, Lib.ITraceListener traceListener)
    {
        if (rule is null)
        {
            traceListener.EndRuleSearch(BuiltInRuleSet, this, item);
        }
        else
        {
            traceListener.EndRuleSearch(rule, this, item);
        }
    }

    private void CheckMustBeTyped(IItem item)
    {
        if (item is INodeInfo node && node.NodeKind is SaxonType.Element or SaxonType.Attribute)
        {
            var annotation = node.SchemaType;
            if (annotation == Untyped.Instance || annotation == BuiltInAtomicType.UntypedAtomic)
            {
                throw new XPathException(GetModeTitle(true) + " requires typed nodes, but the input is untyped", "XTTE3100");
            }
        }
    }

    /// <summary>Fails if the item is a typed node and the mode says untyped (Java <c>checkMustByUntyped</c>).</summary>
    private void CheckMustBeUntyped(IItem item)
    {
        if (item is INodeInfo node && node.NodeKind is SaxonType.Element or SaxonType.Attribute)
        {
            var annotation = node.SchemaType;
            if (!(annotation == Untyped.Instance || annotation == BuiltInAtomicType.UntypedAtomic))
            {
                throw new XPathException(GetModeTitle(true) + " requires untyped nodes, but the input is typed", "XTTE3110");
            }
        }
    }

    /// <inheritdoc/>
    public sealed override void Export(ExpressionPresenter output)
    {
        var s = output.StartElement("mode");
        if (!IsUnnamedMode)
        {
            output.EmitAttribute("name", ModeName);
        }
        output.EmitAttribute("onNo", GetCodeForBuiltInRuleSet(BuiltInRuleSet));
        var flags = ModeFlags();
        if (!HasRules)
        {
            flags += "e";
        }
        if (!IsCopyNamespaces)
        {
            flags += "n";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        ExportUseAccumulators(output);
        output.EmitAttribute("patternSlots", StackFrameSlotsNeeded);
        ExportTemplateRules(output);
        var e = output.EndElement();
        if (s != e)
        {
            throw new InvalidOperationException("Export tree unbalanced for mode " + ModeName);
        }
    }

    /// <summary>Writes the accumulators the mode uses (nothing here).</summary>
    /// <param name="presenter">The presenter.</param>
    protected virtual void ExportUseAccumulators(ExpressionPresenter presenter)
    {
    }

    /// <summary>Writes the mode's template rules, as an exported package has them.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public abstract void ExportTemplateRules(ExpressionPresenter presenter);

    /// <summary>Writes the mode's template rules, as <c>explain</c> shows them.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public abstract void ExplainTemplateRules(ExpressionPresenter presenter);

    /// <summary>Writes the mode, as <c>explain</c> shows it.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void Explain(ExpressionPresenter presenter)
    {
        var s = presenter.StartElement("mode");
        if (!IsUnnamedMode)
        {
            presenter.EmitAttribute("name", ModeName);
        }
        presenter.EmitAttribute("onNo", GetCodeForBuiltInRuleSet(BuiltInRuleSet));
        var flags = ModeFlags();
        if (flags.Length != 0)
        {
            presenter.EmitAttribute("flags", flags);
        }
        presenter.EmitAttribute("patternSlots", StackFrameSlotsNeeded);
        ExplainTemplateRules(presenter);
        var e = presenter.EndElement();
        if (s != e)
        {
            throw new InvalidOperationException("tree unbalanced");
        }
    }

    private string ModeFlags()
    {
        var flags = "";
        if (IsDeclaredStreamable)
        {
            flags += "s";
        }
        if (IsUnnamedMode)
        {
            flags += "d";
        }
        if (MustBeTyped)
        {
            flags += "t";
        }
        if (MustBeUntyped)
        {
            flags += "u";
        }
        if (RecoveryPolicy == RecoveryPolicy.DoNotRecover)
        {
            flags += "F";
        }
        else if (RecoveryPolicy == RecoveryPolicy.RecoverWithWarnings)
        {
            flags += "W";
        }
        return flags;
    }

    /// <summary>The built-in rule set for a code in an exported expression tree (the reverse of
    /// <see cref="GetCodeForBuiltInRuleSet"/>).</summary>
    /// <param name="code">The code, such as "TC", maybe followed by "+W" (warnings) or "+C"
    /// (a type check).</param>
    /// <param name="requiredType">The mode's result type, for "+C".</param>
    /// <param name="copyNamespaces">Whether the copying rule sets copy namespaces.</param>
    /// <returns>The rule set.</returns>
    /// <exception cref="ArgumentException">The code is unknown.</exception>
    /// <exception cref="NotSupportedException">The code is for XSLT 4.0's
    /// <c>shallow-copy-all</c> or a mode's <c>as</c> type, which aren't ported.</exception>
    public static IBuiltInRuleSet GetBuiltInRuleSetForCode(string code, SequenceType requiredType, bool copyNamespaces)
    {
        if (code is null)
        {
            throw new ArgumentNullException(nameof(code));
        }
        _ = requiredType;
        IBuiltInRuleSet @base;
        if (code.StartsWith("SC", StringComparison.Ordinal))
        {
            @base = ShallowCopyRuleSet.GetInstance(copyNamespaces);
        }
        else if (code.StartsWith("SS", StringComparison.Ordinal))
        {
            @base = ShallowSkipRuleSet.Instance;
        }
        else if (code.StartsWith("DC", StringComparison.Ordinal))
        {
            @base = DeepCopyRuleSet.GetInstance(copyNamespaces);
        }
        else if (code.StartsWith("DS", StringComparison.Ordinal))
        {
            @base = DeepSkipRuleSet.Instance;
        }
        else if (code.StartsWith("FF", StringComparison.Ordinal))
        {
            @base = FailRuleSet.Instance;
        }
        else if (code.StartsWith("TC", StringComparison.Ordinal))
        {
            @base = TextOnlyCopyRuleSet.Instance;
        }
        else if (code.StartsWith("CA", StringComparison.Ordinal))
        {
            throw new NotSupportedException("on-no-match=\"shallow-copy-all\" (XSLT 4.0) isn't supported");
        }
        else
        {
            throw new ArgumentException(code, nameof(code));
        }
        if (code.IndexOf("+W", StringComparison.Ordinal) >= 0)
        {
            @base = new RuleSetWithWarnings(@base);
        }
        if (code.IndexOf("+C", StringComparison.Ordinal) >= 0)
        {
            throw new NotSupportedException("A mode's result type (XSLT 4.0) isn't supported");
        }
        return @base;
    }

    /// <summary>The code that exported expression trees use for a built-in rule set.</summary>
    /// <param name="builtInRuleSet">The rule set.</param>
    /// <returns>The code, such as "TC" for the text-only-copy rules.</returns>
    public static string GetCodeForBuiltInRuleSet(IBuiltInRuleSet builtInRuleSet) => builtInRuleSet switch
    {
        ShallowCopyRuleSet => "SC",
        ShallowSkipRuleSet => "SS",
        DeepCopyRuleSet => "DC",
        DeepSkipRuleSet => "DS",
        FailRuleSet => "FF",
        TextOnlyCopyRuleSet => "TC",
        RuleSetWithWarnings w => GetCodeForBuiltInRuleSet(w.BaseRuleSet) + "+W",
        _ => "???",
    };
}
