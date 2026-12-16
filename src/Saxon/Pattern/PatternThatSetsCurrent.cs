// Ported from net/sf/saxon/pattern/PatternThatSetsCurrent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Flwor;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Pattern;

/// <summary>
/// A pattern that holds the item being matched in a variable, for the calls on
/// <c>current()</c> in its predicates (which <see cref="MatchPattern.BindCurrent"/> makes
/// references to the variable).
/// </summary>
internal class PatternThatSetsCurrent : MatchPattern
{
    private readonly LocalVariableBinding _binding;
    private MatchPattern _wrappedPattern;

    /// <summary>Creates the pattern, with a new variable.</summary>
    /// <param name="wrappedPattern">The pattern.</param>
    public PatternThatSetsCurrent(MatchPattern wrappedPattern)
        : this(wrappedPattern, new LocalVariableBinding(Current.FnCurrent, SequenceType.SingleItem))
    {
    }

    /// <summary>Creates the pattern.</summary>
    /// <param name="wrappedPattern">The pattern.</param>
    /// <param name="binding">The variable that holds the item being matched.</param>
    public PatternThatSetsCurrent(MatchPattern wrappedPattern, LocalVariableBinding binding)
    {
        _wrappedPattern = wrappedPattern;
        _binding = binding;
        binding.RequiredType = SequenceType.MakeSequenceType(wrappedPattern.ItemType, StaticProperty.ExactlyOne);
        AdoptChildExpression(wrappedPattern);
        SetPriority(wrappedPattern.DefaultPriority);
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => new Operand(this, _wrappedPattern, OperandRole.SingleAtomic);

    /// <summary>The variable that holds the item being matched.</summary>
    public ILocalBinding CurrentBinding => _binding;

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding) => ReferenceEquals(binding, _binding);

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree)
    {
        slotManager.AllocateSlotNumber(Current.FnCurrent, null);
        _binding.SlotNumber = nextFree++;
        return _wrappedPattern.AllocateSlots(slotManager, nextFree);
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context)
    {
        context.SetLocalVariable(_binding.LocalSlotNumber, item);
        return _wrappedPattern.Matches(item, context);
    }

    /// <inheritdoc/>
    public override IItemType ItemType => _wrappedPattern.ItemType;

    /// <inheritdoc/>
    public override MatchPattern SimplifyPattern()
    {
        _wrappedPattern = _wrappedPattern.SimplifyPattern();
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _wrappedPattern = _wrappedPattern.TypeCheckPattern(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override UType UType => _wrappedPattern.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) => _wrappedPattern.GetFingerprint(nodeKind);

    /// <inheritdoc/>
    public override string Reconstruct() => _wrappedPattern.ToString();

    /// <inheritdoc/>
    public override HostLanguage HostLanguage => _wrappedPattern.HostLanguage;

    /// <inheritdoc/>
    public override bool IsMotionless => _wrappedPattern.IsMotionless;

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        _wrappedPattern.MatchesBeneathAnchor(node, anchor, context);

    /// <inheritdoc/>
    public override MatchPattern ConvertToTypedPattern(string val)
    {
        var w2 = _wrappedPattern.ConvertToTypedPattern(val);
        return ReferenceEquals(w2, _wrappedPattern) ? this : new PatternThatSetsCurrent(w2);
    }

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var newCurrent = new LocalVariableBinding(Current.FnCurrent, SequenceType.SingleItem);
        rebindings.Put(_binding, newCurrent);
        var n = new PatternThatSetsCurrent(_wrappedPattern.CopyPattern(rebindings), newCurrent);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <summary>The pattern.</summary>
    public MatchPattern WrappedPattern => _wrappedPattern;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.withCurrent");
        _wrappedPattern.Export(output);
        output.EndElement();
    }
}
