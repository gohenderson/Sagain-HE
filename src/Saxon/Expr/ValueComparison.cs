// Ported from net/sf/saxon/expr/ValueComparison.java (Saxon-HE 13.1).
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

/// <summary>A value comparison: <c>eq</c>, <c>ne</c>, <c>lt</c>, <c>le</c>, <c>gt</c> or <c>ge</c>.</summary>
/// <remarks>
/// The Java throws
/// <c>IllegalStateException</c> for an unknown default collation; the port throws
/// <see cref="InvalidOperationException"/>.
/// </remarks>
internal sealed class ValueComparison : BinaryExpression, IComparisonExpression, INegatable
{
    private bool _needsRuntimeCheck;

    /// <summary>Creates the comparison.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="p2">The second operand.</param>
    public ValueComparison(Expression p1, OperatorSymbol op, Expression p2)
        : base(p1, op, p2)
    {
    }

    /// <inheritdoc/>
    public override string ExpressionName => "ValueComparison";

    /// <inheritdoc/>
    /// <remarks>Scaffolding, as in the Java: the comparison itself no longer uses a comparer.</remarks>
    public IAtomicComparer AtomicComparer
    {
        get
        {
            var t0 = LhsExpression.ItemType.PrimitiveItemType as BuiltInAtomicType ?? BuiltInAtomicType.AnyAtomic;
            var t1 = RhsExpression.ItemType.PrimitiveItemType as BuiltInAtomicType ?? BuiltInAtomicType.AnyAtomic;
            var version = RetainedStaticContext.PackageData.HostLanguageVersion;
            return GenericAtomicComparer.MakeAtomicComparer(t0, t1, StringCollator, version, Configuration.ConversionContext);
        }
    }

    IAtomicComparer? IComparisonExpression.AtomicComparer => AtomicComparer;

    /// <inheritdoc/>
    public IStringCollator? StringCollator => Configuration.GetCollation(RetainedStaticContext.DefaultCollationName);

    /// <inheritdoc/>
    public OperatorSymbol SingletonOperator => Operator;

    /// <inheritdoc/>
    public bool ConvertsUntypedToOther => false;

    /// <summary>The result if either operand is empty, or null if the result is then empty.</summary>
    public BooleanValue? ResultWhenEmpty { get; set; }

