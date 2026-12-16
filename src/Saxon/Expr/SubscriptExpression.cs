// Ported from net/sf/saxon/expr/SubscriptExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>The item at a position that doesn't depend on the focus: <c>E[N]</c>.</summary>
/// <remarks>Streaming isn't ported.</remarks>
internal sealed class SubscriptExpression : SingleItemFilter
{
    private readonly Operand _subscriptOp;

    /// <summary>Creates the expression.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="subscript">The position, a number whose value doesn't depend on the focus.</param>
    public SubscriptExpression(Expression @base, Expression subscript)
        : base(@base)
    {
        _subscriptOp = new Operand(this, subscript, OperandRole.SingleAtomic); // the Java has "TODO: should be OPTIONAL_NUMERIC?"
    }

    /// <summary>The position.</summary>
    public Expression Subscript
    {
        get => _subscriptOp.ChildExpression;
        set => _subscriptOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.TypeCheck(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        if (Literal.IsConstantOne(Subscript))
        {
            return FirstItemExpression.MakeFirstItemExpression(BaseExpression);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new SubscriptExpression(BaseExpression.Copy(rebindings), Subscript.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(Operand, _subscriptOp);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is SubscriptExpression s && BaseExpression.IsEqual(s.BaseExpression) && Subscript.IsEqual(s.Subscript);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => BaseExpression.GetHashCode() ^ Subscript.GetHashCode();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <summary>The item at a position (from 1) of a sequence, or null if there is none.</summary>
    /// <param name="iter">The sequence, which this reads from.</param>
    /// <param name="index">The position, 1 or more.</param>
    public static IItem? GetItemAt(ISequenceIterator iter, int index)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        if (index == 1)
        {
            return iter.Next();
        }
        if (iter is ProgressiveIterator pi)
        {
            return pi.MemoSequence.ItemAt(index - 1);
        }
        if (iter is IGroundedIterator { IsActuallyGrounded: true })
        {
            return SequenceTool.ToGroundedValue(iter).ItemAt(index - 1);
        }
        using var tail = TailIterator.Make(iter, index);
        return tail.Next();
    }

    /// <inheritdoc/>
    public override string ExpressionName => "subscript";

    /// <inheritdoc/>
    public override string ToString() => ExpressionTool.Parenthesize(BaseExpression) + "[" + Subscript + "]";

    /// <inheritdoc/>
    public override string ToShortString() => ExpressionTool.Parenthesize(BaseExpression) + "[" + Subscript.ToShortString() + "]";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SubscriptExprElaborator();

    /// <summary>Evaluates <c>E[N]</c>, reading no further than item N.</summary>
    public class SubscriptExprElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (SubscriptExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var indexEval = expr.Subscript.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var index = (NumericValue?)indexEval(context);
                if (index is null)
                {
                    return null;
                }
                var intIndex = index.AsSubscript();
                if (intIndex != -1)
                {
                    using var iter = baseEval(context);
                    return GetItemAt(iter, intIndex);
                }
                // there is no item at the required position
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("subscript", this);
        BaseExpression.Export(output);
        Subscript.Export(output);
        output.EndElement();
    }
}
