// Ported from net/sf/saxon/expr/compat/GeneralComparison10.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Compat;

/// <summary>
/// A general comparison (<c>=</c>, <c>!=</c>, <c>&lt;</c> and so on) in XPath 1.0
/// compatibility mode: a boolean operand turns the other into its effective boolean value,
/// <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c> and <c>&gt;=</c> compare numbers, and a number on either
/// side makes the comparison numeric.
/// </summary>
/// <remarks>
/// Where neither side can be a boolean and the types make the 1.0 and 2.0 rules agree,
/// <see cref="Optimize"/> rewrites it as a <see cref="GeneralComparison20"/>.
/// </remarks>
internal class GeneralComparison10 : BinaryExpression, ICallable
{
    private bool _atomize0 = true;
    private bool _atomize1 = true;
    private bool _maybeBoolean0 = true;
    private bool _maybeBoolean1 = true;

    /// <summary>Creates the comparison.</summary>
    /// <param name="p0">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.EqualsSymbol"/>.</param>
    /// <param name="p1">The second operand.</param>
    public GeneralComparison10(Expression p0, OperatorSymbol op, Expression p1)
        : base(p0, op, p1)
    {
        SingletonOperator = GeneralComparison.GetCorrespondingSingletonOperator(op);
    }

    /// <summary>The corresponding value-comparison operator.</summary>
    protected OperatorSymbol SingletonOperator { get; }

