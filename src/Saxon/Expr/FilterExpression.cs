// Ported from net/sf/saxon/expr/FilterExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// A filter expression <c>E[P]</c>: the items of <c>E</c> for which the predicate <c>P</c>,
/// evaluated with each item as the context, is true or equals the item's position.
/// </summary>
/// <remarks>
/// <para>In part. <see cref="Optimize"/> keeps the rewrites that don't need the optimizer:
/// removing a predicate that is always true or false, and recomputing what is known about the
/// predicate. The optimizer's rewrites (indexes, <c>[last()]</c>, subscripts and
/// <c>subsequence()</c> for positional predicates, splitting <c>and</c> predicates, reordering
/// predicates, early evaluation) come with the optimizer and the functions they call.
/// <c>[last()]</c> (<c>IsLastExpression</c>) and <c>[. instance of T]</c>'s item type
/// (<c>InstanceOfExpression</c>) come with those expressions. <c>toPattern</c>, export and
/// streaming aren't ported.</para>
/// <para>The Java's <see cref="Cost"/> takes the larger of the cost and
/// <see cref="Expression.MaxCost"/>; the port takes the smaller (SAXON-BUGS.md, 23).</para>
/// </remarks>
public sealed class FilterExpression : BinaryExpression, IContextSwitchingExpression
{
    private bool _filterIsPositional;
    private bool _filterIsSingletonBoolean;
    private bool _filterIsIndependent;
    private bool _indexingDisabled;

    /// <summary>The nominal reference count of a variable used in a filter that could use an index.</summary>
    public const int Filtered = 10000;

    /// <summary>The role of the predicate: evaluated repeatedly, with a new focus.</summary>
    public static readonly OperandRole FilterPredicate =
        new(OperandRole.UsesNewFocus | OperandRole.HigherOrder, OperandUsage.Inspection, SequenceType.AnySequence);

    /// <summary>Creates the filter expression <c>base[filter]</c>.</summary>
    /// <param name="base">The sequence to filter.</param>
    /// <param name="filter">The predicate.</param>
    public FilterExpression(Expression @base, Expression filter)
        : base(@base, OperatorSymbol.EqualsSymbol, filter)
    {
        @base.SetFiltered(true);
    }

    /// <summary>Whether the optimizer has already reordered the predicates.</summary>
    public bool DoneReorderingPredicates { get; set; }

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => arg == 0 ? OperandRole.SameFocusAction : FilterPredicate;

    /// <summary>The sequence being filtered.</summary>
    public Expression Base
    {
        get => LhsExpression;
        set => LhsExpression = value;
    }

    /// <summary>Stops the optimizer from using an index for this filter.</summary>
    public void DisableIndexing() => _indexingDisabled = true;

