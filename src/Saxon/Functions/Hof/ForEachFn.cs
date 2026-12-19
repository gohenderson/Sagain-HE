// Ported from net/sf/saxon/functions/hof/ForEachFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>The function <c>fn:for-each()</c>, a standard function from XQuery 3.0.</summary>
internal class ForEachFn : SystemFunction
{
    /// <summary>The result item type: the result item type of the function argument, where known.</summary>
    /// <param name="args">The actual arguments.</param>
    public override IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        // Item type of the result is the same as the result item type of the function
        var fnType = args[1].ItemType;
        return fnType is SpecificFunctionType sft ? sft.ResultType.PrimaryType : AnyItemType.Instance;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(
            EvalMap((IFunctionItem)arguments[1].Head()!, arguments[0].Iterate(), context));
    }

    private static ISequenceIterator EvalMap(IFunctionItem function, ISequenceIterator @base, IXPathContext context)
    {
        switch (function.Arity)
        {
            case 0:
                var count = Count.CountItems(@base);
                var val = function.Call(context, []).Materialize();
                return new RepeatingIterator(val, count);
            case 1:
                return MappingIterator.Map(@base, item => DynamicCall(function, context, item).Iterate());
            case 2:
                return new PositionalMappingIterator(@base,
                    (item, pos) => DynamicCall(function, context, item, Int64Value.MakeIntegerValue(pos)));
            default:
                throw new XPathException("Wrong arity for fn:for-each callback");
        }
    }

    /// <summary>Applies a function of an item and its position (from 1) to each item of a sequence, and concatenates the results.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: ForEachFn.PositionalMappingIterator.")]
    public sealed class PositionalMappingIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _base;
        private readonly Func<IItem, int, ISequence> _action;
        private ISequenceIterator? _results;
        private int _position;

        /// <summary>Creates the iterator.</summary>
        /// <param name="base">The base iterator.</param>
        /// <param name="action">The mapping function, from an item and its position to a sequence.</param>
        public PositionalMappingIterator(ISequenceIterator @base, Func<IItem, int, ISequence> action)
        {
            _base = @base ?? throw new ArgumentNullException(nameof(@base));
            _action = action ?? throw new ArgumentNullException(nameof(action));
        }

        /// <inheritdoc/>
        public IItem? Next()
        {
            IItem? nextItem;
            while (true)
            {
                if (_results is not null)
                {
                    nextItem = _results.Next();
                    if (nextItem is not null)
                    {
                        break;
                    }
                    _results = null;
                }
                var nextSource = _base.Next();
                _position++;
                if (nextSource is not null)
                {
                    // Call the supplied mapping function
                    var obj = _action(nextSource, _position).Iterate();
                    _results = obj;
                    nextItem = _results.Next();
                    if (nextItem is null)
                    {
                        _results = null;
                    }
                    else
                    {
                        break;
                    }
                    // now go round the loop to get the next item from the base sequence
                }
                else
                {
                    _results = null;
                    return null;
                }
            }
            return nextItem;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _results?.Dispose();
            _base.Dispose();
        }
    }

    /// <summary>Delivers a value a number of times over.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: ForEachFn.RepeatingIterator.")]
    public sealed class RepeatingIterator : AbstractBlockIterator
    {
        private readonly IGroundedValue _baseValue;

        /// <summary>Creates the iterator.</summary>
        /// <param name="baseValue">The value to repeat.</param>
        /// <param name="count">How many times to repeat it.</param>
        public RepeatingIterator(IGroundedValue baseValue, int count)
            : base(count) => _baseValue = baseValue ?? throw new ArgumentNullException(nameof(baseValue));

        /// <inheritdoc/>
        public override ISequenceIterator GetNthChildIterator(int n) => _baseValue.Iterate();
    }
}
