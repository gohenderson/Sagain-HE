// Ported from net/sf/saxon/expr/flwor/GroupByClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// A <c>group by</c> clause of a FLWOR expression. Its input tuples have grouping variables
/// and retained variables; each output tuple is a group, with the grouping variables set to
/// the group's keys and each retained variable to the concatenation of its values.
/// </summary>
/// <param name="config">The configuration.</param>
internal class GroupByClause(Configuration config) : Clause
{
    private LocalVariableBinding[] _bindings = [];
    private IStringCollator[] _stringCollators = [];
    private Operand? _retainedTupleOp;
    private Operand? _groupingTupleOp;

    /// <summary>Sets the collations, one for each grouping variable.</summary>
    /// <param name="collators">The collations.</param>
    public void SetStringCollators(IStringCollator[] collators) => _stringCollators = collators;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.GroupBy;

    /// <inheritdoc/>
    public override bool ContainsNonInlineableVariableReference(IBinding binding) =>
        RetainedTupleExpression.IncludesBinding(binding) || GroupingTupleExpression.IncludesBinding(binding);

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var g2 = new GroupByClause(config)
        {
            Location = Location,
            PackageData = PackageData,
            _bindings = new LocalVariableBinding[_bindings.Length],
        };
        for (var i = 0; i < _bindings.Length; i++)
        {
            g2._bindings[i] = _bindings[i].Copy();
        }
        g2._stringCollators = _stringCollators;
        g2.InitRetainedTupleExpression(flwor, (TupleExpression)RetainedTupleExpression.Copy(rebindings));
        g2.InitGroupingTupleExpression(flwor, (TupleExpression)GroupingTupleExpression.Copy(rebindings));
        return g2;
    }

    /// <summary>Sets the retained variables, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="expr">The variables.</param>
    public void InitRetainedTupleExpression(FlworExpression flwor, TupleExpression expr) =>
        _retainedTupleOp = new Operand(flwor, expr, OperandRole.FlworTupleConstrained);

    /// <summary>The retained (non-grouping) variables of the input tuples.</summary>
    public TupleExpression RetainedTupleExpression
    {
        get => (TupleExpression)(_retainedTupleOp ?? throw new InvalidOperationException("No retained variables")).ChildExpression;
        set => (_retainedTupleOp ?? throw new InvalidOperationException("No retained variables")).ChildExpression = value;
    }

    /// <inheritdoc/>
    public override void Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        // Drops the retained variables that nothing after the clause refers to.
        var list = new List<LocalVariableBinding>(_bindings);
        var retainingExpr = new List<LocalVariableReference>();
        foreach (var o in RetainedTupleExpression.Operands())
        {
            retainingExpr.Add((LocalVariableReference)o.ChildExpression);
        }
        var groupingSize = GroupingTupleExpression.Size;
        for (var i = list.Count - 1; i >= groupingSize; i--)
        {
            if (list[i].NominalReferenceCount == 0)
            {
                list.RemoveAt(i);
                retainingExpr.RemoveAt(i - groupingSize);
            }
        }
        _bindings = list.ToArray();
        RetainedTupleExpression.SetVariables(retainingExpr);
    }

    /// <summary>Sets the grouping variables, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="expr">The variables.</param>
    public void InitGroupingTupleExpression(FlworExpression flwor, TupleExpression expr) =>
        _groupingTupleOp = new Operand(flwor, expr, OperandRole.FlworTupleConstrained);

    /// <summary>The grouping variables of the input tuples.</summary>
    public TupleExpression GroupingTupleExpression
    {
        get => (TupleExpression)(_groupingTupleOp ?? throw new InvalidOperationException("No grouping variables")).ChildExpression;
        set => (_groupingTupleOp ?? throw new InvalidOperationException("No grouping variables")).ChildExpression = value;
    }

    /// <summary>Sets the variables of the output tuples: the grouping variables, then the retained ones.</summary>
    /// <param name="bindings">The variables.</param>
    public void SetVariableBindings(LocalVariableBinding[] bindings) => _bindings = bindings;

    /// <inheritdoc/>
    public override LocalVariableBinding[] RangeVariables => _bindings;

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) => new GroupByClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new GroupByClausePush(output, destination, this, context);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        processor(_groupingTupleOp!);
        processor(_retainedTupleOp!);
    }

    /// <inheritdoc/>
    public override string ToString() => "group by ... ";

    /// <summary>An input tuple: its grouping keys and its retained values.</summary>
    /// <param name="groupingValues">The grouping keys (null for an empty key).</param>
    /// <param name="retainedValues">The retained variables' values.</param>
    public sealed class ObjectToBeGrouped(FlworTuple<AtomicValue> groupingValues, FlworTuple<ISequence> retainedValues)
    {
        /// <summary>The grouping keys (null for an empty key).</summary>
        public FlworTuple<AtomicValue> GroupingValues { get; } = groupingValues;

        /// <summary>The retained variables' values.</summary>
        public FlworTuple<ISequence> RetainedValues { get; } = retainedValues;
    }

    /// <summary>Sets the output variables for a group.</summary>
    /// <param name="group">The group's input tuples, in order.</param>
    /// <param name="context">The dynamic context.</param>
    public void ProcessGroup(IList<ObjectToBeGrouped> group, IXPathContext context)
    {
        if (group is null)
        {
            throw new ArgumentNullException(nameof(group));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var bindings = RangeVariables;
        var groupingValues = group[0].GroupingValues.Values;
        for (var j = 0; j < groupingValues.Length; j++)
        {
            ISequence v = (ISequence?)groupingValues[j] ?? EmptySequence.Instance;
            context.SetLocalVariable(bindings[j].LocalSlotNumber, v);
        }
        for (var j = groupingValues.Length; j < bindings.Length; j++)
        {
            var concatenatedValue = new List<IItem>();
            foreach (var otbg in group)
            {
                var val = otbg.RetainedValues.Values[j - groupingValues.Length]!;
                var si = val.Iterate();
                for (var it = si.Next(); it is not null; it = si.Next())
                {
                    concatenatedValue.Add(it);
                }
            }
            context.SetLocalVariable(bindings[j].LocalSlotNumber, new SequenceExtent<IItem>(concatenatedValue));
        }
    }

    /// <summary>The key that decides which group a tuple belongs to.</summary>
    /// <param name="t">The tuple's grouping keys.</param>
    /// <param name="context">The dynamic context.</param>
    public TupleComparisonKey GetComparisonKey(FlworTuple<AtomicValue> t, IXPathContext context) =>
        new((t ?? throw new ArgumentNullException(nameof(t))).Values, _stringCollators,
            (context ?? throw new ArgumentNullException(nameof(context))).ImplicitTimezone);

    /// <summary>The grouping keys of a tuple, compared as <c>group by</c> compares them (with XPath 4.0's match keys, as the Java does).</summary>
    public sealed class TupleComparisonKey : IEquatable<TupleComparisonKey>
    {
        private readonly IAtomicMatchKey?[] _matchKeys;

        /// <summary>Makes the key.</summary>
        /// <param name="groupingValues">The grouping keys (null for an empty key).</param>
        /// <param name="collators">The collation for each.</param>
        /// <param name="implicitTimezone">The implicit timezone, in minutes.</param>
        public TupleComparisonKey(AtomicValue?[] groupingValues, IStringCollator[] collators, int implicitTimezone)
        {
            if (groupingValues is null)
            {
                throw new ArgumentNullException(nameof(groupingValues));
            }
            if (collators is null)
            {
                throw new ArgumentNullException(nameof(collators));
            }
            _matchKeys = new IAtomicMatchKey?[groupingValues.Length];
            for (var i = 0; i < groupingValues.Length; i++)
            {
                _matchKeys[i] = groupingValues[i]?.GetXPathMatchKey(collators[i], implicitTimezone, 40);
            }
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            var h = 0x77557755 ^ _matchKeys.Length;
            foreach (var k in _matchKeys)
            {
                h ^= k is null ? 0x70f0f0f0 : k.GetHashCode();
            }
            return h;
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) => Equals(obj as TupleComparisonKey);

        /// <inheritdoc/>
        public bool Equals(TupleComparisonKey? other)
        {
            if (other is null || _matchKeys.Length != other._matchKeys.Length)
            {
                return false;
            }
            for (var i = 0; i < _matchKeys.Length; i++)
            {
                if (!Equals(_matchKeys[i], other._matchKeys[i]))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("group-by");
        foreach (var o in RetainedTupleExpression.Operands())
        {
            var reference = (LocalVariableReference)o.ChildExpression;
            output.StartSubsidiaryElement("by");
            output.EmitAttribute("var", reference.DisplayName);
            output.EmitAttribute("slot", ((ILocalBinding)reference.Binding!).LocalSlotNumber);
            output.EndSubsidiaryElement();
        }
        output.EndElement();
    }
}
