// Ported from net/sf/saxon/expr/BinaryExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>An expression with two operands and an operator, such as <c>a + b</c>.</summary>
/// <remarks>
/// The Java uses an operator's <c>hashCode</c>, which varies from run to run; the port uses the
/// enum's value.
/// </remarks>
internal abstract class BinaryExpression : Expression
{
    private readonly Operand _lhs;
    private readonly Operand _rhs;

    /// <summary>Creates the expression.</summary>
    /// <param name="p0">The left operand.</param>
    /// <param name="op">The operator.</param>
    /// <param name="p1">The right operand.</param>
    protected BinaryExpression(Expression p0, OperatorSymbol op, Expression p1)
    {
        Operator = op;
        _lhs = new Operand(this, p0, GetOperandRole(0));
        _rhs = new Operand(this, p1, GetOperandRole(1));
        AdoptChildExpression(p0);
        AdoptChildExpression(p1);
    }

    /// <inheritdoc/>
    public sealed override IEnumerable<Operand> Operands() => OperandList(_lhs, _rhs);

    /// <summary>
    /// The role of an operand: by default a single atomic value. (Called from the constructor, as
    /// in the Java, so it mustn't depend on the subclass's own fields.)
    /// </summary>
    /// <param name="arg">0 for the left operand, 1 for the right.</param>
    protected virtual OperandRole GetOperandRole(int arg) => OperandRole.SingleAtomic;

    /// <summary>The left operand.</summary>
    public Operand Lhs => _lhs;

    /// <summary>The left operand's expression.</summary>
    public Expression LhsExpression
    {
        get => _lhs.ChildExpression;
        set => _lhs.ChildExpression = value;
    }

    /// <summary>The right operand.</summary>
    public Operand Rhs => _rhs;

    /// <summary>The right operand's expression.</summary>
    public Expression RhsExpression
    {
        get => _rhs.ChildExpression;
        set => _rhs.ChildExpression = value;
    }

