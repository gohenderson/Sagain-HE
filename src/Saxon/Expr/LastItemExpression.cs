// Ported from net/sf/saxon/expr/LastItemExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>The last item of a sequence: <c>E[last()]</c>.</summary>
/// <remarks>Streaming isn't ported.</remarks>
internal sealed class LastItemExpression : SingleItemFilter
{
    /// <summary>Creates the expression.</summary>
    /// <param name="base">The sequence.</param>
    public LastItemExpression(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new LastItemExpression(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => GetLast(BaseExpression.Iterate(context));

    /// <inheritdoc/>
    public override string ExpressionName => "lastOf";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LastItemExprElaborator();

    /// <summary>Evaluates <c>E[last()]</c>.</summary>
    public class LastItemExprElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (LastItemExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => GetLast(baseEval(context));
        }
    }

    /// <summary>The last item an iterator gives, or null if none.</summary>
    /// <param name="iter">The iterator.</param>
    public static IItem? GetLast(ISequenceIterator iter)
    {
        if (iter is IReversibleIterator ri)
        {
            return ri.GetReverseIterator().Next();
        }
        IItem? current = null;
        while (true)
        {
            var item = iter?.Next();
            if (item is null)
            {
                return current;
            }
            current = item;
        }
    }
}
