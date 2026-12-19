// Ported from net/sf/saxon/expr/CompareToIntegerConstant.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A value comparison of a numeric expression with an integer constant, such as
/// <c>$x eq 3</c>.
/// </summary>
/// <remarks>
/// Saxon bug (SAXON-BUGS.md, 151): the Java's elaborator compares a double or float operand with
/// the constant by <c>Double.compare</c>, which puts -0.0 below 0.0, so <c>-0.0 eq 0</c> is
/// false there and true in <c>effectiveBooleanValue</c>. The port compares as
/// <c>DoubleValue.compareTo(long)</c> does, so -0.0 equals 0 both ways.
/// </remarks>
internal sealed class CompareToIntegerConstant : CompareToConstant
{
    private readonly long _comparand;

    /// <summary>Makes the comparison.</summary>
    /// <param name="operand">The expression compared, whose value is numeric.</param>
    /// <param name="op">The value-comparison operator.</param>
    /// <param name="comparand">The constant.</param>
    public CompareToIntegerConstant(Expression operand, OperatorSymbol op, long comparand)
        : base(operand)
    {
        _operator = op;
        _comparand = comparand;
    }

    /// <summary>The constant.</summary>
    public long Comparand => _comparand;

    /// <inheritdoc/>
    public override Expression RhsExpression => Literal.MakeLiteral(new Int64Value(_comparand));

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new CompareToIntegerConstant(LhsExpression.Copy(rebindings), _operator, _comparand);
        ExpressionTool.CopyLocationInfo(this, c2);
        return c2;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is CompareToIntegerConstant c && c.LhsExpression.IsEqual(LhsExpression)
        && c._comparand == _comparand
        && c._operator == _operator;

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0x136b12a0;
        return (h + LhsExpression.GetHashCode()) ^ (int)_comparand;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        var n = (NumericValue)LhsExpression.EvaluateItem(context)!;
        if (n.IsNaN)
        {
            return _operator == OperatorSymbol.FNE;
        }
        var c = n.CompareTo(_comparand);
        return InterpretComparisonResult(_operator, c);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override string ExpressionName => "compareToInt";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter destination)
    {
        destination.StartElement("compareToInt", this);
        destination.EmitAttribute("op", _operator.ToDisplayString());
        destination.EmitAttribute("val", _comparand.ToString(CultureInfo.InvariantCulture));
        LhsExpression.Export(destination);
        destination.EndElement();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        ExpressionTool.Parenthesize(LhsExpression) + " " + _operator.ToDisplayString() + " " +
        _comparand.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public override string ToShortString() =>
        LhsExpression.ToShortString() + " " + _operator.ToDisplayString() + " " +
        _comparand.ToString(CultureInfo.InvariantCulture);

    // Note: this treats NaN=NaN as true, but it doesn't matter, because the rhs will never be NaN.
    /// <inheritdoc/>
    public override IAtomicComparer? AtomicComparer => DoubleSortComparer.Instance;

    // actually, the question doesn't arise.
    /// <inheritdoc/>
    public override IStringCollator? StringCollator => CodepointCollator.Instance;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CompareToIntegerConstantElaborator();

    /// <summary>Evaluates the comparison, with the constant converted to the operand's type in advance.</summary>
    public sealed class CompareToIntegerConstantElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expression = (CompareToIntegerConstant)Expression;
            var arg = expression.BaseExpression;
            var argEval = arg.MakeElaborator().ElaborateForItem();
            var op = expression.ComparisonOperator;
            var comparand = expression.Comparand;
            var th = Configuration.TypeHierarchy;
            var operandType = arg.ItemType;
            var isDouble = th.IsSubType(operandType, BuiltInAtomicType.Double);
            var isFloat = th.IsSubType(operandType, BuiltInAtomicType.Float);
            var isInteger = th.IsSubType(operandType, BuiltInAtomicType.Integer);
            var isDecimal = !isInteger && th.IsSubType(operandType, BuiltInAtomicType.Decimal);
            if (isInteger)
            {
                return context =>
                {
                    var val = (IntegerValue)argEval(context)!;
                    return InterpretComparisonResult(op, val.CompareTo(comparand));
                };
            }
            if (isDouble || isFloat)
            {
                // convert constant to double in advance
                var constant = (double)comparand;
                return context =>
                {
                    var val = ((NumericValue)argEval(context)!).ToDouble();
                    if (double.IsNaN(val))
                    {
                        return op == OperatorSymbol.FNE;
                    }
                    // Saxon bug 151: the Java's Double.compare puts -0.0 below 0.
                    var c = val == constant ? 0 : val < constant ? -1 : +1;
                    return InterpretComparisonResult(op, c);
                };
            }
            if (isDecimal)
            {
                // convert constant to BigDecimal in advance
                var deci = BigDecimal.ValueOf(comparand);
                return context =>
                {
                    var val = ((NumericValue)argEval(context)!).ToBigDecimal();
                    return InterpretComparisonResult(op, val.CompareTo(deci));
                };
            }
            // Otherwise, the type is not statically known or is known to be untyped
            return context =>
            {
                var num = (NumericValue)argEval(context)!;
                if (num.IsNaN)
                {
                    return op == OperatorSymbol.FNE;
                }
                var c = num.CompareTo(comparand);
                return InterpretComparisonResult(op, c);
            };
        }
    }
}
