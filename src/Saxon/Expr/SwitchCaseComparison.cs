// Ported from net/sf/saxon/expr/SwitchCaseComparison.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// The equality test of an XQuery <c>switch</c> case. Each operand is zero or one atomic values;
/// untyped atomic values are compared as strings; values that can't be compared aren't equal
/// (rather than an error); two empty sequences are equal; and two NaN values are equal. In 4.0
/// the second operand may be a sequence, and the test is true if any of its values match.
/// </summary>
internal sealed class SwitchCaseComparison : BinaryExpression, IComparisonExpression
{
    private SwitchCaseComparer? _comparer;
    private bool _knownToBeComparable;
    private readonly bool _allowMultiple;

    /// <summary>Creates the comparison.</summary>
    /// <param name="p1">The first operand (the switch's operand).</param>
    /// <param name="op">The operator, always <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="p2">The second operand (the case's value).</param>
    /// <param name="allowMultiple">Whether XQuery 4.0's rules apply: the second operand may be a sequence.</param>
    public SwitchCaseComparison(Expression p1, OperatorSymbol op, Expression p2, bool allowMultiple)
        : base(p1, op, p2)
    {
        _allowMultiple = allowMultiple;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var env = visitor.StaticContext;
        var version = env.PackageData.HostLanguageVersion;
        var defaultCollationName = env.DefaultCollationName;
        var config = visitor.Configuration;
        var collation = config.GetCollation(defaultCollationName) ?? CodepointCollator.Instance;
        _comparer = new SwitchCaseComparer(collation, version, config.ConversionContext);

        var oldOp0 = LhsExpression;
        var oldOp1 = RhsExpression;

        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);

        // Neither operand needs to be sorted
        LhsExpression = LhsExpression.Unordered(false, false);
        RhsExpression = RhsExpression.Unordered(false, false);

        var lhsType = SequenceType.OptionalAtomic;
        var rhsType = _allowMultiple ? SequenceType.AtomicSequence : SequenceType.OptionalAtomic;
        var tc = config.GetTypeChecker(false);

        LhsExpression = tc.StaticTypeCheck(LhsExpression, lhsType, () => new RoleDiagnostic(RoleDiagnostic.BinaryExpr, "eq", 0), visitor);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, rhsType, () => new RoleDiagnostic(RoleDiagnostic.BinaryExpr, "eq", 1), visitor);

        if (!ReferenceEquals(LhsExpression, oldOp0))
        {
            AdoptChildExpression(LhsExpression);
        }
        if (!ReferenceEquals(RhsExpression, oldOp1))
        {
            AdoptChildExpression(RhsExpression);
        }

        var t0 = LhsExpression.ItemType; // always an atomic type or empty-sequence()
        var t1 = RhsExpression.ItemType; // always an atomic type or empty-sequence()
        if (t0 is ErrorType)
        {
            t0 = BuiltInAtomicType.AnyAtomic;
        }
        if (t1 is ErrorType)
        {
            t1 = BuiltInAtomicType.AnyAtomic;
        }

        if (t0.UType.Union(t1.UType).Overlaps(UType.Extension))
        {
            throw new XPathException("Cannot perform comparisons involving external objects")
                .AsTypeError().WithErrorCode("XPTY0004").WithLocation(Location);
        }

        var pt0 = (BuiltInAtomicType)t0.PrimitiveItemType;
        var pt1 = (BuiltInAtomicType)t1.PrimitiveItemType;

        if (t0.Equals(BuiltInAtomicType.AnyAtomic) || t0.Equals(BuiltInAtomicType.UntypedAtomic) ||
            t1.Equals(BuiltInAtomicType.AnyAtomic) || t1.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            // then no static type checking is possible
        }
        else if (SaxonType.IsGuaranteedComparable(pt0, pt1, false))
        {
            _knownToBeComparable = true;
        }
        else if (!SaxonType.IsPossiblyComparable(pt0, pt1, false, version >= 40))
        {
            // Not an error in a switch expression, but the branch will never be chosen
            env.IssueWarning("Cannot compare " + t0 + " to " + t1, "SXWN9025", Location);
        }

        try
        {
            if (LhsExpression is Literal && RhsExpression is Literal)
            {
                var v = EvaluateItem(env.MakeEarlyEvaluationContext())!.Materialize();
                return Literal.MakeLiteral(v, this);
            }
        }
        catch (XPathException)
        {
            // if early evaluation fails, suppress the error: the value might not be needed at run time
        }
        return this;
    }

    /// <inheritdoc/>
    public IAtomicComparer? AtomicComparer => _comparer;

    /// <inheritdoc/>
    public IStringCollator? StringCollator => _comparer?.Collator;

    /// <inheritdoc/>
    public OperatorSymbol SingletonOperator => Operator;

    /// <inheritdoc/>
    public bool ConvertsUntypedToOther => false;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <summary>Whether the operands' types are known to be comparable.</summary>
    public bool IsKnownToBeComparable => _knownToBeComparable;

    /// <summary>The comparer, once the expression has been type-checked.</summary>
    public IAtomicComparer? Comparer => _comparer;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var sc = new SwitchCaseComparison(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings), _allowMultiple);
        ExpressionTool.CopyLocationInfo(this, sc);
        sc._comparer = _comparer;
        sc._knownToBeComparable = _knownToBeComparable;
        return sc;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => MakeElaborator().ElaborateForBoolean()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "equivalent";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new EquivalenceComparisonElaborator();

    private sealed class EquivalenceComparisonElaborator : BooleanElaborator
    {
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (SwitchCaseComparison)Expression;
            var eval0 = expr.LhsExpression.MakeElaborator().ElaborateForItem();
            if (expr._allowMultiple)
            {
                // The switch expression is generalized in 4.0
                var eval1 = expr.RhsExpression.MakeElaborator().ElaborateForPull();
                return context =>
                {
                    var v0 = (AtomicValue?)eval0(context);
                    var iter1 = eval1(context);
                    var comp2 = expr._comparer!.ProvideContext(context);
                    if (v0 is null)
                    {
                        var empty = iter1.Next() is null;
                        iter1.Dispose();
                        return empty;
                    }
                    AtomicValue? v1;
                    while ((v1 = (AtomicValue?)iter1.Next()) is not null)
                    {
                        if ((expr._knownToBeComparable ||
                             SaxonType.IsGuaranteedComparable(v0.PrimitiveType, v1.PrimitiveType, false))
                            && comp2.ComparesEqual(v0, v1))
                        {
                            iter1.Dispose();
                            return true;
                        }
                    }
                    return false;
                };
            }
            else
            {
                var eval1 = expr.RhsExpression.MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var v0 = (AtomicValue?)eval0(context);
                    var v1 = (AtomicValue?)eval1(context);
                    if (v0 is null || v1 is null)
                    {
                        return ReferenceEquals(v0, v1);
                    }
                    var comp2 = expr._comparer!.ProvideContext(context);
                    return (expr._knownToBeComparable ||
                            SaxonType.IsGuaranteedComparable(v0.PrimitiveType, v1.PrimitiveType, false))
                           && comp2.ComparesEqual(v0, v1);
                };
            }
        }
    }

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output) => output.EmitAttribute("cardinality", "singleton");
}
