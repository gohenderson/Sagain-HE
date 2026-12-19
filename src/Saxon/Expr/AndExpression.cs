// Ported from net/sf/saxon/expr/AndExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>An <c>and</c> expression.</summary>
internal class AndExpression : BooleanExpression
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

    /// <summary>
    /// Optimizes the operands, then rewrites <c>A and f(...)</c>, where <c>f</c> is a user function
    /// returning a boolean and the expression isn't in a loop, as <c>if (A) then f(...) else
    /// false()</c>, so that a recursive call there is a tail call (QT3 test qxmp290).
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var t = base.Optimize(visitor, contextInfo);
        if (t != this)
        {
            return t;
        }
        // Only where B is a user function call (we can't tell whether it's recursive), so as not
        // to disturb other optimizations of "and" (where clauses in FLWOR expressions).
        var th = visitor.Configuration.TypeHierarchy;
        if (RhsExpression is UserFunctionCall &&
            th.IsSubType(RhsExpression.ItemType, Type.BuiltInAtomicType.Boolean) &&
            !ExpressionTool.IsLoopingSubexpression(this, null))
        {
            var cond = Instruct.Choose.MakeConditional(
                LhsExpression, RhsExpression, Literal.MakeLiteral(BooleanValue.False, this));
            ExpressionTool.CopyLocationInfo(this, cond);
            return cond;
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

    /// <inheritdoc/>
    protected override string Tag => "and";
}