    /// <summary>The predicate.</summary>
    public Expression Filter
    {
        get => RhsExpression;
        set => RhsExpression = value;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "filter";

    /// <inheritdoc/>
    public override IItemType ItemType => Base.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => Base.GetStaticUType(contextItemType);

    /// <inheritdoc/>
    public Expression SelectExpression => Base;

    /// <summary>Whether the predicate might depend on the position (as last worked out).</summary>
    public bool IsFilterIsPositional => _filterIsPositional;

    /// <inheritdoc/>
    public Expression ActionExpression => Filter;

    /// <summary>Whether the predicate might depend on the position (worked out now).</summary>
    /// <param name="th">The type hierarchy.</param>
    public bool IsPositional(TypeHierarchy th) => IsPositionalFilter(Filter, th);

    /// <summary>Whether the predicate always gives a single boolean.</summary>
    public bool IsSimpleBooleanFilter => _filterIsSingletonBoolean;

    /// <summary>Whether the predicate doesn't depend on the focus.</summary>
    public bool IsIndependentFilter => _filterIsIndependent;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        SimplifyChildren();
        if (Literal.IsEmptySequence(Base))
        {
            return Base;
        }
        if (Filter is Literal literal)
        {
            var val = literal.GroundedValue;
            var first = val.Head();
            if (first is null)
            {
                return Literal.MakeEmptySequence();
            }
            if (first is not NumericValue)
            {
                try
                {
                    return val.EffectiveBooleanValue() ? Base : Literal.MakeEmptySequence();
                }
                catch (XPathException e)
                {
                    throw e.MaybeWithLocation(Location);
                }
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        Lhs.TypeCheck(visitor, contextInfo);
        Base.SetFiltered(true);
        if (Literal.IsEmptySequence(Base))
        {
            return Base;
        }
        var baseItemType = config.MakeContextItemStaticInfo(SelectExpression.ItemType).WithContextSetter(Base);
        Rhs.TypeCheck(visitor, baseItemType);

        // The order of the predicate's items doesn't matter if they're all of one kind.
        var filter2 = ExpressionTool.UnsortedIfHomogeneous(Filter, visitor.IsOptimizeForStreaming);
        if (!ReferenceEquals(filter2, Filter))
        {
            Filter = filter2;
        }

        // E[1] is the first item.
        if (Literal.IsConstantOne(Filter))
        {
            var fie = FirstItemExpression.MakeFirstItemExpression(Base);
            ExpressionTool.CopyLocationInfo(this, fie);
            return fie;
        }

        _filterIsPositional = IsPositionalFilter(Filter, th);
        _filterIsSingletonBoolean = ComputeFilterIsSingletonBoolean();
        _filterIsIndependent = (Filter.Dependencies & StaticProperty.DependsOnFocus) == 0;
        if (!_filterIsPositional)
        {
            TypeChecker.EbvTypeCheck(Filter, visitor);
        }
        ExpressionTool.ResetStaticProperties(this);
        return this;
    }

    private bool ComputeFilterIsSingletonBoolean() =>
        !Value.Cardinality.AllowsMany(Filter.Cardinality) && Filter.ItemType.Equals(BuiltInAtomicType.Boolean);

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        Lhs.Optimize(visitor, contextInfo);
        if (Literal.IsEmptySequence(SelectExpression))
        {
            return SelectExpression;
        }
        Base.SetFiltered(true);
        var baseItemType = config.MakeContextItemStaticInfo(SelectExpression.ItemType).WithContextSetter(Base);
        Rhs.Optimize(visitor, baseItemType);

        var filter2 = ExpressionTool.UnsortedIfHomogeneous(Filter, visitor.IsOptimizeForStreaming);
        if (!ReferenceEquals(filter2, Filter))
        {
            Filter = filter2;
        }

        // A predicate that is always true or always false.
        if (Filter is Literal { GroundedValue: BooleanValue b })
        {
            if (b.BoolValue)
            {
                return Base;
            }
            var result = Literal.MakeEmptySequence();
            ExpressionTool.CopyLocationInfo(this, result);
            return result;
        }

        _filterIsPositional = IsPositionalFilter(Filter, th);
        _filterIsSingletonBoolean = ComputeFilterIsSingletonBoolean();
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => Math.Min(LhsExpression.Cost + 5 * RhsExpression.Cost, MaxCost);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        if (!_filterIsPositional)
        {
            Base = Base.Unordered(retainAllNodes, forStreaming);
        }
        return this;
    }

    /// <summary>Whether a predicate might select by position: its type allows a number, or it uses <c>position()</c> or <c>last()</c>.</summary>
    /// <param name="exp">The predicate.</param>
    /// <param name="th">The type hierarchy.</param>
    /// <remarks>
    /// <c>NumericType</c> isn't ported; a choice of numeric types, which is what stands in for it,
    /// counts as numeric here.
    /// </remarks>
    public static bool IsPositionalFilter(Expression exp, TypeHierarchy th)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var type = exp.ItemType;
        if (type.Equals(BuiltInAtomicType.Boolean))
        {
            // common case, get it out of the way quickly
            return IsExplicitlyPositional(exp);
        }
        return type.Equals(BuiltInAtomicType.AnyAtomic) ||
               type is AnyItemType ||
               type.Equals(BuiltInAtomicType.Integer) ||
               NumericType.IsNumericType(type) ||
               IsExplicitlyPositional(exp);
    }

    private static bool IsExplicitlyPositional(Expression exp) =>
        (exp.Dependencies & (StaticProperty.DependsOnPosition | StaticProperty.DependsOnLast)) != 0;

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (Filter is Literal { GroundedValue: NumericValue n })
        {
            return n.CompareTo(1) == 0 && !Value.Cardinality.AllowsZero(Base.Cardinality)
                ? StaticProperty.AllowsOne
                : StaticProperty.AllowsZeroOrOne;
        }
        if (_filterIsIndependent)
        {
            var filterType = Filter.ItemType.PrimitiveItemType;
            if (ReferenceEquals(filterType, BuiltInAtomicType.Integer) || ReferenceEquals(filterType, BuiltInAtomicType.Double) ||
                ReferenceEquals(filterType, BuiltInAtomicType.Decimal) || ReferenceEquals(filterType, BuiltInAtomicType.Float))
            {
                return StaticProperty.AllowsZeroOrOne;
            }
            if (Filter is ArithmeticExpression)
            {
                return StaticProperty.AllowsZeroOrOne;
            }
        }
        if (!Value.Cardinality.AllowsMany(Base.Cardinality))
        {
            return StaticProperty.AllowsZeroOrOne;
        }
        return StaticProperty.AllowsZeroOrMore;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => Base.SpecialProperties;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is FilterExpression f && Base.IsEqual(f.Base) && Filter.IsEqual(f.Filter);

