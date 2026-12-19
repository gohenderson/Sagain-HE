// Ported from net/sf/saxon/expr/IntegerRangeTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Whether any item of a sequence is a whole number between two integers: what the optimizer
/// makes of <c>$x = (M to N)</c>.
/// </summary>
internal sealed class IntegerRangeTest : Expression
{
    private readonly Operand _valueOp;
    private readonly Operand _minOp;
    private readonly Operand _maxOp;

    /// <summary>Creates the test.</summary>
    /// <param name="value">The values to test.</param>
    /// <param name="min">The lowest integer of the range.</param>
    /// <param name="max">The highest integer of the range.</param>
    public IntegerRangeTest(Expression value, Expression min, Expression max)
    {
        _valueOp = new Operand(this, value, OperandRole.AtomicSequence);
        _minOp = new Operand(this, min, OperandRole.SingleAtomic);
        _maxOp = new Operand(this, max, OperandRole.SingleAtomic);
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_valueOp, _minOp, _maxOp);

    /// <summary>The values to test.</summary>
    public Expression Value
    {
        get => _valueOp.ChildExpression;
        set => _valueOp.ChildExpression = value;
    }

    /// <summary>The lowest integer of the range.</summary>
    public Expression Min
    {
        get => _minOp.ChildExpression;
        set => _minOp.ChildExpression = value;
    }

    /// <summary>The highest integer of the range.</summary>
    public Expression Max
    {
        get => _maxOp.ChildExpression;
        set => _maxOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        // Already done, we only get one of these expressions after the operands have been analyzed
        this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (Literal.IsEmptySequence(Min) || Literal.IsEmptySequence(Max) || Literal.IsEmptySequence(Value))
        {
            return Literal.MakeLiteral(BooleanValue.False);
        }
        if (Min is Literal && Max is Literal && Value is Literal)
        {
            return Literal.MakeLiteral((BooleanValue)EvaluateItem(visitor.MakeDynamicContext()));
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new IntegerRangeTest(Value.Copy(rebindings), Min.Copy(rebindings), Max.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is IntegerRangeTest t && t.Value.IsEqual(Value) && t.Min.IsEqual(Min) && t.Max.IsEqual(Max);

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = Value.GetHashCode() + 77;
        h ^= Min.GetHashCode() ^ Max.GetHashCode();
        return h;
    }

    /// <inheritdoc/>
    public override IItem EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        try
        {
            return Eval(c => Min.EvaluateItem(c), c => Max.EvaluateItem(c), c => Value.Iterate(c), context);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>Whether any of the values is a whole number in the range.</summary>
    /// <param name="minEval">Evaluates the lowest integer.</param>
    /// <param name="maxEval">Evaluates the highest integer.</param>
    /// <param name="valueEval">Evaluates the values.</param>
    /// <param name="c">The dynamic context.</param>
    /// <exception cref="XPathException">FORG0001 for an untyped value that isn't a number;
    /// XPTY0004 for a value that isn't numeric.</exception>
    public static bool Eval(ItemEvaluator minEval, ItemEvaluator maxEval, PullEvaluator valueEval, IXPathContext c)
    {
        if (minEval is null || maxEval is null || valueEval is null || c is null)
        {
            throw new ArgumentNullException(minEval is null ? nameof(minEval) : maxEval is null ? nameof(maxEval) : valueEval is null ? nameof(valueEval) : nameof(c));
        }
        IntegerValue? minVal = null;
        IntegerValue? maxVal = null;
        StringConverter? toDouble = null;
        using var iter = valueEval(c);
        for (var atom = (AtomicValue?)iter.Next(); atom is not null; atom = (AtomicValue?)iter.Next())
        {
            if (minVal is null)
            {
                minVal = (IntegerValue?)minEval(c);
                if (minVal is null)
                {
                    return false;
                }
                maxVal = (IntegerValue?)maxEval(c);
                if (maxVal is null || maxVal.CompareTo(minVal) < 0) // bug 3666
                {
                    return false;
                }
            }
            NumericValue v;
            if (atom.IsUntypedAtomic)
            {
                toDouble ??= BuiltInAtomicType.Double.GetStringConverter(c.Configuration.ConversionRules);
                var result = toDouble.ConvertString(atom.UnicodeStringValue);
                if (result is ValidationFailure)
                {
                    throw new XPathException("Failed to convert untypedAtomic value {" +
                                             atom.UnicodeStringValue + "}  to xs:integer", "FORG0001");
                }
                v = (DoubleValue)result.AsAtomic();
            }
            else if (atom is NumericValue n)
            {
                v = n;
            }
            else
            {
                throw new XPathException("Cannot compare value of type " + atom.UType + " to xs:integer", "XPTY0004")
                {
                    IsTypeError = true,
                };
            }
            if (v.IsWholeNumber && v.CompareTo(minVal) >= 0 && v.CompareTo(maxVal) <= 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "intRangeTest";

    /// <inheritdoc/>
    public override string ToString() =>
        ExpressionTool.Parenthesize(Value) + " = (" + ExpressionTool.Parenthesize(Min) + " to " +
        ExpressionTool.Parenthesize(Max) + ")";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new IntegerRangeTestElaborator();

    /// <summary>Evaluates the test.</summary>
    public class IntegerRangeTestElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (IntegerRangeTest)Expression;
            var iv1 = expr.Min.MakeElaborator().ElaborateForItem();
            var iv2 = expr.Max.MakeElaborator().ElaborateForItem();
            var iv3 = expr.Value.MakeElaborator().ElaborateForPull();
            return context => Eval(iv1, iv2, iv3, context);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("intRangeTest", this);
        Value.Export(output);
        Min.Export(output);
        Max.Export(output);
        output.EndElement();
    }
}
