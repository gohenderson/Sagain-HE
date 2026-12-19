// Ported from net/sf/saxon/expr/GeneralComparison.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A general comparison: <c>=</c>, <c>!=</c>, <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c> or
/// <c>&gt;=</c>, which compares every pair of items from two sequences.
/// </summary>
/// <remarks>
/// <see cref="Optimize"/> works out the comparison cardinality (and inverts a one-to-many
/// comparison), rewrites <c>X = (M to N)</c> as an <see cref="IntegerRangeTest"/>, and
/// <c>X &lt; Y</c> as <c>min(X) lt max(Y)</c> where one side is numeric. Export and streaming
/// aren't ported.
/// </remarks>
internal abstract class GeneralComparison : BinaryExpression, IComparisonExpression
{
    /// <summary>How many items each side of the comparison can have.</summary>
    public enum ComparisonCardinality
    {
        /// <summary>A single item on each side.</summary>
        OneToOne,

        /// <summary>A sequence on the left, a single item on the right.</summary>
        ManyToOne,

        /// <summary>A sequence on each side.</summary>
        ManyToMany,
    }

    private bool _doneWarnings;

    /// <summary>Creates the comparison.</summary>
    /// <param name="p0">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.EqualsSymbol"/>.</param>
    /// <param name="p1">The second operand.</param>
    protected GeneralComparison(Expression p0, OperatorSymbol op, Expression p1)
        : base(p0, op, p1)
    {
        SingletonOperator = GetCorrespondingSingletonOperator(op);
    }

    /// <summary>The corresponding value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/> for <c>=</c>.</summary>
    public OperatorSymbol SingletonOperator { get; protected set; }

    /// <summary>The comparer for the atomic values (null until type checking).</summary>
    public IAtomicComparer? AtomicComparer { get; set; }

    /// <summary>Whether the values' types must be checked for comparability at run time.</summary>
    public bool NeedsRuntimeCheck { get; set; } = true;

    /// <summary>How many items each side can have (Java <c>getComparisonCardinality</c>).</summary>
    public ComparisonCardinality CardinalityKind { get; set; } = ComparisonCardinality.ManyToMany;

    /// <inheritdoc/>
    public override string ExpressionName => "GeneralComparison";

    /// <summary>The namespace resolver, for converting untyped values to QNames.</summary>
    public INamespaceResolver NamespaceResolver => RetainedStaticContext;

    /// <inheritdoc/>
    public IStringCollator? StringCollator => AtomicComparer?.Collator;

