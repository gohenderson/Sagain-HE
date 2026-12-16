// Ported from net/sf/saxon/expr/sort/MergeIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr.Sort;

/// <summary>
/// Merges two inputs of <c>xsl:merge</c> that are each in merge key order into one in that
/// order, taking from the first when the keys are equal.
/// </summary>
/// <remarks>The Java's is a sequence iterator over wrapped items (see <see cref="IMergeInputIterator"/>).</remarks>
internal sealed class MergeIterator : IMergeInputIterator
{
    private readonly IMergeInputIterator _e1;
    private readonly IMergeInputIterator _e2;
    private ItemWithMergeKeys? _nextItem1;
    private ItemWithMergeKeys? _nextItem2;
    private readonly IComparer<ItemWithMergeKeys> _comparer;

    /// <summary>Merges two inputs.</summary>
    /// <param name="p1">The first input.</param>
    /// <param name="p2">The second input.</param>
    /// <param name="comparer">How the merge keys compare.</param>
    public MergeIterator(IMergeInputIterator p1, IMergeInputIterator p2, IComparer<ItemWithMergeKeys> comparer)
    {
        _e1 = p1 ?? throw new ArgumentNullException(nameof(p1));
        _e2 = p2 ?? throw new ArgumentNullException(nameof(p2));
        _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
        _nextItem1 = _e1.Next();
        _nextItem2 = _e2.Next();
    }

    /// <summary>Whether there is another item.</summary>
    public bool HasNext => _nextItem1 is not null || _nextItem2 is not null;

    /// <inheritdoc/>
    public ItemWithMergeKeys? Next()
    {
        if (_nextItem1 is not null && _nextItem2 is not null)
        {
            int c;
            try
            {
                c = _comparer.Compare(_nextItem1, _nextItem2);
            }
            catch (InvalidCastException e)
            {
                var a1 = _nextItem1.SortKeyValues[0];
                var a2 = _nextItem2.SortKeyValues[0];
                string message;
                if (e.Message.StartsWith("Cannot compare", StringComparison.Ordinal))
                {
                    message = "Merge keys are non-comparable. " + e.Message;
                }
                else
                {
                    message = "Merge key values are of non-comparable types ("
                              + SaxonType.DisplayTypeName(a1.ItemAt(0)!)
                              + " and " + SaxonType.DisplayTypeName(a2.ItemAt(0)!) + ")";
                }
                throw new XPathException(message, "XTTE2230").AsTypeError();
            }
            if (c <= 0)
            {
                var current = _nextItem1;
                _nextItem1 = _e1.Next();
                return current;
            }
            else
            {
                var current = _nextItem2;
                _nextItem2 = _e2.Next();
                return current;
            }
        }
        if (_nextItem1 is not null)
        {
            var current = _nextItem1;
            _nextItem1 = _e1.Next();
            return current;
        }
        if (_nextItem2 is not null)
        {
            var current = _nextItem2;
            _nextItem2 = _e2.Next();
            return current;
        }
        return null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _e1.Dispose();
        _e2.Dispose();
    }
}