    /// <summary>The comparer for the atomic values (null until type checking).</summary>
    public IAtomicComparer? AtomicComparer { get; set; }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var env = visitor.StaticContext;
        var version = env.XPathVersion;
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);
        var comp = visitor.Configuration.GetCollation(env.DefaultCollationName) ?? CodepointCollator.Instance;
        var context = env.MakeEarlyEvaluationContext();
        AtomicComparer = new GenericAtomicComparer(comp, version, context);
        if (LhsExpression is Literal && RhsExpression is Literal)
        {
            return Literal.MakeLiteral((IGroundedValue)EvaluateItem(context)!, this);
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
        var config = visitor.Configuration;
        var env = visitor.StaticContext;
        Lhs.Optimize(visitor, contextInfo);
        Rhs.Optimize(visitor, contextInfo);
        LhsExpression = LhsExpression.Unordered(false, false);
        RhsExpression = RhsExpression.Unordered(false, false);
        if (LhsExpression is Literal && RhsExpression is Literal)
        {
            return Literal.MakeLiteral((IGroundedValue)EvaluateItem(env.MakeEarlyEvaluationContext())!, this);
        }
        var th = config.TypeHierarchy;
        var type0 = LhsExpression.ItemType;
        var type1 = RhsExpression.ItemType;
        if (type0.IsPlainType)
        {
            _atomize0 = false;
        }
        if (type1.IsPlainType)
        {
            _atomize1 = false;
        }
        if (th.Relationship(type0, BuiltInAtomicType.Boolean) == Affinity.Disjoint)
        {
            _maybeBoolean0 = false;
        }
        if (th.Relationship(type1, BuiltInAtomicType.Boolean) == Affinity.Disjoint)
        {
            _maybeBoolean1 = false;
        }
        if (!_maybeBoolean0 && !_maybeBoolean1)
        {
            if (type0 is not IAtomicType)
            {
                LhsExpression = Atomizer.MakeAtomizer(LhsExpression, null).Simplify();
                type0 = LhsExpression.ItemType;
            }
            if (type1 is not IAtomicType)
            {
                RhsExpression = Atomizer.MakeAtomizer(RhsExpression, null).Simplify();
                type1 = RhsExpression.ItemType;
            }
            var n0 = th.Relationship(type0, NumericType.Instance);
            var n1 = th.Relationship(type1, NumericType.Instance);
            var maybeNumeric0 = n0 != Affinity.Disjoint;
            var maybeNumeric1 = n1 != Affinity.Disjoint;
            var numeric0 = n0 is Affinity.SubsumedBy or Affinity.SameType;
            var numeric1 = n1 is Affinity.SubsumedBy or Affinity.SameType;
            if (Operator == OperatorSymbol.EqualsSymbol || Operator == OperatorSymbol.NE)
            {
                if ((!maybeNumeric0 && !maybeNumeric1) || (numeric0 && numeric1))
                {
                    return RewriteAs20(visitor, contextInfo, true);
                }
            }
            else if (numeric0 && numeric1)
            {
                // The Java doesn't pass on the comparer here; type checking makes a new one
                return RewriteAs20(visitor, contextInfo, false);
            }
        }
        return this;
    }

    private Expression RewriteAs20(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, bool keepComparer)
    {
        var gc = new GeneralComparison20(LhsExpression, Operator, RhsExpression);
        gc.SetRetainedStaticContext(RetainedStaticContext);
        if (keepComparer)
        {
            gc.AtomicComparer = AtomicComparer;
        }
        var binExp = visitor.ObtainOptimizer().OptimizeGeneralComparison(visitor, gc, false, contextInfo);
        ExpressionTool.CopyLocationInfo(this, binExp);
        return binExp.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(EffectiveBooleanValue(arguments[0].Iterate(), arguments[1].Iterate(), context));
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        EffectiveBooleanValue(LhsExpression.Iterate(context), RhsExpression.Iterate(context), context);

    private bool EffectiveBooleanValue(ISequenceIterator iter0, ISequenceIterator iter1, IXPathContext context)
    {
        var comparer = AtomicComparer!;
        if (_maybeBoolean0)
        {
            var i01 = iter0.Next();
            var i02 = i01 is null ? null : iter0.Next();
            if (i01 is BooleanValue b01 && i02 is null)
            {
                iter0.Dispose();
                var b = ExpressionTool.EffectiveBooleanValue(iter1);
                return Compare(b01, SingletonOperator, BooleanValue.Get(b), comparer, context);
            }
            if (i01 is null && !_maybeBoolean1)
            {
                iter0.Dispose();
                return false;
            }
            if (i02 is not null)
            {
                iter0 = new PrependIterator(i02, iter0);
            }
            if (i01 is not null)
            {
                iter0 = new PrependIterator(i01, iter0);
            }
        }
        if (_maybeBoolean1)
        {
            var i11 = iter1.Next();
            var i12 = i11 is null ? null : iter1.Next();
            if (i11 is BooleanValue b11 && i12 is null)
            {
                iter1.Dispose();
                var b = ExpressionTool.EffectiveBooleanValue(iter0);
                return Compare(BooleanValue.Get(b), SingletonOperator, b11, comparer, context);
            }
            if (i11 is null && !_maybeBoolean0)
            {
                iter1.Dispose();
                return false;
            }
            if (i12 is not null)
            {
                iter1 = new PrependIterator(i12, iter1);
            }
            if (i11 is not null)
            {
                iter1 = new PrependIterator(i11, iter1);
            }
        }
        if (_atomize0)
        {
            iter0 = Atomizer.GetAtomizingIterator(iter0, false);
        }
        if (_atomize1)
        {
            iter1 = Atomizer.GetAtomizingIterator(iter1, false);
        }
        if (iter0 is EmptyIterator || iter1 is EmptyIterator)
        {
            return false;
        }
        if (Operator == OperatorSymbol.LT || Operator == OperatorSymbol.LE ||
            Operator == OperatorSymbol.GT || Operator == OperatorSymbol.GE)
        {
            var config = context.Configuration;
            IItem? Map(IItem item) => Number_1.Convert((AtomicValue)item, config);
            iter0 = new ItemMappingIterator(iter0, Map, true);
            iter1 = new ItemMappingIterator(iter1, Map, true);
        }

        // Read the second sequence once, keeping its items for the later items of the first
        List<AtomicValue>? seq1 = null;
        ISequenceIterator? rest1 = iter1;
        AtomicValue? item0;
        while ((item0 = (AtomicValue?)iter0.Next()) is not null)
        {
            if (rest1 is not null)
            {
                while (true)
                {
                    var item1 = (AtomicValue?)rest1.Next();
                    if (item1 is null)
                    {
                        rest1 = null;
                        if (seq1 is null)
                        {
                            return false;
                        }
                        break;
                    }
                    try
                    {
                        if (Compare(item0, SingletonOperator, item1, comparer, context))
                        {
                            return true;
                        }
                        seq1 ??= new List<AtomicValue>(40);
                        seq1.Add(item1);
                    }
                    catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location).MaybeWithContext(context)))
                    {
                        throw;
                    }
                }
            }
            else
            {
                foreach (var item1 in seq1!)
                {
                    if (Compare(item0, SingletonOperator, item1, comparer, context))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var gc = new GeneralComparison10(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, gc);
        gc.SetRetainedStaticContext(RetainedStaticContext);
        gc.AtomicComparer = AtomicComparer;
        gc._atomize0 = _atomize0;
        gc._atomize1 = _atomize1;
        gc._maybeBoolean0 = _maybeBoolean0;
        gc._maybeBoolean1 = _maybeBoolean1;
        return gc;
    }

    // Compares two atomic values with the XPath 1.0 rules
    private static bool Compare(AtomicValue a0, OperatorSymbol op, AtomicValue a1, IAtomicComparer comparer,
                                IXPathContext context)
    {
        comparer = comparer.ProvideContext(context);
        var config = context.Configuration;
        var rules = config.ConversionRules;
        var t0 = a0.PrimitiveType;
        var t1 = a1.PrimitiveType;
        if (t0.IsPrimitiveNumeric || t1.IsPrimitiveNumeric)
        {
            var v0 = Number_1.Convert(a0, config);
            var v1 = Number_1.Convert(a1, config);
            return ValueComparison.Compare(v0, op, v1, comparer, false);
        }
        if (t0.Equals(BuiltInAtomicType.String) || t1.Equals(BuiltInAtomicType.String) ||
            (t0.Equals(BuiltInAtomicType.UntypedAtomic) && t1.Equals(BuiltInAtomicType.UntypedAtomic)))
        {
            var s0 = new StringValue(a0.UnicodeStringValue);
            var s1 = new StringValue(a1.UnicodeStringValue);
            return ValueComparison.Compare(s0, op, s1, comparer, false);
        }
        if (t0.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            a0 = t1.GetStringConverter(rules).Convert(a0).AsAtomic();
        }
        if (t1.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            a1 = t0.GetStringConverter(rules).Convert(a1).AsAtomic();
        }
        return ValueComparison.Compare(a0, op, a1, comparer, false);
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new GeneralComparison10Elaborator();

    private sealed class GeneralComparison10Elaborator : BooleanElaborator
    {
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (GeneralComparison10)Expression;
            var eval0 = expr.LhsExpression.MakeElaborator().ElaborateForPull();
            var eval1 = expr.RhsExpression.MakeElaborator().ElaborateForPull();
            return context => expr.EffectiveBooleanValue(eval0(context), eval1(context), context);
        }
    }

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output)
    {
        output.EmitAttribute("cardinality", "many-to-many (1.0)");
        output.EmitAttribute("comp", AtomicComparer!.Save());
    }

    /// <inheritdoc/>
    protected override string Tag => "gc10";
}
