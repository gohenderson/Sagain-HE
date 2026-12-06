// Ported from net/sf/saxon/expr/AndExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>An <c>and</c> expression.</summary>
/// <remarks>
/// User functions aren't ported yet, so optimizing leaves out the rewrite of a tail call on
/// the right to a conditional.
/// </remarks>
public class AndExpression : BooleanExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="p2">The second operand.</param>
    public AndExpression(Expression p1, Expression p2)
        : base(p1, OperatorSymbol.And, p2)
    {
    }

    /// <inheritdoc/>
    protected override Expression PreEvaluate()
    {
        // If the value can be determined from knowledge of one operand, precompute the result
        if (Literal.IsConstantBoolean(LhsExpression, false) || Literal.IsConstantBoolean(RhsExpression, false))
        {
            // A and false() => false(); false() and B => false()
            return Literal.MakeLiteral(BooleanValue.False, this);
        }
        if (Literal.HasEffectiveBooleanValue(LhsExpression, true))
        {
            // true() and B => B
            return ForceToBoolean(RhsExpression);
        }
        if (Literal.HasEffectiveBooleanValue(RhsExpression, true))
        {
            // A and true() => A
            return ForceToBoolean(LhsExpression);
        }
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => LhsExpression.Cost + RhsExpression.Cost / 2; // assume the RHS is evaluated half the time

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new AndExpression(LhsExpression.Copy(rebindings), RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, a2);
        return a2;
    }

    /// <inheritdoc/>
    public override Expression Negate()
    {
        // Apply de Morgan's laws: not(A and B) ==> not(A) or not(B)
        var not0 = SystemFunction.MakeCall("not", RetainedStaticContext!, LhsExpression);
        var not1 = SystemFunction.MakeCall("not", RetainedStaticContext!, RhsExpression);
        var result = new OrExpression(not0, not1);
        return result;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        LhsExpression.EffectiveBooleanValue(context) && RhsExpression.EffectiveBooleanValue(context);

    /// <summary>Joins expressions with <c>and</c>, or returns null if there are none.</summary>
    /// <param name="exprs">The expressions.</param>
    public static Expression? Distribute(IEnumerable<Expression>? exprs)
    {
        Expression? result = null;
        if (exprs is not null)
        {
            foreach (var e in exprs)
            {
                result = result is null ? e : new AndExpression(result, e);
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AndElaborator();

    /// <summary>The elaborator for an <see cref="AndExpression"/>.</summary>
    public class AndElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (AndExpression)Expression;
            var eval0 = expr.LhsExpression.MakeElaborator().ElaborateForBoolean();
            var eval1 = expr.RhsExpression.MakeElaborator().ElaborateForBoolean();
            // Don't throw an error if either branch returns false (Saxon bug 5721): this allows
            // predicates to be reordered without spurious errors.
            return context =>
            {
                XPathException? saved = null;
                try
                {
                    if (!eval0(context))
                    {
                        return false;
                    }
                }
                catch (XPathException err)
                {
                    saved = err;
                }
                if (!eval1(context))
                {
                    return false;
                }
                if (saved is not null)
                {
                    throw saved;
                }
                return true;
            };
        }
    }
}