    /// <summary>The operator.</summary>
    public OperatorSymbol Operator { get; protected set; }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        ResetLocalStaticProperties();
        _lhs.TypeCheck(visitor, contextInfo);
        _rhs.TypeCheck(visitor, contextInfo);
        try
        {
            if (LhsExpression is Literal && RhsExpression is Literal)
            {
                // As in the Java, an empty result isn't expected here (it would fail as the Java does).
                var v = EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!.Materialize();
                return Literal.MakeLiteral(v, this);
            }
        }
        catch (XPathException)
        {
            // if early evaluation fails, suppress the error: the value might not be needed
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
        _lhs.Optimize(visitor, contextInfo);
        _rhs.Optimize(visitor, contextInfo);
        try
        {
            if (visitor.StaticContext.OptimizerOptions.IsSet(OptimizerOptions.ConstantFolding) &&
                LhsExpression is Literal && RhsExpression is Literal)
            {
                var item = EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext());
                if (item is not null)
                {
                    return Literal.MakeLiteral(item.Materialize(), this);
                }
            }
        }
        catch (XPathException)
        {
            // if early evaluation fails, suppress the error: the value might not be needed
        }
        return this;
    }

    /// <inheritdoc/>
    public override void SetFlattened(bool flattened)
    {
        if (GetOperandRole(0).Usage == OperandUsage.Absorption)
        {
            LhsExpression.SetFlattened(flattened);
        }
        if (GetOperandRole(1).Usage == OperandUsage.Absorption)
        {
            RhsExpression.SetFlattened(flattened);
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var lhs = LhsExpression;
        var rhs = RhsExpression;
        if (!Value.Cardinality.AllowsZero(lhs.Cardinality) && lhs.ItemType is IAtomicType &&
            !Value.Cardinality.AllowsZero(rhs.Cardinality) && rhs.ItemType is IAtomicType)
        {
            return StaticProperty.ExactlyOne;
        }
        return StaticProperty.AllowsZeroOrOne;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <summary>Whether <c>a op b</c> always equals <c>b op a</c>.</summary>
    /// <param name="op">The operator.</param>
    protected static bool IsCommutative(OperatorSymbol op) =>
        op is OperatorSymbol.And or OperatorSymbol.Or or OperatorSymbol.Union or OperatorSymbol.Intersect
            or OperatorSymbol.Plus or OperatorSymbol.Times or OperatorSymbol.EqualsSymbol or OperatorSymbol.FEQ
            or OperatorSymbol.NE or OperatorSymbol.FNE;

    /// <summary>Whether <c>(a op b) op c</c> always equals <c>a op (b op c)</c>.</summary>
    /// <param name="op">The operator.</param>
    protected static bool IsAssociative(OperatorSymbol op) =>
        op is OperatorSymbol.And or OperatorSymbol.Or or OperatorSymbol.Union or OperatorSymbol.Intersect
            or OperatorSymbol.Plus or OperatorSymbol.Times;

    /// <summary>Whether two different operators are inverses, such as <c>&lt;</c> and <c>&gt;</c>.</summary>
    /// <param name="op1">One operator.</param>
    /// <param name="op2">The other.</param>
    protected static bool IsInverse(OperatorSymbol op1, OperatorSymbol op2) => op1 != op2 && op1 == OperatorInfo.Inverse(op2);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod | IterateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is BinaryExpression b && HasCompatibleStaticContext(other))
        {
            var lhs1 = LhsExpression;
            var rhs1 = RhsExpression;
            var lhs2 = b.LhsExpression;
            var rhs2 = b.RhsExpression;
            if (Operator == b.Operator)
            {
                if (lhs1.IsEqual(lhs2) && rhs1.IsEqual(rhs2))
                {
                    return true;
                }
                if (IsCommutative(Operator) && lhs1.IsEqual(rhs2) && rhs1.IsEqual(lhs2))
                {
                    return true;
                }
                if (IsAssociative(Operator) && PairwiseEqual(FlattenExpression(new List<Expression>()), b.FlattenExpression(new List<Expression>())))
                {
                    return true;
                }
            }
            return IsInverse(Operator, b.Operator) && lhs1.IsEqual(rhs2) && rhs1.IsEqual(lhs2);
        }
        return false;
    }

    private List<Expression> FlattenExpression(List<Expression> list)
    {
        AddFlattened(LhsExpression, list);
        AddFlattened(RhsExpression, list);
        return list;
    }

    private void AddFlattened(Expression operand, List<Expression> list)
    {
        if (operand is BinaryExpression b && b.Operator == Operator)
        {
            b.FlattenExpression(list);
        }
        else
        {
            // Insert keeping the list in decreasing order of hash code.
            var h = operand.GetHashCode();
            list.Add(operand);
            var i = list.Count - 1;
            while (i > 0 && h > list[i - 1].GetHashCode())
            {
                list[i] = list[i - 1];
                list[i - 1] = operand;
                i--;
            }
        }
    }

    private static bool PairwiseEqual(List<Expression> a, List<Expression> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        for (var i = 0; i < a.Count; i++)
        {
            if (!a[i].Equals(b[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var opHash = Math.Min((int)Operator, (int)OperatorInfo.Inverse(Operator));
        return opHash ^ LhsExpression.GetHashCode() ^ RhsExpression.GetHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        ExpressionTool.Parenthesize(LhsExpression) + " " + DisplayOperator + " " + ExpressionTool.Parenthesize(RhsExpression);

    /// <inheritdoc/>
    public override string ToShortString() =>
        ParenthesizeShort(LhsExpression) + " " + DisplayOperator + " " + ParenthesizeShort(RhsExpression);

    /// <summary>An operand for <see cref="ToShortString"/>, in parentheses if it's a binary expression that binds less tightly (Java <c>parenthesize</c>).</summary>
    private string ParenthesizeShort(Expression operand)
    {
        var operandStr = operand.ToShortString();
        if (operand is BinaryExpression b &&
            OperatorInfo.OperatorPrecedence(b.Operator) < OperatorInfo.OperatorPrecedence(Operator))
        {
            operandStr = "(" + operandStr + ")";
        }
        return operandStr;
    }

    /// <summary>The operator as it's displayed.</summary>
    protected virtual string DisplayOperator => Operator.ToDisplayString();

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement(Tag, this);
        output.EmitAttribute("op", DisplayOperator);
        ExplainExtraAttributes(output);
        LhsExpression.Export(output);
        RhsExpression.Export(output);
        output.EndElement();
    }

    /// <summary>The exported element's name (Java <c>tag()</c>).</summary>
    protected virtual string Tag => "operator";

    /// <summary>Writes any attributes a subclass adds to the exported element.</summary>
    /// <param name="output">The presenter.</param>
    protected virtual void ExplainExtraAttributes(ExpressionPresenter output)
    {
    }
}
