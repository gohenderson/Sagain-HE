// Ported from net/sf/saxon/expr/OrExpression.java (Saxon-HE 13.1).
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

/// <summary>An <c>or</c> expression.</summary>
internal class OrExpression : BooleanExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="p2">The second operand.</param>
    public OrExpression(Expression p1, Expression p2)
        : base(p1, OperatorSymbol.Or, p2)
    {
    }

    /// <inheritdoc/>
    protected override Expression PreEvaluate()
    {
        if (Literal.HasEffectiveBooleanValue(LhsExpression, true) || Literal.HasEffectiveBooleanValue(RhsExpression, true))
        {
            // A or true() => true(); true() or B => true()
            return Literal.MakeLiteral(BooleanValue.True, this);
        }
        if (Literal.HasEffectiveBooleanValue(LhsExpression, false))
        {
            // false() or B => B
            return ForceToBoolean(RhsExpression);
        }
        if (Literal.HasEffectiveBooleanValue(RhsExpression, false))
        {
            // A or false() => A
            return ForceToBoolean(LhsExpression);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var e = base.Optimize(visitor, contextInfo);
        if (e != this)
        {
            return e;
        }
        // If this is a top-level or-expression then try to replace multiple branches with a general comparison
        if (ParentExpression is not OrExpression)
        {
            var e2 = visitor.ObtainOptimizer().TryGeneralComparison(visitor, contextInfo, this);
            if (e2 != this)
            {
                return e2;
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => LhsExpression.Cost + RhsExpression.Cost / 2; // assume the RHS is evaluated half the time

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new OrExpression(LhsExpression.Copy(rebindings), RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override Expression Negate()
    {
        // Apply de Morgan's laws: not(A or B) ==> not(A) and not(B)
        var not0 = SystemFunction.MakeCall("not", RetainedStaticContext!, LhsExpression);
        var not1 = SystemFunction.MakeCall("not", RetainedStaticContext!, RhsExpression);
        var result = new AndExpression(not0, not1);
        ExpressionTool.CopyLocationInfo(this, result);
        return result;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        LhsExpression.EffectiveBooleanValue(context) || RhsExpression.EffectiveBooleanValue(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new OrElaborator();

    /// <summary>The elaborator for an <see cref="OrExpression"/>.</summary>
    internal class OrElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (OrExpression)Expression;
            var eval0 = expr.LhsExpression.MakeElaborator().ElaborateForBoolean();
            var eval1 = expr.RhsExpression.MakeElaborator().ElaborateForBoolean();
            // Don't throw an error if either branch returns true (Saxon bug 5721), as XPath 4.0's
            // rules for guarded expressions require, even if the operands are reordered.
            return context =>
            {
                XPathException? saved = null;
                try
                {
                    if (eval0(context))
                    {
                        return true;
                    }
                }
                catch (XPathException err)
                {
                    saved = err;
                }
                if (eval1(context))
                {
                    return true;
                }
                if (saved is not null)
                {
                    throw saved;
                }
                return false;
            };
        }
    }

    /// <inheritdoc/>
    protected override string Tag => "or";
}
