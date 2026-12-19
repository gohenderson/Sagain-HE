// Ported from net/sf/saxon/functions/hof/ForEachPairFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// The function <c>fn:for-each-pair()</c> (formerly <c>fn:map-pairs()</c>), a standard function
/// in XQuery 3.0.
/// </summary>
internal class ForEachPairFn : SystemFunction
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
        var fnType = args[2].ItemType;
        return fnType is SpecificFunctionType sft ? sft.ResultType.PrimaryType : AnyItemType.Instance;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(EvalMapPairs(
            (IFunctionItem)arguments[2].Head()!, arguments[0].Iterate(), arguments[1].Iterate(), context));
    }

    private static PairMappingIterator EvalMapPairs(IFunctionItem function, ISequenceIterator seq0,
        ISequenceIterator seq1, IXPathContext context)
    {
        var triples = new PairedSequenceIterator(seq0, seq1, function.Arity);
        return new PairMappingIterator(triples, triple => DynamicCall(function, context, triple).Iterate());
    }

    /// <summary>
    /// Delivers pairs of items from two underlying iterators, read in parallel (with the position,
    /// for a function of arity 3). The Java wraps each pair in an <c>ObjectValue</c> item and maps
    /// it with a <c>MappingIterator</c>; here the pairs are arrays, mapped by <see cref="PairMappingIterator"/>.
    /// </summary>
    private sealed class PairedSequenceIterator : IDisposable
    {
        private readonly ISequenceIterator _seq0;
        private readonly ISequenceIterator _seq1;
        private readonly int _arity;
        private int _position;

        public PairedSequenceIterator(ISequenceIterator seq0, ISequenceIterator seq1, int arity)
        {
            _seq0 = seq0;
            _seq1 = seq1;
            _arity = arity;
        }

        public ISequence[]? Next()
        {
            var args = new ISequence[_arity];
            if (_arity > 0)
            {
                var i0 = _seq0.Next();
                if (i0 is null)
                {
                    Dispose();
                    return null;
                }
                args[0] = i0;
            }
            if (_arity > 1)
            {
                var i1 = _seq1.Next();
                if (i1 is null)
                {
                    Dispose();
                    return null;
                }
                args[1] = i1;
            }
            if (_arity > 2)
            {
                args[2] = new Int64Value(++_position);
            }
            return args;
        }

        public void Dispose()
        {
            _seq0.Dispose();
            _seq1.Dispose();
        }
    }

    /// <summary>Maps each pair to a sequence, and concatenates the results (as the Java's <c>MappingIterator</c> does).</summary>
    private sealed class PairMappingIterator : ISequenceIterator
    {
        private readonly PairedSequenceIterator _base;
        private readonly Func<ISequence[], ISequenceIterator> _action;
        private ISequenceIterator? _results;

        public PairMappingIterator(PairedSequenceIterator @base, Func<ISequence[], ISequenceIterator> action)
        {
            _base = @base;
            _action = action;
        }

        public IItem? Next()
        {
            while (true)
            {
                if (_results is not null)
                {
                    var nextItem = _results.Next();
                    if (nextItem is not null)
                    {
                        return nextItem;
                    }
                    _results = null;
                }
                var nextSource = _base.Next();
                if (nextSource is null)
                {
                    return null;
                }
                _results = _action(nextSource);
            }
        }

        public void Dispose()
        {
            _results?.Dispose();
            _base.Dispose();
        }
    }
}
