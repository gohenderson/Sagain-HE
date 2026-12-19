// Ported from net/sf/saxon/functions/hof/FilterFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// The function <c>fn:filter()</c>, a standard function in XQuery 3.0; it is extended in 4.0 so
/// that the callback function also has access to the current position in the sequence.
/// </summary>
internal class FilterFn : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(
            EvalFilter((IFunctionItem)arguments[1].Head()!, arguments[0].Iterate(), context));
    }

    private static ISequenceIterator EvalFilter(IFunctionItem function, ISequenceIterator basis, IXPathContext context)
    {
        switch (function.Arity)
        {
            case 0:
                {
                    var head = (BooleanValue?)DynamicCall(function, context).Head();
                    return head is not null && head.BoolValue ? basis : EmptyIterator.Instance;
                }
            case 1:
                return ItemMappingIterator.Filter(basis, item =>
                {
                    var head = (BooleanValue?)DynamicCall(function, context, item).Head();
                    return head is not null && head.BoolValue;
                });
            case 2:
                // New in 4.0, position() as a second argument
                return new PositionalFilterIterator(basis, (item, pos) =>
                {
                    var position = Int64Value.MakeIntegerValue(pos);
                    var head = (BooleanValue?)DynamicCall(function, context, item, position).Head();
                    return head is not null && head.BoolValue;
                });
            default:
                throw new XPathException("Unsupported arity " + function.Arity + " in fn:filter callback");
        }
    }

    /// <summary>An iterator over the items of another that satisfy a test of the item and its position.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: FilterFn.PositionalFilterIterator.")]
    public sealed class PositionalFilterIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _basis;
        private readonly Func<IItem, int, bool> _predicate;
        private int _position;

        /// <summary>Creates the iterator.</summary>
        /// <param name="basis">The items to filter.</param>
        /// <param name="predicate">The test of an item and its position (from 1).</param>
        public PositionalFilterIterator(ISequenceIterator basis, Func<IItem, int, bool> predicate)
        {
            _basis = basis ?? throw new ArgumentNullException(nameof(basis));
            _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        }

        /// <inheritdoc/>
        public IItem? Next()
        {
            IItem? nextIn;
            do
            {
                nextIn = _basis.Next();
                _position++;
            }
            while (nextIn is not null && !_predicate(nextIn, _position));
            return nextIn;
        }

        /// <inheritdoc/>
        public void Dispose() => _basis.Dispose();
    }
}
