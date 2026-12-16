// Ported from net/sf/saxon/expr/CompareToStringConstant.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A value comparison of a string expression with a string constant, using the Unicode
/// codepoint collation, such as <c>@name eq 'x'</c>.
/// </summary>
internal sealed class CompareToStringConstant : CompareToConstant
{
    private readonly UnicodeString _comparand;

    /// <summary>Makes the comparison.</summary>
    /// <param name="operand">The expression compared, whose value is a string.</param>
    /// <param name="op">The value-comparison operator.</param>
    /// <param name="comparand">The constant.</param>
    public CompareToStringConstant(Expression operand, OperatorSymbol op, UnicodeString comparand)
        : base(operand)
    {
        _operator = op;
        _comparand = comparand;
    }

    /// <summary>The constant.</summary>
    public UnicodeString Comparand => _comparand;

    /// <inheritdoc/>
    public override Expression RhsExpression => new StringLiteral(_comparand);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new CompareToStringConstant(LhsExpression.Copy(rebindings), _operator, _comparand);
        ExpressionTool.CopyLocationInfo(this, c2);
        return c2;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is CompareToStringConstant c && c.LhsExpression.IsEqual(LhsExpression)
        && c._comparand.Equals(_comparand)
        && c._operator == _operator;

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0x484b12a0;
        return (h + LhsExpression.GetHashCode()) ^ _comparand.GetHashCode();
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        var s = LhsExpression.EvaluateItem(context)!.UnicodeStringValue;
        var c = CodepointCollator.Instance.CompareStrings(s, _comparand);
        return InterpretComparisonResult(_operator, c);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override string ExpressionName => "compareToString";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter destination)
    {
        destination.StartElement("compareToString", this);
        destination.EmitAttribute("op", _operator.ToDisplayString());
        destination.EmitAttribute("val", Comparand.ToString());
        LhsExpression.Export(destination);
        destination.EndElement();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        ExpressionTool.Parenthesize(LhsExpression) + " " + _operator.ToDisplayString() + " " + _comparand;

    /// <inheritdoc/>
    public override string ToShortString() =>
        LhsExpression.ToShortString() + " " + _operator.ToDisplayString() + " \"" + _comparand + "\"";

    /// <inheritdoc/>
    public override IAtomicComparer? AtomicComparer => CodepointCollatingComparer.Instance;

    /// <inheritdoc/>
    public override IStringCollator? StringCollator => CodepointCollator.Instance;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CompareToStringConstantElaborator();

    /// <summary>Evaluates the comparison.</summary>
    public sealed class CompareToStringConstantElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expression = (CompareToStringConstant)Expression;
            var arg = expression.BaseExpression;
            var argEval = arg.MakeElaborator().ElaborateForUnicodeString(false);
            var nullable = Sagain.Value.Cardinality.AllowsZero(expression.Cardinality);
            var op = expression.ComparisonOperator;
            var comparand = expression.Comparand;
            return context =>
            {
                var value = argEval(context);
                if (nullable && value is null)
                {
                    return false;
                }
                var c = value!.CompareTo(comparand);
                return InterpretComparisonResult(op, c);
            };
        }
    }
}