    /// <inheritdoc/>
    public bool ConvertsUntypedToOther => true;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var version = visitor.StaticContext.PackageData.HostLanguageVersion;
        var oldOp0 = LhsExpression;
        var oldOp1 = RhsExpression;
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);

        // If either operand is statically empty, return false
        if (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression))
        {
            return Literal.MakeLiteral(BooleanValue.False, this);
        }

        // Neither operand needs to be sorted
        LhsExpression = LhsExpression.Unordered(false, false);
        RhsExpression = RhsExpression.Unordered(false, false);

        var atomicType = SequenceType.AtomicSequence;
        var tc = config.GetTypeChecker(false);
        var opName = Operator.ToDisplayString();
        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        LhsExpression = tc.StaticTypeCheck(LhsExpression, atomicType, Role0, visitor);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, atomicType, Role1, visitor);

        if (LhsExpression != oldOp0)
        {
            AdoptChildExpression(LhsExpression);
        }
        if (RhsExpression != oldOp1)
        {
            AdoptChildExpression(RhsExpression);
        }

        var t0 = LhsExpression.ItemType; // always an atomic type, a union type or xs:error
        var t1 = RhsExpression.ItemType;
        if (t0.UType.Union(t1.UType).Overlaps(UType.Extension))
        {
            throw new XPathException("Cannot perform comparisons involving external objects")
                .AsTypeError().WithErrorCode("XPTY0004").WithLocation(Location);
        }

        var c0 = LhsExpression.Cardinality;
        var c1 = RhsExpression.Cardinality;
        if (c0 == StaticProperty.Empty || c1 == StaticProperty.Empty)
        {
            return Literal.MakeLiteral(BooleanValue.False, this);
        }

        // If one operand raises an error we could return false, but that's unfriendly.
        if (t0 is ErrorType)
        {
            return LhsExpression;
        }
        if (t1 is ErrorType)
        {
            return RhsExpression;
        }

        var pt0 = (BuiltInAtomicType)t0.PrimitiveItemType;
        var pt1 = (BuiltInAtomicType)t1.PrimitiveItemType;
        if (!(pt0.Equals(BuiltInAtomicType.AnyAtomic) || pt0.Equals(BuiltInAtomicType.UntypedAtomic) ||
              pt1.Equals(BuiltInAtomicType.AnyAtomic) || pt1.Equals(BuiltInAtomicType.UntypedAtomic)) &&
            !SaxonType.IsPossiblyComparable(pt0, pt1, OperatorInfo.IsOrderedOperator(SingletonOperator), version >= 40))
        {
            var message = "In {" + ToShortString() + "}: cannot compare " + t0 + " to " + t1;
            if (Value.Cardinality.AllowsZero(c0) || Value.Cardinality.AllowsZero(c1))
            {
                if (!_doneWarnings)
                {
                    // avoid duplicate warnings
                    _doneWarnings = true;
                    var which = "one";
                    if (Value.Cardinality.AllowsZero(c0) && !Value.Cardinality.AllowsZero(c1))
                    {
                        which = "the first";
                    }
                    else if (Value.Cardinality.AllowsZero(c1) && !Value.Cardinality.AllowsZero(c0))
                    {
                        which = "the second";
                    }
                    visitor.StaticContext.IssueWarning(
                        message + ". The comparison can succeed only if " + which +
                        " operand is empty, and in that case will always be false", "SXWN9025", Location);
                }
            }
            else
            {
                throw new XPathException(message).WithErrorCode("XPTY0004").AsTypeError().WithLocation(Location);
            }
        }

        NeedsRuntimeCheck = !SaxonType.IsGuaranteedGenerallyComparable(pt0, pt1, OperatorInfo.IsOrderedOperator(SingletonOperator));

        if (!Value.Cardinality.AllowsMany(c0) && !Value.Cardinality.AllowsMany(c1) &&
            !pt0.Equals(BuiltInAtomicType.AnyAtomic) && !pt1.Equals(BuiltInAtomicType.AnyAtomic))
        {
            // Use a value comparison if both arguments are singletons, and if the comparison
            // operator to be used can be determined.
            var e0 = LhsExpression;
            var e1 = RhsExpression;
            if (t0.Equals(BuiltInAtomicType.UntypedAtomic))
            {
                if (t1.Equals(BuiltInAtomicType.UntypedAtomic))
                {
                    e0 = new CastExpression(LhsExpression, BuiltInAtomicType.String, Value.Cardinality.AllowsZero(c0));
                    AdoptChildExpression(e0);
                    e1 = new CastExpression(RhsExpression, BuiltInAtomicType.String, Value.Cardinality.AllowsZero(c1));
                    AdoptChildExpression(e1);
                }
                else if (NumericType.IsNumericType(t1))
                {
                    AtomicComparer = new UntypedNumericComparer();
                    return this;
                }
                else
                {
                    e0 = new CastExpression(LhsExpression, pt1, Value.Cardinality.AllowsZero(c0));
                    AdoptChildExpression(e0);
                }
            }
            else if (t1.Equals(BuiltInAtomicType.UntypedAtomic))
            {
                if (NumericType.IsNumericType(t0))
                {
                    AtomicComparer = new UntypedNumericComparer();
                    return this;
                }
                e1 = new CastExpression(RhsExpression, pt0, Value.Cardinality.AllowsZero(c1));
                AdoptChildExpression(e1);
            }
            var vc = new ValueComparison(e0, SingletonOperator, e1) { ResultWhenEmpty = BooleanValue.False };
            ExpressionTool.CopyLocationInfo(this, vc);
            return vc.TypeCheck(visitor, contextInfo);
        }

        var env = visitor.StaticContext;
        var defaultCollationName = RetainedStaticContext.DefaultCollationName;
        var collation = config.GetCollation(defaultCollationName) ?? CodepointCollator.Instance;
        AtomicComparer = GenericAtomicComparer.MakeAtomicComparer(pt0, pt1, collation, version, config.ConversionContext);

        // evaluate the expression now if both arguments are constant
        if (LhsExpression is Literal && RhsExpression is Literal)
        {
            return Literal.MakeLiteral(EvaluateItem(env.MakeEarlyEvaluationContext())!.Materialize(), this);
        }
        return this;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies
    {
        get
        {
            // Depends on the static namespace context if one operand might deliver untypedAtomic
            // and the other might deliver a QName
            var th = Configuration.TypeHierarchy;
            return MayInvolveCastToQName(th, LhsExpression, RhsExpression) ||
                   MayInvolveCastToQName(th, RhsExpression, LhsExpression)
                ? StaticProperty.DependsOnStaticContext
                : 0;
        }
    }

    private static bool MayInvolveCastToQName(TypeHierarchy th, Expression e1, Expression e2)
    {
        var s1 = e1.ItemType.AtomizedItemType;
        return (ReferenceEquals(s1, BuiltInAtomicType.AnyAtomic) || s1.IsNamespaceSensitive) &&
               th.Relationship(e2.ItemType.AtomizedItemType, BuiltInAtomicType.UntypedAtomic) != Affinity.Disjoint &&
               (e2.SpecialProperties & StaticProperty.NotUntypedAtomic) == 0;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is GeneralComparison gc && base.EqualsExpression(other) && Equals(AtomicComparer, gc.AtomicComparer);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode();

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var env = visitor.StaticContext;
        Lhs.Optimize(visitor, contextInfo);
        Rhs.Optimize(visitor, contextInfo);

        // If either operand is statically empty, return false
        if (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression))
        {
            return Literal.MakeLiteral(BooleanValue.False, this);
        }

        // Neither operand needs to be sorted
        LhsExpression = LhsExpression.Unordered(false, false);
        RhsExpression = RhsExpression.Unordered(false, false);

        if (LhsExpression is Literal && RhsExpression is Literal)
        {
            return Literal.MakeLiteral(EvaluateItem(env.MakeEarlyEvaluationContext())!.Materialize(), this);
        }

        var t0 = LhsExpression.ItemType;
        var t1 = RhsExpression.ItemType;
        var many0 = Value.Cardinality.AllowsMany(LhsExpression.Cardinality);
        var many1 = Value.Cardinality.AllowsMany(RhsExpression.Cardinality);
        if (many0)
        {
            CardinalityKind = many1 ? ComparisonCardinality.ManyToMany : ComparisonCardinality.ManyToOne;
        }
        else if (many1)
        {
            var mc = GetInverseComparison();
            mc.CardinalityKind = ComparisonCardinality.ManyToOne;
            ExpressionTool.CopyLocationInfo(this, mc);
            mc.AtomicComparer = AtomicComparer;
            mc.NeedsRuntimeCheck = NeedsRuntimeCheck;
            return mc.Optimize(visitor, contextInfo);
        }
        else
        {
            CardinalityKind = ComparisonCardinality.OneToOne;
        }

        // look for (N to M = I)
        if (Operator == OperatorSymbol.EqualsSymbol)
        {
            // First a variable range...
            if (LhsExpression is RangeExpression lr)
            {
                var ir = new IntegerRangeTest(RhsExpression, lr.StartExpression, lr.EndExpression);
                ExpressionTool.CopyLocationInfo(this, ir);
                return ir;
            }
            if (RhsExpression is RangeExpression rr)
            {
                var ir = new IntegerRangeTest(LhsExpression, rr.StartExpression, rr.EndExpression);
                ExpressionTool.CopyLocationInfo(this, ir);
                return ir;
            }

            // Now a fixed range...
            if (LhsExpression is Literal { GroundedValue: IntegerRange { Step: 1 } range0 })
            {
                var ir = new IntegerRangeTest(RhsExpression,
                    Literal.MakeLiteral(Int64Value.MakeIntegerValue(range0.Start), this),
                    Literal.MakeLiteral(Int64Value.MakeIntegerValue(range0.End), this));
                ExpressionTool.CopyLocationInfo(this, ir);
                return ir;
            }
            if (RhsExpression is Literal { GroundedValue: IntegerRange { Step: 1 } range1 })
            {
                var ir = new IntegerRangeTest(LhsExpression,
                    Literal.MakeLiteral(Int64Value.MakeIntegerValue(range1.Start), this),
                    Literal.MakeLiteral(Int64Value.MakeIntegerValue(range1.End), this));
                ExpressionTool.CopyLocationInfo(this, ir);
                return ir;
            }
        }

        // If the operator is gt, ge, lt or le, replace X < Y by min(X) < max(Y). Only where at
        // least one side is known to be numeric: if both could hold untyped atomic values, the
        // kind of comparison isn't known in advance ((1, U1) < ("fred", U2) compares strings and
        // numbers). Generally for a many-to-many comparison, since it prevents an early exit
        // from a many-to-one comparison; but for many-to-one too if the "many" side can be
        // lifted up the expression tree, or is a range.
        if (Operator != OperatorSymbol.EqualsSymbol &&
            Operator != OperatorSymbol.NE &&
            (CardinalityKind == ComparisonCardinality.ManyToMany ||
             CardinalityKind == ComparisonCardinality.ManyToOne && (ManyOperandIsLiftable() || ManyOperandIsRangeExpression())) &&
            (NumericType.IsNumericType(t0) || NumericType.IsNumericType(t1)))
        {
            var vc = Operator switch
            {
                OperatorSymbol.LT or OperatorSymbol.LE => new ValueComparison(
                    MakeMinOrMax(visitor, contextInfo, LhsExpression, "min"),
                    SingletonOperator,
                    MakeMinOrMax(visitor, contextInfo, RhsExpression, "max")),
                OperatorSymbol.GT or OperatorSymbol.GE => new ValueComparison(
                    MakeMinOrMax(visitor, contextInfo, LhsExpression, "max"),
                    SingletonOperator,
                    MakeMinOrMax(visitor, contextInfo, RhsExpression, "min")),
                _ => throw new InvalidOperationException("Unknown operator " + Operator),
            };
            vc.ResultWhenEmpty = BooleanValue.False;
            ExpressionTool.CopyLocationInfo(this, vc);
            vc.SetRetainedStaticContext(RetainedStaticContext);
            return vc.TypeCheck(visitor, contextInfo);
        }

        // evaluate the expression now if both arguments are constant
        if (LhsExpression is Literal && RhsExpression is Literal)
        {
            return Literal.MakeLiteral(EvaluateItem(env.MakeEarlyEvaluationContext())!, this);
        }

        // Finally, Saxon-EE's optimizer would use its own algorithm
        return visitor.ObtainOptimizer().OptimizeGeneralComparison(visitor, this, false, contextInfo);
    }

    private static Expression MakeMinOrMax(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, Expression exp, string function)
    {
        if (Value.Cardinality.AllowsMany(exp.Cardinality))
        {
            var fn = SystemFunction.MakeFunction(function, exp.RetainedStaticContext!, 1);
            ((Minimax)fn).IgnoreNaN = true;
            return fn.MakeOptimizedFunctionCall(visitor, contextInfo, exp) ?? fn.MakeFunctionCall(exp);
        }
        return exp;
    }

    private bool ManyOperandIsLiftable()
    {
        if (ParentExpression is IContextSwitchingExpression cse && ReferenceEquals(cse.ActionExpression, this))
        {
            foreach (var o in Operands())
            {
                if (Value.Cardinality.AllowsMany(o.ChildExpression.Cardinality) && ExpressionTool.DependsOnFocus(o.ChildExpression))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    private bool ManyOperandIsRangeExpression()
    {
        foreach (var o in Operands())
        {
            var e = o.ChildExpression;
            if (Value.Cardinality.AllowsMany(e.Cardinality))
            {
                return e is RangeExpression || e is Literal { GroundedValue: IntegerRange };
            }
        }
        return false; // shouldn't reach here
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) =>
        BooleanValue.Get(MakeElaborator().ElaborateForBoolean()(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => MakeElaborator().ElaborateForBoolean()(context);

    /// <summary>Compares two atomic values by the rules of general comparisons.</summary>
    /// <param name="a0">The first value.</param>
    /// <param name="op">The value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="a1">The second value.</param>
    /// <param name="comparer">The comparer.</param>
    /// <param name="checkTypes">Whether to check that the types are comparable.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="staticContext">The static context, for namespaces.</param>
    /// <exception cref="XPathException">The values can't be compared.</exception>
    public static bool Compare(AtomicValue a0, OperatorSymbol op, AtomicValue a1, IAtomicComparer comparer,
                               bool checkTypes, IXPathContext context, RetainedStaticContext staticContext)
    {
        if (a0 is null)
        {
            throw new ArgumentNullException(nameof(a0));
        }
        if (a1 is null)
        {
            throw new ArgumentNullException(nameof(a1));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (staticContext is null)
        {
            throw new ArgumentNullException(nameof(staticContext));
        }
        var specVersion = staticContext.PackageData.HostLanguageVersion;
        var u0 = a0.IsUntypedAtomic;
        var u1 = a1.IsUntypedAtomic;
        if (u0 != u1)
        {
            // one value untyped, the other not
            var rules = context.Configuration.ConversionRules;
            if (u0)
            {
                if (a1 is NumericValue n1)
                {
                    return UntypedNumericComparer.QuickCompare((StringValue)a0, n1, op, rules, specVersion);
                }
                if (a1 is not StringValue)
                {
                    a0 = ConvertUntyped(a0, a1, rules, staticContext);
                }
            }
            else
            {
                if (a0 is NumericValue n0)
                {
                    return UntypedNumericComparer.QuickCompare((StringValue)a1, n0, OperatorInfo.Inverse(op), rules, specVersion);
                }
                if (a0 is not StringValue)
                {
                    a1 = ConvertUntyped(a1, a0, rules, staticContext);
                }
            }
            checkTypes = false; // No further checking needed if conversion succeeded
        }
        return ValueComparison.Compare(a0, op, a1, comparer, checkTypes);
    }

    // Converts an untyped value to the primitive type of the other value.
    private static AtomicValue ConvertUntyped(AtomicValue untyped, AtomicValue other, ConversionRules rules,
                                              RetainedStaticContext staticContext)
    {
        var prim = other.PrimitiveType;
        var sc = prim.GetStringConverter(rules);
        if (other is QualifiedNameValue)
        {
            sc = (StringConverter)sc.SetNamespaceResolver(staticContext);
        }
        return sc.ConvertString(untyped.UnicodeStringValue).AsAtomic();
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <summary>The value-comparison operator corresponding to a general-comparison operator.</summary>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.EqualsSymbol"/>.</param>
    public static OperatorSymbol GetCorrespondingSingletonOperator(OperatorSymbol op) => op switch
    {
        OperatorSymbol.EqualsSymbol => OperatorSymbol.FEQ,
        OperatorSymbol.GE => OperatorSymbol.FGE,
        OperatorSymbol.NE => OperatorSymbol.FNE,
        OperatorSymbol.LT => OperatorSymbol.FLT,
        OperatorSymbol.GT => OperatorSymbol.FGT,
        OperatorSymbol.LE => OperatorSymbol.FLE,
        _ => op,
    };

    /// <summary>The same comparison with the operands swapped and the operator inverted.</summary>
    protected virtual GeneralComparison GetInverseComparison()
    {
        var gc2 = new GeneralComparison20(RhsExpression, OperatorInfo.Inverse(Operator), LhsExpression);
        gc2.SetRetainedStaticContext(RetainedStaticContext);
        return gc2;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new GeneralComparisonElaborator();

    /// <summary>The elaborator for a <see cref="GeneralComparison"/>.</summary>
    internal class GeneralComparisonElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var exp = (GeneralComparison)Expression;
            var needsRunTimeCheck = exp.NeedsRuntimeCheck;
            var comparer = exp.AtomicComparer!;
            var staticContext = exp.RetainedStaticContext;
            var singletonOperator = exp.SingletonOperator;
            switch (exp.CardinalityKind)
            {
                case ComparisonCardinality.OneToOne:
                    {
                        var p0 = exp.LhsExpression.MakeElaborator().ElaborateForItem();
                        var p1 = exp.RhsExpression.MakeElaborator().ElaborateForItem();
                        return context =>
                        {
                            var av0 = (AtomicValue?)p0(context);
                            if (av0 is null)
                            {
                                return false;
                            }
                            var av1 = (AtomicValue?)p1(context);
                            if (av1 is null)
                            {
                                return false;
                            }
                            return Compare(av0, singletonOperator, av1, comparer.ProvideContext(context),
                                           needsRunTimeCheck, context, staticContext);
                        };
                    }
                case ComparisonCardinality.ManyToOne:
                    {
                        var p0 = exp.LhsExpression.MakeElaborator().ElaborateForPull();
                        var p1 = exp.RhsExpression.MakeElaborator().ElaborateForItem();
                        return context => EvaluateManyToOne(p0(context), (AtomicValue?)p1(context), singletonOperator,
                                                            comparer, needsRunTimeCheck, staticContext, exp.Location, context);
                    }
                case ComparisonCardinality.ManyToMany:
                    {
                        var p0 = exp.LhsExpression.MakeElaborator().ElaborateForPull();
                        var p1 = exp.RhsExpression.MakeElaborator().ElaborateForPull();
                        return context => EvaluateManyToMany(p0(context), p1(context), singletonOperator,
                                                             comparer, needsRunTimeCheck, staticContext, exp.Location, context);
                    }
                default:
                    throw new NotSupportedException();
            }
        }

        /// <summary>Compares each item of a sequence with one value, stopping at the first match.</summary>
        /// <param name="iter0">The sequence.</param>
        /// <param name="value1">The value, or null if empty.</param>
        /// <param name="singletonOperator">The value-comparison operator.</param>
        /// <param name="comparer">The comparer.</param>
        /// <param name="runTimeCheckNeeded">Whether to check that the types are comparable.</param>
        /// <param name="staticContext">The static context.</param>
        /// <param name="loc">The location, for errors.</param>
        /// <param name="context">The dynamic context.</param>
        /// <exception cref="XPathException">Values can't be compared.</exception>
        public static bool EvaluateManyToOne(ISequenceIterator iter0, AtomicValue? value1, OperatorSymbol singletonOperator,
                                             IAtomicComparer comparer, bool runTimeCheckNeeded,
                                             RetainedStaticContext staticContext, ILocation? loc, IXPathContext context)
        {
            if (iter0 is null)
            {
                throw new ArgumentNullException(nameof(iter0));
            }
            if (comparer is null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }
            try
            {
                if (value1 is null || (value1.IsNaN && singletonOperator != OperatorSymbol.FNE))
                {
                    iter0.Dispose();
                    return false;
                }
                if (iter0 is RangeIterator ri)
                {
                    if (value1.IsUntypedAtomic)
                    {
                        value1 = StringConverter.StringToInteger.Instance.ConvertString(value1.UnicodeStringValue).AsAtomic();
                    }
                    var n1 = (NumericValue)value1;
                    return singletonOperator switch
                    {
                        OperatorSymbol.FEQ => ri.ContainsEq(n1),
                        OperatorSymbol.FNE => ri.First.CompareTo(ri.Last) != 0 || ri.First.CompareTo(n1) != 0,
                        OperatorSymbol.FLE => ri.Min.CompareTo(n1) <= 0,
                        OperatorSymbol.FLT => ri.Min.CompareTo(n1) < 0,
                        OperatorSymbol.FGE => ri.Max.CompareTo(n1) >= 0,
                        OperatorSymbol.FGT => ri.Max.CompareTo(n1) > 0,
                        _ => throw new InvalidOperationException("Unexpected operator " + singletonOperator),
                    };
                }
                var boundComparer = comparer.ProvideContext(context);
                AtomicValue? item0;
                while ((item0 = (AtomicValue?)iter0.Next()) is not null)
                {
                    if (Compare(item0, singletonOperator, value1, boundComparer, runTimeCheckNeeded, context, staticContext))
                    {
                        iter0.Dispose();
                        return true;
                    }
                }
                return false;
            }
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc).MaybeWithContext(context)))
            {
                throw;
            }
        }

        /// <summary>Compares the items of two sequences, reading them alternately, stopping at the first match.</summary>
        /// <param name="iter0">The first sequence.</param>
        /// <param name="iter1">The second sequence.</param>
        /// <param name="singletonOperator">The value-comparison operator.</param>
        /// <param name="comparer">The comparer.</param>
        /// <param name="runTimeCheckNeeded">Whether to check that the types are comparable.</param>
        /// <param name="staticContext">The static context.</param>
        /// <param name="loc">The location, for errors.</param>
        /// <param name="context">The dynamic context.</param>
        /// <exception cref="XPathException">Values can't be compared.</exception>
        public static bool EvaluateManyToMany(ISequenceIterator iter0, ISequenceIterator iter1, OperatorSymbol singletonOperator,
                                              IAtomicComparer comparer, bool runTimeCheckNeeded,
                                              RetainedStaticContext staticContext, ILocation? loc, IXPathContext context)
        {
            if (iter0 is null)
            {
                throw new ArgumentNullException(nameof(iter0));
            }
            if (iter1 is null)
            {
                throw new ArgumentNullException(nameof(iter1));
            }
            if (comparer is null)
            {
                throw new ArgumentNullException(nameof(comparer));
            }
            try
            {
                var exhausted0 = false;
                var exhausted1 = false;
                var value0 = new List<AtomicValue>();
                var value1 = new List<AtomicValue>();
                var boundComparer = comparer.ProvideContext(context);
                // Read items from the two sequences alternately, comparing each with all the items
                // already read from the other sequence. At worst that's N*M comparisons, holding
                // max(N,M)*2 items; often N or M is 1, so neither list holds more than one item.
                while (true)
                {
                    if (!exhausted0)
                    {
                        var item0 = (AtomicValue?)iter0.Next();
                        if (item0 is null)
                        {
                            if (exhausted1)
                            {
                                return false;
                            }
                            exhausted0 = true;
                        }
                        else
                        {
                            foreach (var item1 in value1)
                            {
                                if (Compare(item0, singletonOperator, item1, boundComparer, runTimeCheckNeeded, context, staticContext))
                                {
                                    iter0.Dispose();
                                    iter1.Dispose();
                                    return true;
                                }
                            }
                            if (!exhausted1)
                            {
                                value0.Add(item0);
                            }
                        }
                    }
                    if (!exhausted1)
                    {
                        var item1 = (AtomicValue?)iter1.Next();
                        if (item1 is null)
                        {
                            if (exhausted0)
                            {
                                return false;
                            }
                            exhausted1 = true;
                        }
                        else
                        {
                            foreach (var item0 in value0)
                            {
                                if (Compare(item0, singletonOperator, item1, boundComparer, runTimeCheckNeeded, context, staticContext))
                                {
                                    iter0.Dispose();
                                    iter1.Dispose();
                                    return true;
                                }
                            }
                            if (!exhausted0)
                            {
                                value1.Add(item1);
                            }
                        }
                    }
                }
            }
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc).MaybeWithContext(context)))
            {
                throw;
            }
        }
    }

    /// <inheritdoc/>
    protected override string Tag => "gc";

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output)
    {
        var cc = CardinalityKind switch
        {
            ComparisonCardinality.OneToOne => "1:1",
            ComparisonCardinality.ManyToOne => "N:1",
            ComparisonCardinality.ManyToMany => "M:N",
            _ => "",
        };
        output.EmitAttribute("card", cc);
        output.EmitAttribute("comp", AtomicComparer!.Save());
    }
}
