// Ported from net/sf/saxon/expr/FilterExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A filter expression <c>E[P]</c>: the items of <c>E</c> for which the predicate <c>P</c>,
/// evaluated with each item as the context, is true or equals the item's position.
/// </summary>
/// <remarks>
/// <para>In part. <see cref="Optimize"/> removes a predicate that is always true or false,
/// rewrites a constant or focus-independent numeric predicate as a subscript
/// (<see cref="SubscriptExpression"/>, <see cref="FirstItemExpression"/>), asks the optimizer
/// about indexes and reordering (no-ops in Saxon-HE), and evaluates a filter on a constant
/// sequence early. Not ported: the rewrite of <c>axis::*[local-name() = 'x']</c> as
/// <c>axis::*:x</c>, which applies only to a <c>CompareToStringConstant</c>, an expression
/// Saxon-HE makes only when it loads a compiled package (SEF); XPath 4.0's
/// <c>$input[M to N]</c> and <c>$input[(1, 3)]</c> rewrites (XPath 4.0 needs Saxon-PE);
/// export and streaming.</para>
/// <para>The Java's <see cref="Cost"/> takes the larger of the cost and
/// <see cref="Expression.MaxCost"/>; the port takes the smaller (SAXON-BUGS.md, 23).</para>
/// </remarks>
internal sealed class FilterExpression : BinaryExpression, IContextSwitchingExpression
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
    public override IItemType ItemType
    {
        get
        {
            // a filter such as SELECT[. instance of x] has the type of x
            if (Filter is InstanceOfExpression io && io.BaseExpression is ContextItemExpression)
            {
                return io.RequiredItemType;
            }
            return Base.ItemType;
        }
    }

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
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location)))
                {
                    throw;
                }
            }
        }

        // check whether the filter is [last()] (note, [position()=last()] is handled elsewhere)
        if (Filter.IsCallOn<PositionAndLast.Last>())
        {
            Filter = new IsLastExpression(true);
            AdoptChildExpression(Filter);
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

        // Rewrite child::X[last()] as child::X[empty(following-sibling::X)] - especially useful for patterns
        if (Filter is IsLastExpression { Condition: true } && Base is AxisExpression { Axis: AxisInfo.Child } childAxis)
        {
            var fs = new AxisExpression(AxisInfo.FollowingSibling, childAxis.NodeTest);
            Filter = SystemFunction.MakeCall("empty", RetainedStaticContext!, fs);
            if (config.TraceOptimizerDecisions)
            {
                Optimizer.Trace(config, "Replaced [last()] predicate by test for following-sibling", this);
            }
        }

        // rewrite axis::*[local-name() = 'literal'] as axis::*:local (people write this a lot in XSLT 1.0)
        if (Base is AxisExpression axis
            && ReferenceEquals(axis.NodeTest, NodeKindType.Element)
            && Filter is CompareToStringConstant cts
            && cts.SingletonOperator == OperatorSymbol.FEQ
            && cts.LhsExpression.IsCallOn<LocalName_1>()
            && ((SystemFunctionCall)cts.LhsExpression).GetArg(0) is ContextItemExpression)
        {
            var ax2 = new AxisExpression(axis.Axis,
                new NamedXNodeType(SaxonType.Element, new Pattern.QName.LocalQNameTest(cts.Comparand.ToString()), config));
            ExpressionTool.CopyLocationInfo(this, ax2);
            return ax2;
        }

        // if the result of evaluating the filter cannot include numeric values, then we can use
        // its effective boolean value
        var filterType = Filter.ItemType;
        if (!th.IsSubType(filterType, BuiltInAtomicType.Boolean) &&
            th.Relationship(filterType, NumericType.Instance) == Affinity.Disjoint)
        {
            var f = SystemFunction.MakeCall("boolean", RetainedStaticContext!, Filter);
            Filter = f.Optimize(visitor, baseItemType);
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

        // determine whether the filter is indexable (Saxon-EE only)
        var opt = visitor.ObtainOptimizer();
        if (!_filterIsPositional && !visitor.IsOptimizeForStreaming && !_indexingDisabled)
        {
            var isIndexable = opt.IsIndexableFilter(Filter);
            if (isIndexable != 0)
            {
                var contextIsDoc = contextInfo is not null && !ReferenceEquals(contextInfo.ItemType, ErrorType.Instance) &&
                    th.IsSubType(contextInfo.ItemType, NodeKindType.Document);
                var f = opt.TryIndexedFilter(this, visitor, isIndexable > 0, contextIsDoc);
                if (!ReferenceEquals(f, this))
                {
                    return f.TypeCheck(visitor, contextInfo!).Optimize(visitor, contextInfo!);
                }
            }
        }

        // if the filter is positional, try changing f[a and b] to f[a][b] to increase
        // the chances of finishing early.
        if (_filterIsPositional && Filter is BooleanExpression { Operator: OperatorSymbol.And } bf)
        {
            if (IsExplicitlyPositional(bf.LhsExpression) && !IsExplicitlyPositional(bf.RhsExpression))
            {
                var p0 = ForceToBoolean(bf.LhsExpression);
                var p1 = ForceToBoolean(bf.RhsExpression);
                var f1 = new FilterExpression(Base, p0);
                ExpressionTool.CopyLocationInfo(this, f1);
                var f2 = new FilterExpression(f1, p1);
                ExpressionTool.CopyLocationInfo(this, f2);
                if (config.TraceOptimizerDecisions)
                {
                    opt.Trace("Composite filter replaced by nested filter expressions", f2);
                }
                return f2.Optimize(visitor, contextInfo!);
            }
            if (IsExplicitlyPositional(bf.RhsExpression) && !IsExplicitlyPositional(bf.LhsExpression))
            {
                var p0 = ForceToBoolean(bf.LhsExpression);
                var p1 = ForceToBoolean(bf.RhsExpression);
                var f1 = new FilterExpression(Base, p1);
                ExpressionTool.CopyLocationInfo(this, f1);
                var f2 = new FilterExpression(f1, p0);
                ExpressionTool.CopyLocationInfo(this, f2);
                if (config.TraceOptimizerDecisions)
                {
                    opt.Trace("Composite filter replaced by nested filter expressions", f2);
                }
                return f2.Optimize(visitor, contextInfo!);
            }
        }

        if (Filter is IsLastExpression { Condition: true })
        {
            if (Base is Literal baseLit)
            {
                Filter = Literal.MakeLiteral(new Int64Value(baseLit.GroundedValue.Length), this);
            }
            else
            {
                return new LastItemExpression(Base);
            }
        }

        var subsequence = TryToRewritePositionalFilter(visitor);
        if (subsequence is not null)
        {
            if (config.TraceOptimizerDecisions)
            {
                Optimizer.Trace(config, "Rewrote Filter Expression as:", subsequence);
            }
            ExpressionTool.CopyLocationInfo(this, subsequence);
            return subsequence.Simplify()
                .TypeCheck(visitor, contextInfo!)
                .Optimize(visitor, contextInfo!);
        }

        // If there are two non-positional filters, consider changing their order based on the
        // estimated cost of evaluation, so we evaluate the cheapest predicates first
        if (!_filterIsPositional && !DoneReorderingPredicates && ParentExpression is not FilterExpression)
        {
            var f2 = opt.ReorderPredicates(this, visitor, contextInfo!);
            if (!ReferenceEquals(f2, this))
            {
                f2.DoneReorderingPredicates = true;
                return f2;
            }
        }

        var sequence = TryEarlyEvaluation(visitor);
        if (sequence is not null)
        {
            return Literal.MakeLiteral(sequence.Materialize(), this);
        }
        return this;
    }

    // Rewrites a filter whose predicate is a constant, a number that doesn't depend on the
    // focus, [position() op N] or [position() = M to N] as a subscript, or a call on
    // subsequence() or remove() (or as the base, or an empty sequence).
    private Expression? TryToRewritePositionalFilter(ExpressionVisitor visitor)
    {
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        var isXPath40 = visitor.StaticContext.XPathVersion >= 40;
        if (Filter is Literal lit)
        {
            var val = lit.GroundedValue;
            if (val is NumericValue num)
            {
                Expression result;
                var lvalue = num.AsSubscript();
                if (lvalue != -1)
                {
                    result = lvalue == 1
                        ? FirstItemExpression.MakeFirstItemExpression(Base)
                        : new SubscriptExpression(Base, Filter);
                }
                else
                {
                    result = Literal.MakeEmptySequence();
                }
                if (config.TraceOptimizerDecisions)
                {
                    Optimizer.Trace(config, "Rewriting numeric filter expression with constant subscript", result);
                }
                return result;
            }
            if (isXPath40 && (val is IntegerRange || IsNumericSequence(val)))
            {
                // 4.0's $input[2 to 5] and $input[(1, 3)]: XPath 4.0 needs Saxon-PE and
                // MultiSubscriptExpression is Saxon-EE's, so the filter is left as it is
                return null;
            }
            var b = ExpressionTool.EffectiveBooleanValue(val.Iterate()) ? Base : Literal.MakeEmptySequence();
            if (config.TraceOptimizerDecisions)
            {
                Optimizer.Trace(config, "Rewriting boolean filter expression with constant subscript", b);
            }
            return b;
        }
        if (NumericType.IsNumericType(Filter.ItemType) &&
            !Value.Cardinality.AllowsMany(Filter.Cardinality) &&
            (Filter.Dependencies & StaticProperty.DependsOnFocus) == 0)
        {
            var result = new SubscriptExpression(Base, Filter);
            if (config.TraceOptimizerDecisions)
            {
                Optimizer.Trace(config, "Rewriting numeric filter expression with focus-independent subscript", result);
            }
            return result;
        }
        // (The Java rewrites 4.0's $input[M to N] with subsequence() or slice() here.)
        if (Filter is IComparisonExpression comparison)
        {
            var lhs = comparison.LhsExpression;
            var rhs = comparison.RhsExpression;
            var op = comparison.SingletonOperator;
            Expression comparand;
            if (lhs.IsCallOn<PositionAndLast.Position>() && NumericType.IsNumericType(rhs.ItemType))
            {
                comparand = rhs;
            }
            else if (rhs.IsCallOn<PositionAndLast.Position>() && NumericType.IsNumericType(lhs.ItemType))
            {
                comparand = lhs;
                op = OperatorInfo.Inverse(op);
            }
            else
            {
                return null;
            }

            if (ExpressionTool.DependsOnFocus(comparand))
            {
                return null;
            }

            var card = comparand.Cardinality;
            if (Value.Cardinality.AllowsMany(card))
            {
                return null;
            }

            // If the comparand might be an empty sequence, do the base rewrite and then wrap the
            // rewritten expression EXP in "let $n := comparand if exists($n) then EXP else ()
            if (Value.Cardinality.AllowsZero(card))
            {
                var let = new LetExpression();
                let.RequiredType = SequenceType.MakeSequenceType(comparand.ItemType, card);
                let.VariableQName = new StructuredQName("pp", NamespaceUri.Saxon, "pp" + let.GetHashCode());
                let.Sequence = comparand;
                comparand = new LocalVariableReference(let);
                var existsArg = new LocalVariableReference(let);
                var exists = SystemFunction.MakeCall("exists", RetainedStaticContext!, existsArg);
                var rewrite = TryToRewritePositionalFilterSupport(Base, comparand, op, th);
                if (rewrite is null)
                {
                    return this;
                }
                var choice = Choose.MakeConditional(exists, rewrite);
                let.Action = choice;
                return let;
            }
            return TryToRewritePositionalFilterSupport(Base, comparand, op, th);
        }
        if (Filter is IntegerRangeTest rangeTest)
        {
            // rewrite SEQ[position() = N to M]
            // => let $n := N return subsequence(SEQ, $n, (M - ($n - 1))
            // (precise form is optimized for the case where $n is a literal, especially N = 1)
            var val = rangeTest.Value;
            if (!val.IsCallOn<PositionAndLast>())
            {
                return null;
            }
            var min = rangeTest.Min;
            var max = rangeTest.Max;

            if (ExpressionTool.DependsOnFocus(min))
            {
                return null;
            }
            if (ExpressionTool.DependsOnFocus(max))
            {
                if (max.IsCallOn<PositionAndLast.Last>())
                {
                    var result = SystemFunction.MakeCall("subsequence", RetainedStaticContext!, Base, min);
                    if (config.TraceOptimizerDecisions)
                    {
                        Optimizer.Trace(config, "Rewriting numeric range filter expression using subsequence()", result);
                    }
                    return result;
                }
                return null;
            }

            var let = new LetExpression();
            let.RequiredType = BuiltInAtomicType.Integer.One();
            let.VariableQName = new StructuredQName("nn", NamespaceUri.Saxon, "nn" + let.GetHashCode());
            let.Sequence = min;
            min = new LocalVariableReference(let);
            var min2 = new LocalVariableReference(let);
            Expression minMinusOne = new ArithmeticExpression(
                min2, OperatorSymbol.Minus, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), this));
            Expression length = new ArithmeticExpression(max, OperatorSymbol.Minus, minMinusOne);
            var subs = SystemFunction.MakeCall("subsequence", RetainedStaticContext!, Base, min, length);
            let.Action = subs;
            if (config.TraceOptimizerDecisions)
            {
                Optimizer.Trace(config, "Rewriting numeric range filter expression using subsequence()", subs);
            }
            return let;
        }
        return null;
    }

    private static Expression ForceToBoolean(Expression input) =>
        input.ItemType.PrimitiveType == StandardNames.XsBoolean
            ? input
            : SystemFunction.MakeCall("boolean", input.RetainedStaticContext!, input);

    // Rewrites a filter whose predicate is a test of the form [position() op expr] as a call on
    // subsequence() or remove(), or a subscript.
    private static Expression? TryToRewritePositionalFilterSupport(Expression start, Expression comparand, OperatorSymbol op,
                                                                   TypeHierarchy th)
    {
        var rsc = start.RetainedStaticContext!;
        if (th.IsSubType(comparand.ItemType, BuiltInAtomicType.Integer))
        {
            switch (op)
            {
                case OperatorSymbol.FEQ:
                    if (Literal.IsConstantOne(comparand))
                    {
                        return FirstItemExpression.MakeFirstItemExpression(start);
                    }
                    if (comparand is Literal cl && ((IntegerValue)cl.GroundedValue).AsBigInteger().Sign <= 0)
                    {
                        return Literal.MakeEmptySequence();
                    }
                    return new SubscriptExpression(start, comparand);
                case OperatorSymbol.FLT:
                    {
                        var args = new Expression[3];
                        args[0] = start;
                        args[1] = Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start);
                        if (Literal.IsAtomic(comparand))
                        {
                            var n = ((NumericValue)((Literal)comparand).GroundedValue).ToLong();
                            args[2] = Literal.MakeLiteral(Int64Value.MakeIntegerValue(n - 1), start);
                        }
                        else
                        {
                            var decrement = new ArithmeticExpression(
                                comparand, OperatorSymbol.Minus, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start));
                            decrement.Calculator = Calculator.GetCalculator( // bug 2704
                                StandardNames.XsInteger, StandardNames.XsInteger, Calculator.MinusOp, true);
                            args[2] = decrement;
                        }
                        return SystemFunction.MakeCall("subsequence", rsc, args);
                    }
                case OperatorSymbol.FLE:
                    return SystemFunction.MakeCall("subsequence", rsc, start,
                                                   Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start), comparand);
                case OperatorSymbol.FNE:
                    return SystemFunction.MakeCall("remove", rsc, start, comparand);
                case OperatorSymbol.FGT:
                    {
                        var args = new Expression[2];
                        args[0] = start;
                        if (Literal.IsAtomic(comparand))
                        {
                            var n = ((NumericValue)((Literal)comparand).GroundedValue).ToLong();
                            args[1] = Literal.MakeLiteral(Int64Value.MakeIntegerValue(n + 1), start);
                        }
                        else
                        {
                            args[1] = new ArithmeticExpression(
                                comparand, OperatorSymbol.Plus, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start));
                        }
                        return SystemFunction.MakeCall("subsequence", rsc, args);
                    }
                case OperatorSymbol.FGE:
                    return SystemFunction.MakeCall("subsequence", rsc, start, comparand);
                default:
                    throw new ArgumentException("operator", nameof(op));
            }
        }

        // the comparand is not known statically to be an integer
        switch (op)
        {
            case OperatorSymbol.FEQ:
                return new SubscriptExpression(start, comparand);
            case OperatorSymbol.FLT:
                {
                    // rewrite SEQ[position() lt V] as
                    // let $N := V return subsequence(SEQ, 1, if (is-whole-number($N)) then $N-1 else floor($N)))
                    var let = new LetExpression();
                    let.RequiredType = SequenceType.MakeSequenceType(comparand.ItemType, StaticProperty.ExactlyOne);
                    let.VariableQName = new StructuredQName("pp", NamespaceUri.Saxon, "pp" + let.GetHashCode());
                    let.Sequence = comparand;
                    var isWholeArg = new LocalVariableReference(let);
                    var arithArg = new LocalVariableReference(let);
                    var floorArg = new LocalVariableReference(let);
                    var isWhole = VendorFunctionSetHE.Instance.MakeFunction("is-whole-number", 1).MakeFunctionCall(isWholeArg);
                    Expression minusOne = new ArithmeticExpression(
                        arithArg, OperatorSymbol.Minus, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start));
                    var floor = SystemFunction.MakeCall("floor", rsc, floorArg);
                    var choice = Choose.MakeConditional(isWhole, minusOne, floor);
                    var subs = SystemFunction.MakeCall(
                        "subsequence", rsc, start, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start), choice);
                    let.Action = subs;
                    return let;
                }
            case OperatorSymbol.FLE:
                {
                    var floor = SystemFunction.MakeCall("floor", rsc, comparand);
                    return SystemFunction.MakeCall(
                        "subsequence", rsc, start, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start), floor);
                }
            case OperatorSymbol.FNE:
                {
                    // rewrite SEQ[position() ne V] as
                    // let $N := V return remove(SEQ, if (is-whole-number($N)) then xs:integer($N) else 0)
                    var let = new LetExpression();
                    ExpressionTool.CopyLocationInfo(start, let);
                    let.RequiredType = SequenceType.MakeSequenceType(comparand.ItemType, StaticProperty.ExactlyOne);
                    let.VariableQName = new StructuredQName("pp", NamespaceUri.Saxon, "pp" + let.GetHashCode());
                    let.Sequence = comparand;
                    var isWholeArg = new LocalVariableReference(let);
                    var castArg = new LocalVariableReference(let);
                    var isWhole = VendorFunctionSetHE.Instance.MakeFunction("is-whole-number", 1).MakeFunctionCall(isWholeArg);
                    ExpressionTool.CopyLocationInfo(start, isWhole);
                    Expression cast = new CastExpression(castArg, BuiltInAtomicType.Integer, false);
                    ExpressionTool.CopyLocationInfo(start, cast);
                    var choice = Choose.MakeConditional(
                        isWhole, cast, Literal.MakeLiteral(Int64Value.MakeIntegerValue(0), start));
                    var rem = SystemFunction.MakeCall("remove", rsc, start, choice);
                    let.Action = rem;
                    return let;
                }
            case OperatorSymbol.FGT:
                {
                    // rewrite SEQ[position() gt V] as
                    // let $N := V return subsequence(SEQ, if (is-whole-number($N)) then $N+1 else ceiling($N)))
                    var let = new LetExpression();
                    let.RequiredType = SequenceType.MakeSequenceType(comparand.ItemType, StaticProperty.ExactlyOne);
                    let.VariableQName = new StructuredQName("pp", NamespaceUri.Saxon, "pp" + let.GetHashCode());
                    let.Sequence = comparand;
                    var isWholeArg = new LocalVariableReference(let);
                    var arithArg = new LocalVariableReference(let);
                    var ceilingArg = new LocalVariableReference(let);
                    var isWhole = VendorFunctionSetHE.Instance.MakeFunction("is-whole-number", 1).MakeFunctionCall(isWholeArg);
                    Expression plusOne = new ArithmeticExpression(
                        arithArg, OperatorSymbol.Plus, Literal.MakeLiteral(Int64Value.MakeIntegerValue(1), start));
                    var ceiling = SystemFunction.MakeCall("ceiling", rsc, ceilingArg);
                    var choice = Choose.MakeConditional(isWhole, plusOne, ceiling);
                    var subs = SystemFunction.MakeCall("subsequence", rsc, start, choice);
                    let.Action = subs;
                    return let;
                }
            case OperatorSymbol.FGE:
                {
                    // rewrite SEQ[position() ge V] => subsequence(SEQ, ceiling(V))
                    var ceiling = SystemFunction.MakeCall("ceiling", rsc, comparand);
                    return SystemFunction.MakeCall("subsequence", rsc, start, ceiling);
                }
            default:
                throw new ArgumentException("operator", nameof(op));
        }
    }

    // SequenceType.NUMERIC_SEQUENCE.matches(val) in the Java: every item is a number.
    private static bool IsNumericSequence(IGroundedValue val)
    {
        using var iter = val.Iterate();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            if (item is not NumericValue)
            {
                return false;
            }
        }
        return true;
    }

    // Evaluates the filter now if the base is a constant and the predicate depends only on the
    // focus. (This can't be done if, for example, the predicate uses local variables, even ones
    // declared within the predicate.)
    private IGroundedValue? TryEarlyEvaluation(ExpressionVisitor visitor)
    {
        try
        {
            if (Base is Literal lit && lit.GroundedValue is not IntegerRange &&
                !ExpressionTool.RefersToVariableOrFunction(Filter) &&
                (Filter.Dependencies & ~StaticProperty.DependsOnFocus) == 0)
            {
                var context = visitor.StaticContext.MakeEarlyEvaluationContext();
                return SequenceTool.ToGroundedValue(Iterate(context));
            }
        }
#pragma warning disable CA1031 // as in the Java: any failure means "don't evaluate early"
        catch (Exception)
#pragma warning restore CA1031
        {
            // can happen for a variety of reasons, for example the filter references a global
            // parameter or uses a function that can't be evaluated early
            return null;
        }
        return null;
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
        if (Filter is IsLastExpression { Condition: true })
        {
            return StaticProperty.AllowsZeroOrOne;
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
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location)))
            {
                throw;
            }
        }
        return MakeElaborator().ElaborateForPull()(context);
    }

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        var @base = SelectExpression;
        var filter = Filter;
        var th = config.TypeHierarchy;
        var basePattern = @base.ToPattern(config, firstInPath);
        if (!IsPositional(th))
        {
            return new Pattern.BasePatternWithPredicate(basePattern, filter);
        }
        if (basePattern is Pattern.NodeTestPattern ntp &&
            _filterIsPositional &&
            @base is AxisExpression ae && ae.Axis == AxisInfo.Child &&
            (filter.Dependencies & StaticProperty.DependsOnLast) == 0)
        {
            var nt = ntp.NodeTest;
            if (filter is Literal lit && lit.GroundedValue is IntegerValue iv)
            {
                return new Pattern.SimplePositionalPattern(nt, (int)iv.ToLong());
            }
            return new Pattern.GeneralPositionalPattern(nt, filter);
        }
        return new Pattern.GeneralNodePattern(this, @base.ItemType);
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
        _filterIsIndependent = flags.IndexOf('i') >= 0;
        _filterIsPositional = flags.IndexOf('p') >= 0;
        _filterIsSingletonBoolean = flags.IndexOf('b') >= 0;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FilterExprElaborator();

    /// <summary>Evaluates a filter, with a faster path for a predicate that is a single boolean.</summary>
    internal class FilterExprElaborator : PullElaborator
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

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("filter", this);
        var flags = "";
        if (_filterIsIndependent)
        {
            flags += "i";
        }
        if (_filterIsPositional)
        {
            flags += "p";
        }
        if (_filterIsSingletonBoolean)
        {
            flags += "b";
        }
        output.EmitAttribute("flags", flags);
        Base.Export(output);
        Filter.Export(output);
        output.EndElement();
    }
}
