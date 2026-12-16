// Ported from net/sf/saxon/expr/instruct/TemplateRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The compiled form of an <c>xsl:template</c> with a <c>match</c> attribute: a body, a match
/// pattern, and the rules (one for each mode, and one for each branch of a union pattern) that
/// invoke it.
/// </summary>
/// <remarks>
/// Not ported: tracing and streaming.
/// </remarks>
internal class TemplateRule : IRuleTarget, ILocation, Trace.ITraceableComponent
{
    private readonly object _lock = new();
    private PushEvaluator? _bodyEvaluator;
    private MatchPattern? _matchPattern;
    private SequenceType? _requiredType;
    private readonly List<Rule> _rules = [];

    /// <summary>Creates a template rule.</summary>
    public TemplateRule()
    {
    }

    /// <summary>The match pattern; setting it also sets the pattern of the rules that invoke the template.</summary>
    public MatchPattern? MatchPattern
    {
        get => _matchPattern;
        set
        {
            if (_matchPattern != value)
            {
                foreach (var r in _rules)
                {
                    r.Pattern = value!;
                }
            }
            _matchPattern = value;
        }
    }

    /// <summary>The mode the template belongs to (one of them, if it has more than one).</summary>
    public Mode? Mode { get; set; }

    /// <summary>The body.</summary>
    public Expression? Body { get; set; }

    /// <summary>The location, for errors.</summary>
    public ILocation Location => this;

    /// <summary>Gives a trace listener the match pattern.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("match", MatchPattern!.ToShortString());

    /// <summary>Null: a template rule has no name to give a trace.</summary>
    public StructuredQName? ObjectName => null;

    /// <summary>"xsl:template", for traces.</summary>
    public string TracingTag => "xsl:template";

    /// <summary>Sets the requirements on the context item (<c>xsl:context-item</c>).</summary>
    /// <param name="type">The required type of the context item.</param>
    /// <param name="contextItemOptionality">Whether the context item is required, optional or prohibited.</param>
    public void SetContextItemRequirements(IItemType type, Optionality contextItemOptionality)
    {
        RequiredContextItemType = type;
        IsAbsentFocus = contextItemOptionality == Optionality.Prohibited;
    }

    /// <summary>The kind of component: <see cref="StandardNames.XslTemplate"/>.</summary>
    public static int ComponentKind => StandardNames.XslTemplate;

    /// <summary>The slot manager of the template's local variables and parameters.</summary>
    public SlotManager? StackFrameMap { get; set; }

    /// <summary>The declared type of the template's result (<c>as</c>), or <see cref="SequenceType.AnySequence"/>.</summary>
    public SequenceType RequiredType
    {
        get => _requiredType ?? SequenceType.AnySequence;
        set => _requiredType = value;
    }

    /// <inheritdoc/>
    public void RegisterRule(Rule rule) => _rules.Add(rule);

    /// <summary>The rules that invoke this template.</summary>
    public IReadOnlyList<Rule> Rules => _rules;

    /// <summary>The package the template is in.</summary>
    public PackageData? PackageData { get; set; }

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public string? SystemId { get; set; }

    /// <inheritdoc/>
    public int LineNumber { get; set; }

    /// <inheritdoc/>
    public int ColumnNumber { get; set; }

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <summary>The required type of the context item.</summary>
    public IItemType RequiredContextItemType { get; private set; } = AnyItemType.Instance;

    /// <summary>Whether the template's body is evaluated with no focus (<c>use="absent"</c>).</summary>
    public bool IsAbsentFocus { get; private set; }

    /// <summary>The template's parameters (<c>xsl:param</c>).</summary>
    public IReadOnlyList<LocalParam> LocalParams
    {
        get
        {
            var result = new List<LocalParam>();
            if (Body is not null)
            {
                GatherLocalParams(Body, result);
            }
            return result;
        }
    }

    private static void GatherLocalParams(Expression exp, List<LocalParam> result)
    {
        if (exp is LocalParam lp)
        {
            result.Add(lp);
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                GatherLocalParams(o.ChildExpression, result);
            }
        }
    }

    /// <summary>Prepares the template for use, the first time it's applied: nothing in Saxon-HE.</summary>
    public virtual void Initialize()
    {
    }

    /// <summary>Evaluates the template's body for the context item, writing its result to an outputter.</summary>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">XTTE0590, if the context item isn't of the required type.</exception>
    public void Apply(IOutputter output, IXPathContext context) =>
        Expression.DispatchTailCall(ApplyLeavingTail(output, context));

    /// <summary>
    /// Applies the template to the context item, and may return a tail call (a template call in
    /// a tail position of the body) that the caller must make.
    /// </summary>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>Null if the template has finished, or the tail call that is still to be made.</returns>
    /// <exception cref="XPathException">XTTE0590, if the context item isn't of the required type.</exception>
    public ITailCall? ApplyLeavingTail(IOutputter output, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var th = context.Configuration.TypeHierarchy;
        if (RequiredContextItemType != AnyItemType.Instance &&
            !(context.ContextItem is { } ci && RequiredContextItemType.Matches(ci)))
        {
            var role = new RoleDiagnostic(RoleDiagnostic.Misc, "context item for the template rule", 0);
            var message = role.ComposeErrorMessage(RequiredContextItemType, context.ContextItem!, th);
            throw new XPathException(message, "XTTE0590", (ILocation)this).AsTypeError();
        }
        if (IsAbsentFocus)
        {
            var c2 = context.NewMinorContext();
            c2.CurrentIterator = null;
            context = c2;
        }
        try
        {
            if (System.Threading.Volatile.Read(ref _bodyEvaluator) is null)
            {
                lock (_lock)
                {
                    _bodyEvaluator ??= (Body ?? throw new InvalidOperationException("Template has no body"))
                        .MakeElaborator().ElaborateForPush();
                }
            }
            return _bodyEvaluator!(output, context);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(this).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>Whether the template is declared streamable: never in Saxon-HE.</summary>
    public virtual bool IsDeclaredStreamable => false;

    /// <inheritdoc/>
    /// <remarks>Not used: template rules are exported by their rules
    /// (<see cref="Trans.Rules.Rule.Export"/>).</remarks>
    public void Export(ExpressionPresenter output) => throw new NotSupportedException();

    /// <summary>Writes the template's properties as attributes of the current element.</summary>
    /// <param name="presenter">The presenter.</param>
    public void ExplainProperties(ExpressionPresenter presenter)
    {
        if (!ReferenceEquals(RequiredContextItemType, AnyItemType.Instance))
        {
            presenter.EmitAttribute("cxt", SequenceType.MakeSequenceType(RequiredContextItemType, StaticProperty.ExactlyOne).ToAlphaCode());
        }
        presenter.EmitAttribute("flags", IsAbsentFocus ? "" : "s");
        if (!ReferenceEquals(RequiredType, SequenceType.AnySequence))
        {
            presenter.EmitAttribute("as", RequiredType.ToAlphaCode());
        }
        presenter.EmitAttribute("line", LineNumber);
        presenter.EmitAttribute("module", SystemId);
        if (IsDeclaredStreamable)
        {
            presenter.EmitAttribute("streamable", "1");
        }
    }
}
