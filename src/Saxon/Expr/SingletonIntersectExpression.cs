// Ported from net/sf/saxon/expr/SingletonIntersectExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>
/// <c>A intersect B</c> where A is at most one node: whether that node is among B, found by
/// searching B rather than by merging two sorted sequences. The optimizer makes it.
/// </summary>
internal sealed class SingletonIntersectExpression : VennExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p1">The singleton operand.</param>
    /// <param name="op">The operator (intersect).</param>
    /// <param name="p2">The operand searched.</param>
    public SingletonIntersectExpression(Expression p1, OperatorSymbol op, Expression p2)
        : base(p1, op, p2)
    {
    }

    /// <inheritdoc/>
    public override Expression Simplify() => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new SingletonIntersectExpression(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var m = (INodeInfo?)LhsExpression.EvaluateItem(context);
        if (m is null)
        {
            return EmptyIterator.Instance;
        }
        var iter = RhsExpression.Iterate(context);
        INodeInfo? n;
        while ((n = (INodeInfo?)iter.Next()) is not null)
        {
            if (n.Equals(m))
            {
                iter.Dispose();
                return SingletonIterator.MakeIterator(m);
            }
        }
        return EmptyIterator.Instance;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        var m = (INodeInfo?)LhsExpression.EvaluateItem(context);
        return m is not null && ContainsNode(RhsExpression.Iterate(context), m);
    }

    /// <summary>Whether a sequence contains a node.</summary>
    /// <param name="iter">The sequence.</param>
    /// <param name="m">The node.</param>
    public static bool ContainsNode(ISequenceIterator iter, IGNode m)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        IGNode? n;
        while ((n = (IGNode?)iter.Next()) is not null)
        {
            if (n.Equals(m))
            {
                iter.Dispose();
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "singleton-intersect";

    /// <inheritdoc/>
    protected override string DisplayOperator => "among";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SingletonIntersectElaborator();

    /// <summary>The elaborator for a <see cref="SingletonIntersectExpression"/>.</summary>
    public class SingletonIntersectElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (SingletonIntersectExpression)Expression;
            var lhs = exp.LhsExpression.MakeElaborator().ElaborateForItem();
            var rhs = exp.RhsExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var node = (IGNode?)lhs(context);
                if (node is null)
                {
                    return null;
                }
                var nodeSet = rhs(context);
                return ContainsNode(nodeSet, node) ? node : null;
            };
        }
    }

    /// <inheritdoc/>
    protected override string Tag => "among";
}
