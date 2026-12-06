// Ported from net/sf/saxon/expr/BooleanExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>An <c>and</c> or <c>or</c> expression.</summary>
/// <remarks>
/// Functions aren't ported yet, so where the Java wraps an operand in <c>fn:boolean()</c>
/// (<c>forceToBoolean</c>) the expression is kept as it is instead, which gives the same result;
/// <see cref="Negate"/>, which needs <c>fn:not()</c>, isn't supported yet; and
/// <see cref="Optimize"/> leaves out <c>BooleanFn.rewriteEffectiveBooleanValue</c>.
/// </remarks>
public abstract class BooleanExpression : BinaryExpression, INegatable
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="op">The operator: <see cref="OperatorSymbol.And"/> or <see cref="OperatorSymbol.Or"/>.</param>
    /// <param name="p2">The second operand.</param>
    protected BooleanExpression(Expression p1, OperatorSymbol op, Expression p2)
        : base(p1, op, p2)
    {
    }

    /// <inheritdoc/>
    public override string ExpressionName => Operator.ToDisplayString() + "-expression";

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);
        TypeChecker.EbvTypeCheck(LhsExpression, visitor);
        TypeChecker.EbvTypeCheck(RhsExpression, visitor);
        // Precompute the EBV of any constant operand
        if (LhsExpression is Literal { GroundedValue: not BooleanValue } lhs)
        {
            LhsExpression = Literal.MakeLiteral(BooleanValue.Get(lhs.GroundedValue.EffectiveBooleanValue()), this);
        }
        if (RhsExpression is Literal { GroundedValue: not BooleanValue } rhs)
        {
            RhsExpression = Literal.MakeLiteral(BooleanValue.Get(rhs.GroundedValue.EffectiveBooleanValue()), this);
        }
        return PreEvaluate();
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        OptimizeChildren(visitor, contextInfo);
        var forStreaming = visitor.IsOptimizeForStreaming;
        LhsExpression = ExpressionTool.UnsortedIfHomogeneous(LhsExpression, forStreaming);
        RhsExpression = ExpressionTool.UnsortedIfHomogeneous(RhsExpression, forStreaming);
        return PreEvaluate();
    }

    /// <summary>Simplifies the expression if one operand is a constant.</summary>
    protected abstract Expression PreEvaluate();

    /// <summary>
    /// The operand as a boolean expression, or null if it would need wrapping in
    /// <c>fn:boolean()</c>, which isn't ported yet (the Java's <c>forceToBoolean</c>).
    /// </summary>
    /// <param name="input">The operand.</param>
    protected static Expression? ForceToBoolean(Expression input) =>
        ReferenceEquals((input ?? throw new ArgumentNullException(nameof(input))).ItemType, BuiltInAtomicType.Boolean) &&
        input.Cardinality == StaticProperty.AllowsOne
            ? input
            : null;

    /// <inheritdoc/>
    public bool IsNegatable(TypeHierarchy th) => true;

    /// <inheritdoc/>
    public abstract Expression Negate();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public abstract override bool EffectiveBooleanValue(IXPathContext context);

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <summary>Lists the operands of a tree of <c>and</c> expressions.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="list">The list to add to.</param>
    public static void ListAndComponents(Expression exp, IList<Expression> list)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (exp is BooleanExpression { Operator: OperatorSymbol.And })
        {
            foreach (var o in exp.Operands())
            {
                ListAndComponents(o.ChildExpression, list);
            }
        }
        else
        {
            list.Add(exp);
        }
    }

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => OperandRole.Inspect;
}
