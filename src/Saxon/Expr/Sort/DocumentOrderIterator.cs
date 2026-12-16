// Ported from net/sf/saxon/expr/sort/DocumentOrderIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Expr.Sort;

/// <summary>Delivers the nodes of a sequence in document order, without duplicates.</summary>
internal sealed class DocumentOrderIterator : ISequenceIterator
{
    private readonly ListIterator<IGNode> _iterator;
    private IGNode? _current;

    /// <summary>Reads the whole input and sorts it.</summary>
    /// <param name="base">The input.</param>
    /// <param name="comparer">The order to sort into.</param>
    /// <exception cref="XPathException">An item isn't a node (XPTY0004).</exception>
    public DocumentOrderIterator(ISequenceIterator @base, IComparer<IGNode> comparer)
    {
        if (@base is null)
        {
            throw new ArgumentNullException(nameof(@base));
        }
        var len = SequenceTool.SupportsGetLength(@base) ? SequenceTool.GetLength(@base) : 50;
        var sequence = new List<IGNode>(len);
        SequenceTool.Supply(@base, item =>
        {
            if (item is IGNode node)
            {
                sequence.Add(node);
            }
            else
            {
                throw new XPathException("Item in input for sorting is not a node: " + Err.Depict(item), "XPTY0004");
            }
        });
        if (sequence.Count > 1)
        {
            // The Java's List.sort takes advantage of runs already in order, as NodeRunSort
            // does (List.Sort doesn't); NodeRunSort also drops duplicates, which Next would.
            sequence = NodeRunSort.SortDistinct(sequence, comparer);
        }
        _iterator = new ListIterator<IGNode>(sequence);
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        while (true)
        {
            var next = (IGNode?)_iterator.Next();
            if (next is null)
            {
                _current = null;
                return null;
            }
            if (!next.Equals(_current))
            {
                _current = next;
                return _current;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _iterator.Dispose();
}
