// Ported from net/sf/saxon/expr/CompareToConstant.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A value comparison of an expression with a constant: the superclass of
/// <see cref="CompareToIntegerConstant"/> and <see cref="CompareToStringConstant"/>.
/// </summary>
/// <remarks>
/// Saxon-HE's own optimizer doesn't make these; a compiled (SEF) package made by Saxon-EE can
/// hold them (<c>compareToInt</c> and <c>compareToString</c>), and the loader makes them, as in
/// the Java.
/// </remarks>
internal abstract class CompareToConstant : UnaryExpression, IComparisonExpression
{
    /// <summary>The comparison operator.</summary>
    protected OperatorSymbol _operator;

    /// <summary>Creates the expression.</summary>
    /// <param name="p0">The expression compared with the constant.</param>
    protected CompareToConstant(Expression p0)
        : base(p0)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SingleAtomic;

    /// <inheritdoc/>
    public Expression LhsExpression => BaseExpression;

    /// <inheritdoc/>
    public Operand Lhs => Operand;

    /// <inheritdoc/>
    public abstract Expression RhsExpression { get; }

    /// <inheritdoc/>
    public Operand Rhs => new(this, RhsExpression, OperandRole.SingleAtomic);

    /// <summary>The comparison operator.</summary>
    public OperatorSymbol ComparisonOperator => _operator;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        if (LhsExpression is Literal)
        {
            return Literal.MakeLiteral(BooleanValue.Get(EffectiveBooleanValue(null!)), this);
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public OperatorSymbol SingletonOperator => _operator;

    /// <inheritdoc/>
    public bool ConvertsUntypedToOther => true;

    /// <inheritdoc/>
    public abstract IAtomicComparer? AtomicComparer { get; }

    /// <inheritdoc/>
    public abstract IStringCollator? StringCollator { get; }

    /// <summary>Turns the result of a comparison (negative, zero, positive) into the answer for an operator.</summary>
    /// <param name="op">A value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="c">The result of comparing the two values.</param>
    public static bool InterpretComparisonResult(OperatorSymbol op, int c) => op switch
    {
        OperatorSymbol.FEQ => c == 0,
        OperatorSymbol.FNE => c != 0,
        OperatorSymbol.FGT => c > 0,
        OperatorSymbol.FLT => c < 0,
        OperatorSymbol.FGE => c >= 0,
        OperatorSymbol.FLE => c <= 0,
        _ => throw new NotSupportedException("Unknown operator " + op),
    };
}
