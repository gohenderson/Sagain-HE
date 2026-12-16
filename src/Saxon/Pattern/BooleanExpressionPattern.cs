// Ported from net/sf/saxon/pattern/BooleanExpressionPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>
/// A predicate pattern, <c>.[E]</c>: it matches an item when <c>E</c>, with the item as the
/// context item, is true.
/// </summary>
internal class BooleanExpressionPattern : MatchPattern, IPatternWithPredicate
{
    private readonly Operand _expressionOp;
    private BooleanEvaluator? _predicateEvaluator;

    /// <summary>Creates the pattern.</summary>
    /// <param name="expression">The predicate.</param>
    public BooleanExpressionPattern(Expression expression)
    {
        _expressionOp = new Operand(this, expression, OperandRole.SingleAtomic);
        SetPriority(1); // see QT4 issue 2499
    }

    /// <inheritdoc/>
    public Expression Predicate => _expressionOp.ChildExpression;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _expressionOp;

    /// <inheritdoc/>
    public override UType UType =>
        Predicate is InstanceOfExpression io ? io.RequiredItemType.UType : UType.Any;

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree) =>
        ExpressionTool.AllocateSlots(Predicate, nextFree, slotManager);

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var cit = visitor.Configuration.DefaultContextItemStaticInfo;
        _expressionOp.ChildExpression = Predicate.TypeCheck(visitor, cit);
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var cit = visitor.Configuration.DefaultContextItemStaticInfo;
        _expressionOp.ChildExpression = Predicate.Optimize(visitor, cit);
        return this;
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context)
    {
        _predicateEvaluator ??= Predicate.MakeElaborator().ElaborateForBoolean();
        var c2 = context.NewMinorContext();
        c2.CurrentIterator = new ManualIterator(item);
        c2.CurrentOutputUri = null;
        try
        {
            return _predicateEvaluator(c2);
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public override IItemType ItemType =>
        Predicate is InstanceOfExpression io && io.BaseExpression is ContextItemExpression
            ? io.RequiredItemType
            : AnyItemType.Instance;

    /// <inheritdoc/>
    public override string Reconstruct() => ".[" + Predicate + "]";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is BooleanExpressionPattern b && b.Predicate.IsEqual(Predicate);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x7aeffea9 ^ Predicate.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new BooleanExpressionPattern(Predicate.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.booleanExp");
        Predicate.Export(output);
        output.EndElement();
    }
}