    /// <inheritdoc/>
    protected override int ComputeHashCode() =>
        unchecked(1217169488 + Base.GetHashCode() + Filter.GetHashCode()); // Java "FilterExpression".hashCode()

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        if (_filterIsIndependent)
        {
            try
            {
                var it = Filter.Iterate(context);
                var first = it.Next();
                if (first is null)
                {
                    return EmptyIterator.Instance;
                }
                if (first is NumericValue numeric)
                {
                    if (it.Next() is not null)
                    {
                        ExpressionTool.EbvError("sequence of two or more items starting with a numeric value", Filter);
                    }
                    else
                    {
                        var pos = numeric.AsSubscript();
                        if (pos != -1)
                        {
                            if (Base is VariableReference variable)
                            {
                                var baseVal = variable.EvaluateVariable(context);
                                var m = baseVal is MemoClosure memo
                                    ? memo.ItemAt(pos - 1)
                                    : baseVal.Materialize().ItemAt(pos - 1);
                                return SingletonIterator.MakeIterator(m);
                            }
                            if (Base is Literal baseLiteral)
                            {
                                return SingletonIterator.MakeIterator(baseLiteral.GroundedValue.ItemAt(pos - 1));
                            }
                            return SubsequenceIterator.Make(Base.Iterate(context), pos, pos);
                        }
                        return EmptyIterator.Instance;
                    }
                }
                else
                {
                    var ebv = false;
                    if (first is INodeInfo)
                    {
                        ebv = true;
                    }
                    else if (first is BooleanValue b)
                    {
                        ebv = b.BoolValue;
                        if (it.Next() is not null)
                        {
                            ExpressionTool.EbvError("sequence of two or more items starting with a boolean value", Filter);
                        }
                    }
                    else if (first is StringValue s)
                    {
                        ebv = !s.IsEmpty;
                        if (it.Next() is not null)
                        {
                            ExpressionTool.EbvError("sequence of two or more items starting with a boolean value", Filter);
                        }
                    }
                    else
                    {
                        ExpressionTool.EbvError("sequence starting with an atomic value other than a boolean, number, or string", Filter);
                    }
                    return ebv ? Base.Iterate(context) : EmptyIterator.Instance;
                }
            }
            catch (XPathException e)
            {
                throw e.MaybeWithLocation(Location);
            }
        }
        return MakeElaborator().ElaborateForPull()(context);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var fe = new FilterExpression(Base.Copy(rebindings), Filter.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, fe);
        fe._filterIsIndependent = _filterIsIndependent;
        fe._filterIsPositional = _filterIsPositional;
        fe._filterIsSingletonBoolean = _filterIsSingletonBoolean;
        fe._indexingDisabled = _indexingDisabled;
        return fe;
    }

    /// <inheritdoc/>
    public override string ToString() => ExpressionTool.Parenthesize(Base) + "[" + Filter + "]";

    /// <inheritdoc/>
    public override string ToShortString() => Base.ToShortString() + "[" + Filter.ToShortString() + "]";

    /// <summary>Sets what is known about the predicate from an exported package's flags ("i", "p", "b").</summary>
    /// <param name="flags">The flags.</param>
    public void SetFlags(string flags)
    {
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        _filterIsIndependent = flags.Contains('i');
        _filterIsPositional = flags.Contains('p');
        _filterIsSingletonBoolean = flags.Contains('b');
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FilterExprElaborator();

    /// <summary>Evaluates a filter, with a faster path for a predicate that is a single boolean.</summary>
    public class FilterExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (FilterExpression)Expression;
            var baseEval = expr.Base.MakeElaborator().ElaborateForPull();
            if (expr.IsSimpleBooleanFilter)
            {
                var conditionEval = expr.Filter.MakeElaborator().ElaborateForBoolean();
                return context =>
                {
                    var @base = baseEval(context);
                    var c2 = context.NewMinorContext();
                    c2.CurrentIterator = c2.Controller!.MakeFocusTracker(@base, false);
                    return new SimpleFilteredIterator(c2, conditionEval);
                };
            }
            var predicateEval = expr.Filter.MakeElaborator().ElaborateForPull();
            var xpath40 = expr.RetainedStaticContext.PackageData.HostLanguageVersion >= 40;
            return context =>
            {
                var @base = baseEval(context);
                var c2 = context.NewMinorContext();
                c2.CurrentIterator = c2.Controller!.MakeFocusTracker(@base, false);
                return xpath40
                    ? new PositionalFilteredIterator40(c2, predicateEval)
                    : new PositionalFilteredIterator(c2, predicateEval);
            };
        }

        /// <summary>Filters by a predicate whose value may be a number (compared with the position).</summary>
        public class PositionalFilteredIterator : ISequenceIterator
        {
            private readonly IXPathContext _outerContext;
            private readonly IFocusIterator _base;
            private readonly PullEvaluator _condition;

            /// <summary>Creates the iterator.</summary>
            /// <param name="outerContext">A context whose current iterator is the sequence to filter.</param>
            /// <param name="condition">The predicate.</param>
            public PositionalFilteredIterator(IXPathContext outerContext, PullEvaluator condition)
            {
                _outerContext = outerContext ?? throw new ArgumentNullException(nameof(outerContext));
                _base = outerContext.CurrentIterator ?? throw new ArgumentException("No current iterator", nameof(outerContext));
                _condition = condition;
            }

            /// <inheritdoc/>
            public IItem? Next()
            {
                while (true)
                {
                    var next = _base.Next();
                    if (next is null)
                    {
                        return null;
                    }
                    if (FilterIterator.TestPredicateValue(_condition(_outerContext), _base.Position, null))
                    {
                        return next;
                    }
                }
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _base.Dispose();
                GC.SuppressFinalize(this);
            }
        }

        /// <summary>As <see cref="PositionalFilteredIterator"/>, with XPath 4.0's rules for predicates.</summary>
        public class PositionalFilteredIterator40 : ISequenceIterator
        {
            private readonly IXPathContext _outerContext;
            private readonly IFocusIterator _base;
            private readonly PullEvaluator _condition;

            /// <summary>Creates the iterator.</summary>
            /// <param name="outerContext">A context whose current iterator is the sequence to filter.</param>
            /// <param name="condition">The predicate.</param>
            public PositionalFilteredIterator40(IXPathContext outerContext, PullEvaluator condition)
            {
                _outerContext = outerContext ?? throw new ArgumentNullException(nameof(outerContext));
                _base = outerContext.CurrentIterator ?? throw new ArgumentException("No current iterator", nameof(outerContext));
                _condition = condition;
            }

            /// <inheritdoc/>
            public IItem? Next()
            {
                while (true)
                {
                    var next = _base.Next();
                    if (next is null)
                    {
                        return null;
                    }
                    if (FilterIterator.TestPredicateValue40(_condition(_outerContext), _base.Position, null))
                    {
                        return next;
                    }
                }
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _base.Dispose();
                GC.SuppressFinalize(this);
            }
        }

        /// <summary>Filters by a predicate that is a single boolean.</summary>
        public class SimpleFilteredIterator : ISequenceIterator
        {
            private readonly IXPathContext _outerContext;
            private readonly IFocusIterator _base;
            private readonly BooleanEvaluator _condition;

            /// <summary>Creates the iterator.</summary>
            /// <param name="outerContext">A context whose current iterator is the sequence to filter.</param>
            /// <param name="condition">The predicate.</param>
            public SimpleFilteredIterator(IXPathContext outerContext, BooleanEvaluator condition)
            {
                _outerContext = outerContext ?? throw new ArgumentNullException(nameof(outerContext));
                _base = outerContext.CurrentIterator ?? throw new ArgumentException("No current iterator", nameof(outerContext));
                _condition = condition;
            }

            /// <inheritdoc/>
            public IItem? Next()
            {
                while (true)
                {
                    var next = _base.Next();
                    if (next is null)
                    {
                        return null;
                    }
                    if (_condition(_outerContext))
                    {
                        return next;
                    }
                }
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _base.Dispose();
                GC.SuppressFinalize(this);
            }
        }
    }
}