    /// <summary>Whether the operand types must be checked for comparability at run time.</summary>
    public bool NeedsRuntimeComparabilityCheck => _needsRuntimeCheck;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        ResetLocalStaticProperties();
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);
        var config = visitor.Configuration;
        var allow40 = visitor.StaticContext.PackageData.HostLanguageVersion >= 40;
        if (Literal.IsEmptySequence(LhsExpression))
        {
            return ResultWhenEmpty is null ? LhsExpression : Literal.MakeLiteral(ResultWhenEmpty, this);
        }
        if (Literal.IsEmptySequence(RhsExpression))
        {
            return ResultWhenEmpty is null ? RhsExpression : Literal.MakeLiteral(ResultWhenEmpty, this);
        }
        var optionalAtomic = SequenceType.OptionalAtomic;
        var tc = config.GetTypeChecker(false);
        var opName = Operator.ToDisplayString();
        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        LhsExpression = tc.StaticTypeCheck(LhsExpression, optionalAtomic, Role0, visitor);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, optionalAtomic, Role1, visitor);
        var t0 = LhsExpression.ItemType.AtomizedItemType;
        var t1 = RhsExpression.ItemType.AtomizedItemType;
        if (t0.UType.Union(t1.UType).Overlaps(UType.Extension))
        {
            throw new XPathException("Cannot perform comparisons involving external objects")
                .AsTypeError().WithErrorCode("XPTY0004").WithLocation(Location);
        }
        var p0 = (BuiltInAtomicType)t0.PrimitiveItemType;
        if (p0.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            p0 = BuiltInAtomicType.String;
        }
        var p1 = (BuiltInAtomicType)t1.PrimitiveItemType;
        if (p1.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            p1 = BuiltInAtomicType.String;
        }
        // If both types are strings, an untypedAtomic would serve just as well, so remove any
        // forced conversion from untypedAtomic to string
        if (ReferenceEquals(p0, BuiltInAtomicType.String) && ReferenceEquals(p1, BuiltInAtomicType.String))
        {
            if (LhsExpression is CastExpression lhsCast &&
                ReferenceEquals(lhsCast.BaseExpression.ItemType, BuiltInAtomicType.UntypedAtomic))
            {
                LhsExpression = lhsCast.BaseExpression;
            }
            if (RhsExpression is CastExpression rhsCast &&
                ReferenceEquals(rhsCast.BaseExpression.ItemType, BuiltInAtomicType.UntypedAtomic))
            {
                RhsExpression = rhsCast.BaseExpression;
            }
        }
        _needsRuntimeCheck = p0.Equals(BuiltInAtomicType.AnyAtomic) || p1.Equals(BuiltInAtomicType.AnyAtomic);
        if (!_needsRuntimeCheck && !SaxonType.IsPossiblyComparable(p0, p1, OperatorInfo.IsOrderedOperator(Operator), allow40))
        {
            var opt0 = Value.Cardinality.AllowsZero(LhsExpression.Cardinality);
            var opt1 = Value.Cardinality.AllowsZero(RhsExpression.Cardinality);
            if (opt0 || opt1)
            {
                // Such as (xs:integer? eq xs:date?): almost certainly an error, but it works if
                // an operand is empty.
                string? which = null;
                if (opt0)
                {
                    which = "the first operand is";
                }
                if (opt1)
                {
                    which = "the second operand is";
                }
                if (opt0 && opt1)
                {
                    which = "one or both operands are";
                }
                visitor.StaticContext.IssueWarning("Comparison of " + t0 + (opt0 ? "?" : "") + " to " + t1 +
                                                   (opt1 ? "?" : "") + " will fail unless " + which + " empty",
                                                   "SXWN9026", Location);
                _needsRuntimeCheck = true;
            }
            else
            {
                var message = "In {" + ToShortString() + "}: cannot compare " + t0 + " to " + t1;
                throw new XPathException(message).AsTypeError().WithErrorCode("XPTY0004").WithLocation(Location);
            }
        }
        if (!allow40 && !(Operator == OperatorSymbol.FEQ || Operator == OperatorSymbol.FNE))
        {
            MustBeOrdered(t0, p0);
            MustBeOrdered(t1, p1);
        }
        return this;
    }

    private void MustBeOrdered(IPlainType t1, BuiltInAtomicType p1)
    {
        if (!p1.IsOrdered(true))
        {
            throw new XPathException("Type " + t1 + " is not an ordered type")
                .WithErrorCode("XPTY0004")
                .AsTypeError()
                .WithLocation(Location);
        }
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Lhs.Optimize(visitor, contextInfo);
        Rhs.Optimize(visitor, contextInfo);
        return visitor.ObtainOptimizer().OptimizeValueComparison(this, visitor, contextInfo);
    }

    /// <inheritdoc/>
    public bool IsNegatable(TypeHierarchy th) => IsNeverNaN(LhsExpression, th) && IsNeverNaN(RhsExpression, th);

    private static bool IsNeverNaN(Expression exp, TypeHierarchy th) =>
        th.Relationship(exp.ItemType, BuiltInAtomicType.Double) == Affinity.Disjoint &&
        th.Relationship(exp.ItemType, BuiltInAtomicType.Float) == Affinity.Disjoint;

    /// <inheritdoc/>
    public Expression Negate()
    {
        var vc = new ValueComparison(LhsExpression, OperatorInfo.Negate(Operator), RhsExpression)
        {
            ResultWhenEmpty = ResultWhenEmpty is null || ReferenceEquals(ResultWhenEmpty, BooleanValue.False)
                ? BooleanValue.True
                : BooleanValue.False,
            _needsRuntimeCheck = _needsRuntimeCheck,
        };
        ExpressionTool.CopyLocationInfo(this, vc);
        return vc;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is ValueComparison && base.EqualsExpression(other);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode();

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var vc = new ValueComparison(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings))
        {
            ResultWhenEmpty = ResultWhenEmpty,
            _needsRuntimeCheck = _needsRuntimeCheck,
        };
        ExpressionTool.CopyLocationInfo(this, vc);
        return vc;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => MakeElaborator().ElaborateForBoolean()(context);

    /// <summary>Compares two atomic values with a value-comparison operator.</summary>
    /// <param name="v0">The first value.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="v1">The second value.</param>
    /// <param name="comparer">The comparer.</param>
    /// <param name="checkTypes">Whether to check first that the types are comparable.</param>
    /// <exception cref="XPathException">The values can't be compared.</exception>
    public static bool Compare(AtomicValue v0, OperatorSymbol op, AtomicValue v1, IAtomicComparer comparer, bool checkTypes)
    {
        if (v0 is null)
        {
            throw new ArgumentNullException(nameof(v0));
        }
        if (v1 is null)
        {
            throw new ArgumentNullException(nameof(v1));
        }
        if (comparer is null)
        {
            throw new ArgumentNullException(nameof(comparer));
        }
        if (checkTypes &&
            !SaxonType.IsGuaranteedComparable(v0.PrimitiveType, v1.PrimitiveType, OperatorInfo.IsOrderedOperator(op)))
        {
            throw new XPathException("Cannot compare " + SaxonType.DisplayTypeName(v0) + " to " + SaxonType.DisplayTypeName(v1))
                .WithErrorCode("XPTY0004").AsTypeError();
        }
        if (v0.IsNaN || v1.IsNaN)
        {
            return op == OperatorSymbol.FNE;
        }
        try
        {
            return op switch
            {
                OperatorSymbol.FEQ => comparer.ComparesEqual(v0, v1),
                OperatorSymbol.FNE => !comparer.ComparesEqual(v0, v1),
                OperatorSymbol.FGT => comparer.CompareAtomicValues(v0, v1) > 0,
                OperatorSymbol.FLT => comparer.CompareAtomicValues(v0, v1) < 0,
                OperatorSymbol.FGE => comparer.CompareAtomicValues(v0, v1) >= 0,
                OperatorSymbol.FLE => comparer.CompareAtomicValues(v0, v1) <= 0,
                _ => throw new NotSupportedException("Unknown operator " + op),
            };
        }
        catch (ComparisonException err)
        {
            throw err.Reason;
        }
        catch (InvalidCastException)
        {
            throw new XPathException("Cannot compare " + SaxonType.DisplayTypeName(v0) + " to " + SaxonType.DisplayTypeName(v1))
                .WithErrorCode("XPTY0004").AsTypeError();
        }
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        ResultWhenEmpty is not null ? StaticProperty.ExactlyOne : base.ComputeCardinality();

    private IStringCollator DefaultCollation()
    {
        var name = RetainedStaticContext.DefaultCollationName;
        return Configuration.GetCollation(name) ??
               throw new InvalidOperationException("Unknown default collation in static context: " + name);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ValueComparisonElaborator();

    /// <summary>The elaborator for a <see cref="ValueComparison"/>.</summary>
    internal class ValueComparisonElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (ValueComparison)Expression;
            var p0 = expr.LhsExpression.MakeElaborator().ElaborateForItem();
            var p1 = expr.RhsExpression.MakeElaborator().ElaborateForItem();
            var resultWhenEmpty = expr.ResultWhenEmpty;
            var version = expr.RetainedStaticContext.PackageData.HostLanguageVersion;
            var defaultCollation = expr.DefaultCollation();
            var op = expr.Operator;
            var card0 = expr.LhsExpression.Cardinality;
            var card1 = expr.RhsExpression.Cardinality;
            if (card0 == StaticProperty.AllowsZero || card1 == StaticProperty.AllowsZero)
            {
                return _ => resultWhenEmpty;
            }
            var comparer = GenericAtomicComparer.MakeAtomicComparisonFunction(
                OperandType(expr.LhsExpression), OperandType(expr.RhsExpression), defaultCollation, op, true, version);
            var nullable0 = Value.Cardinality.AllowsZero(card0);
            var nullable1 = Value.Cardinality.AllowsZero(card1);
            if (!nullable0 && !nullable1)
            {
                return context => BooleanValue.Get(comparer((AtomicValue)p0(context)!, (AtomicValue)p1(context)!, context));
            }
            return context =>
            {
                var v0 = (AtomicValue?)p0(context);
                if (v0 is null)
                {
                    return resultWhenEmpty; // normally false
                }
                var v1 = (AtomicValue?)p1(context);
                if (v1 is null)
                {
                    return resultWhenEmpty; // normally false
                }
                return BooleanValue.Get(comparer(v0, v1, context));
            };
        }

        private static BuiltInAtomicType OperandType(Expression operand)
        {
            var type = operand.ItemType;
            return type is AnyItemType or ErrorType ? BuiltInAtomicType.AnyAtomic : (BuiltInAtomicType)type.PrimitiveItemType;
        }

        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (ValueComparison)Expression;
            var specVersion = expr.RetainedStaticContext.PackageData.HostLanguageVersion;
            var p0 = expr.LhsExpression.MakeElaborator().ElaborateForItem();
            var p1 = expr.RhsExpression.MakeElaborator().ElaborateForItem();
            var defaultCollation = expr.DefaultCollation();
            var op = expr.Operator;
            var resultWhenEmpty = expr.ResultWhenEmpty is not null && expr.ResultWhenEmpty.BoolValue;
            var card0 = expr.LhsExpression.Cardinality;
            var card1 = expr.RhsExpression.Cardinality;
            if (card0 == StaticProperty.AllowsZero || card1 == StaticProperty.AllowsZero)
            {
                return _ => resultWhenEmpty;
            }
            var t0 = expr.LhsExpression.ItemType.PrimitiveItemType as BuiltInAtomicType ?? BuiltInAtomicType.AnyAtomic;
            var t1 = expr.RhsExpression.ItemType.PrimitiveItemType as BuiltInAtomicType ?? BuiltInAtomicType.AnyAtomic;
            var comparer = GenericAtomicComparer.MakeAtomicComparisonFunction(t0, t1, defaultCollation, op, true, specVersion);
            var nullable0 = Value.Cardinality.AllowsZero(card0);
            var nullable1 = Value.Cardinality.AllowsZero(card1);
            if (!nullable0 && !nullable1)
            {
                return context => comparer((AtomicValue)p0(context)!, (AtomicValue)p1(context)!, context);
            }
            return context =>
            {
                var v0 = (AtomicValue?)p0(context);
                if (v0 is null)
                {
                    return resultWhenEmpty; // normally false
                }
                var v1 = (AtomicValue?)p1(context);
                if (v1 is null)
                {
                    return resultWhenEmpty; // normally false
                }
                return comparer(v0, v1, context);
            };
        }
    }

    /// <inheritdoc/>
    protected override string Tag => "vc";

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output)
    {
        if (ResultWhenEmpty is not null)
        {
            output.EmitAttribute("onEmpty", ResultWhenEmpty.EffectiveBooleanValue() ? "1" : "0");
        }
        if (output.Options.Target == "JS" && output.Options.TargetVersion >= 2)
        {
            // for backwards compatibility, a comp attribute
            output.EmitAttribute("comp", AtomicComparer.Save());
        }
    }
}
