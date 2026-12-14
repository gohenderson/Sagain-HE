// Ported from net/sf/saxon/trans/CompoundMode.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Saxon.Expr;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans.Rules;

namespace Saxon.Trans;

/// <summary>
/// A mode from a used package together with the template rules that override it in an
/// <c>xsl:override</c>: the overriding rules are tried first, then the used package's.
/// </summary>
internal class CompoundMode : Mode
{
    private readonly Mode _base;
    private readonly SimpleMode _overrides;
    private readonly int _overridingPrecedence;

    /// <summary>Makes the mode.</summary>
    /// <param name="baseMode">The mode in the used package.</param>
    /// <param name="overrides">The overriding template rules, in a mode of the same name.</param>
    public CompoundMode(Mode baseMode, SimpleMode overrides)
        : base((baseMode ?? throw new ArgumentNullException(nameof(baseMode))).ModeName)
    {
        if (overrides is null)
        {
            throw new ArgumentNullException(nameof(overrides));
        }
        if (!baseMode.ModeName.Equals(overrides.ModeName))
        {
            throw new InvalidOperationException("Base and overriding modes must have the same name");
        }
        if (baseMode.ModeName.Equals(UnnamedModeName))
        {
            throw new InvalidOperationException("Cannot override an unnamed mode");
        }
        if (baseMode.ModeName.Equals(OmniModeName))
        {
            throw new InvalidOperationException("Cannot override mode='#all'");
        }
        _base = baseMode;
        _overrides = overrides;
        MustBeTyped = baseMode.MustBeTyped;
        MustBeUntyped = baseMode.MustBeUntyped;
        _overridingPrecedence = baseMode.MaxPrecedence + 1;
    }

    /// <inheritdoc/>
    public override IBuiltInRuleSet BuiltInRuleSet => _base.BuiltInRuleSet;

    /// <inheritdoc/>
    public override SimpleMode ActivePart => _overrides;

    /// <inheritdoc/>
    public override bool IsEmpty => _base.IsEmpty && _overrides.IsEmpty;

    /// <inheritdoc/>
    public override int MaxPrecedence => _overridingPrecedence;

    /// <inheritdoc/>
    public override int MaxRank => _overrides.MaxRank;

    /// <inheritdoc/>
    public override void ComputeRankings(int start) => _overrides.ComputeRankings(_base.MaxRank + 1);

    /// <inheritdoc/>
    public override void ProcessRules(Action<Rule> action)
    {
        _overrides.ProcessRules(action);
        _base.ProcessRules(action);
    }

    /// <inheritdoc/>
    public override ISet<NamespaceUri> GetExplicitNamespaces(NamePool pool)
    {
        var r = new HashSet<NamespaceUri>(_base.GetExplicitNamespaces(pool));
        r.UnionWith(_overrides.GetExplicitNamespaces(pool));
        return r;
    }

    /// <inheritdoc/>
    public override void AllocateAllBindingSlots(Style.StylesheetPackage pack)
    {
        if (!BindingSlotsAllocated)
        {
            var baseBindings = _base.DeclaringComponent!.ComponentBindings;
            var newBindings = new List<ComponentBinding>(baseBindings);
            var comp = DeclaringComponent!;
            comp.ComponentBindings = newBindings;
            SimpleMode.ForceAllocateAllBindingSlots(pack, _overrides, newBindings);
            BindingSlotsAllocated = true;
        }
    }

    /// <inheritdoc/>
    public override Rule? GetRule(IItem item, IXPathContext context) =>
        _overrides.GetRule(item, context) ?? _base.GetRule(item, context);

    /// <inheritdoc/>
    public override int StackFrameSlotsNeeded => Math.Max(_base.StackFrameSlotsNeeded, _overrides.StackFrameSlotsNeeded);

    /// <inheritdoc/>
    public override Rule? GetRule(IItem item, IXPathContext context, Func<Rule, bool>? filter) =>
        _overrides.GetRule(item, context, filter) ?? _base.GetRule(item, context, filter);

    /// <inheritdoc/>
    public override bool IsCopyNamespaces => _base.IsCopyNamespaces;

    /// <inheritdoc/>
    public override void ExportTemplateRules(ExpressionPresenter presenter)
    {
        _overrides.ExportTemplateRules(presenter);
        _base.ExportTemplateRules(presenter);
    }

    /// <inheritdoc/>
    public override void ExplainTemplateRules(ExpressionPresenter presenter)
    {
        _overrides.ExplainTemplateRules(presenter);
        _base.ExplainTemplateRules(presenter);
    }
}
