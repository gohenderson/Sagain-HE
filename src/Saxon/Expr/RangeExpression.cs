// Ported from net/sf/saxon/expr/RangeExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A range expression: <c>a to b</c>.</summary>
internal class RangeExpression : Expression
{
    private readonly Operand _start;
    private readonly Operand _end;

    /// <summary>Creates the expression.</summary>
    /// <param name="start">The start of the range.</param>
    /// <param name="end">The end of the range.</param>
    public RangeExpression(Expression start, Expression end)
    {
        _start = new Operand(this, start, OperandRole.SingleAtomic);
        _end = new Operand(this, end, OperandRole.SingleAtomic);
        AdoptChildExpression(start);
        AdoptChildExpression(end);
    }

    /// <summary>The start of the range.</summary>
    public Expression StartExpression => _start.ChildExpression;

    /// <summary>The end of the range.</summary>
    public Expression EndExpression => _end.ChildExpression;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _start.TypeCheck(visitor, contextInfo);
        _end.TypeCheck(visitor, contextInfo);
        var backCompat = visitor.StaticContext.IsInBackwardsCompatibleMode;
        var tc = visitor.Configuration.GetTypeChecker(backCompat);
        static RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, "to", 0);
        _start.ChildExpression = tc.StaticTypeCheck(StartExpression, SequenceType.OptionalInteger, Role0, visitor);
        static RoleDiagnostic Role2() => new(RoleDiagnostic.BinaryExpr, "to", 1);
        _end.ChildExpression = tc.StaticTypeCheck(EndExpression, SequenceType.OptionalInteger, Role2, visitor);
        return MakeConstantRange();
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _start.Optimize(visitor, contextInfo);
        _end.Optimize(visitor, contextInfo);
        return MakeConstantRange();
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_start, _end);

    private Expression MakeConstantRange()
    {
        if (StartExpression is Literal startLit && EndExpression is Literal endLit)
        {
            Expression result;
            var v0 = startLit.GroundedValue;
            var v2 = endLit.GroundedValue;
            if (v0.Length == 0 || v2.Length == 0)
            {
                result = Literal.MakeEmptySequence();
            }
            else if (v0 is Int64Value l0 && v2 is Int64Value l2)
            {
                var i0 = l0.ToLong();
                var i2 = l2.ToLong();
                if (i0 > i2)
                {
                    result = Literal.MakeEmptySequence();
                }
                else
                {
                    // Java's Math.abs leaves long.MinValue (an overflowed difference) as it is.
                    var diff = i2 - i0;
                    if ((diff == long.MinValue ? diff : Math.Abs(diff)) > int.MaxValue)
                    {
                        throw new XPathException("Maximum length of sequence in Saxon is " + int.MaxValue, "XPDY0130");
                    }
                    result = Literal.MakeLiteral(new IntegerRange(i0, 1, i2), this);
                }
            }
            else
            {
                var i0 = ((IntegerValue)v0).AsBigInteger();
                var i2 = ((IntegerValue)v2).AsBigInteger();
                // The Java also gives an empty result when the start is zero (SAXON-BUGS.md, 24).
                if (i0.CompareTo(i2) > 0)
                {
                    result = Literal.MakeEmptySequence();
                }
                else if (i0.Equals(i2))
                {
                    result = Literal.MakeLiteral(IntegerValue.MakeIntegerValue(i0), this);
                }
                else
                {
                    return this;
                }
            }
            ExpressionTool.CopyLocationInfo(this, result);
            return result;
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Integer;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Decimal;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new RangeExpression(StartExpression.Copy(rebindings), EndExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override string ExpressionName => "range";

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is RangeExpression b && HasCompatibleStaticContext(other) &&
        StartExpression.Equals(b.StartExpression) && EndExpression.Equals(b.EndExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => StartExpression.GetHashCode() ^ (EndExpression.GetHashCode() << 7);

    /// <inheritdoc/>
    public override string ToString() => StartExpression + " to " + EndExpression;

    /// <inheritdoc/>
    public override string ToShortString() => StartExpression.ToShortString() + " to " + EndExpression.ToShortString();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var av1 = (IntegerValue?)StartExpression.EvaluateItem(context);
        var av3 = (IntegerValue?)EndExpression.EvaluateItem(context);
        return AscendingRangeIterator.MakeRangeIterator(av1, Int64Value.PlusOne, av3);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new RangeElaborator();

    /// <summary>The elaborator for a <see cref="RangeExpression"/>.</summary>
    public class RangeElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (RangeExpression)Expression;
            var iv1 = expr.StartExpression.MakeElaborator().ElaborateForItem();
            var iv3 = expr.EndExpression.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var av1 = (IntegerValue?)iv1(context);
                var av3 = (IntegerValue?)iv3(context);
                return AscendingRangeIterator.MakeRangeIterator(av1, Int64Value.PlusOne, av3);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        // As in the Java, a "by" expression isn't exported.
        output.StartElement("to", this);
        StartExpression.Export(output);
        EndExpression.Export(output);
        output.EndElement();
    }
}
