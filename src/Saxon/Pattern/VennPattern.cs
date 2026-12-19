// Ported from net/sf/saxon/pattern/VennPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Pattern;

/// <summary>A pattern made of two others by <c>union</c>, <c>intersect</c> or <c>except</c>.</summary>
internal abstract class VennPattern : MatchPattern
{
    /// <summary>The first operand.</summary>
    protected MatchPattern P1 { get; private set; }

    /// <summary>The second operand.</summary>
    protected MatchPattern P2 { get; private set; }

    /// <summary>Creates the pattern.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="p2">The second operand.</param>
    protected VennPattern(MatchPattern p1, MatchPattern p2)
    {
        P1 = p1;
        P2 = p2;
        AdoptChildExpression(p1);
        AdoptChildExpression(p2);
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(
        new Operand(this, P1, OperandRole.SameFocusAction),
        new Operand(this, P2, OperandRole.SameFocusAction));

    /// <inheritdoc/>
    public override MatchPattern SimplifyPattern()
    {
        P1 = P1.SimplifyPattern();
        P2 = P2.SimplifyPattern();
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        P1 = P1.TypeCheckPattern(visitor, contextInfo);
        P2 = P2.TypeCheckPattern(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override void BindCurrent(ILocalBinding binding)
    {
        P1.BindCurrent(binding);
        P2.BindCurrent(binding);
    }

    /// <inheritdoc/>
    public override bool IsMotionless => P1.IsMotionless && P2.IsMotionless;

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree)
    {
        nextFree = P1.AllocateSlots(slotManager, nextFree);
        return P2.AllocateSlots(slotManager, nextFree);
    }

    /// <summary>Adds the operands, and theirs if they are Venn patterns too, to a set.</summary>
    /// <param name="set">The set.</param>
    public void GatherComponentPatterns(ISet<MatchPattern> set)
    {
        if (P1 is VennPattern v1)
        {
            v1.GatherComponentPatterns(set);
        }
        else
        {
            set.Add(P1);
        }
        if (P2 is VennPattern v2)
        {
            v2.GatherComponentPatterns(set);
        }
        else
        {
            set.Add(P2);
        }
    }

    /// <inheritdoc/>
    public override int Dependencies => P1.Dependencies | P2.Dependencies;

    /// <summary>The first operand.</summary>
    public MatchPattern Lhs => P1;

    /// <summary>The second operand.</summary>
    public MatchPattern Rhs => P2;

    /// <inheritdoc/>
    public override bool MatchesCurrentGroup => P1.MatchesCurrentGroup || P2.MatchesCurrentGroup;

    /// <summary>Whether another Venn pattern of the same class has the same component patterns.</summary>
    /// <param name="other">The other pattern.</param>
    protected bool HasSameComponents(VennPattern other)
    {
        var s0 = new HashSet<MatchPattern>();
        GatherComponentPatterns(s0);
        var s1 = new HashSet<MatchPattern>();
        other.GatherComponentPatterns(s1);
        return s0.SetEquals(s1);
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is VennPattern v && HasSameComponents(v);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x6bd723a6 ^ P1.GetHashCode() ^ P2.GetHashCode();

    /// <summary>The operator: "union", "intersect" or "except".</summary>
    protected abstract string OperatorName { get; }

    /// <inheritdoc/>
    public override string Reconstruct() => P1 + " " + OperatorName + " " + P2;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.venn");
        output.EmitAttribute("op", OperatorName);
        P1.Export(output);
        P2.Export(output);
        output.EndElement();
    }
}
