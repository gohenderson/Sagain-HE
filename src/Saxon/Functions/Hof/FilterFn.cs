// Ported from net/sf/saxon/functions/hof/FilterFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Functions.Hof;

/// <summary>
/// In part: the function <c>fn:filter()</c>. Only its iterator, which <c>fn:remove()</c> uses,
/// is ported; the function itself comes with higher-order functions.
/// </summary>
public static class FilterFn
{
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
