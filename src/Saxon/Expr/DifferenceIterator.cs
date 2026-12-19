// Ported from net/sf/saxon/expr/DifferenceIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// The nodes in the first of two sequences but not the second, each in document order (the
/// <c>except</c> operator).
/// </summary>
internal class DifferenceIterator : ISequenceIterator
{
    private readonly ISequenceIterator _p1;
    private readonly ISequenceIterator _p2;
    private readonly IComparer<IGNode> _comparer;
    private IGNode? _nextNode1;
    private IGNode? _nextNode2;

    /// <summary>Creates the iterator.</summary>
    /// <param name="p1">The first sequence, in document order.</param>
    /// <param name="p2">The second sequence, in document order.</param>
    /// <param name="comparer">The document-order comparer.</param>
    public DifferenceIterator(ISequenceIterator p1, ISequenceIterator p2, IComparer<IGNode> comparer)
    {
        _p1 = p1 ?? throw new ArgumentNullException(nameof(p1));
        _p2 = p2 ?? throw new ArgumentNullException(nameof(p2));
        _comparer = comparer;
        _nextNode1 = (IGNode?)_p1.Next();
        _nextNode2 = (IGNode?)_p2.Next();
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        while (true)
        {
            if (_nextNode1 is null)
            {
                _p2.Dispose();
                return null;
            }
            if (_nextNode2 is null)
            {
                return Deliver();
            }
            var c = _comparer.Compare(_nextNode1, _nextNode2);
            if (c < 0)
            {
                // p1 is lower
                return Deliver();
            }
            if (c > 0)
            {
                // p1 is higher
                _nextNode2 = (IGNode?)_p2.Next();
                if (_nextNode2 is null)
                {
                    return Deliver();
                }
            }
            else
            {
                // the nodes are the same
                _nextNode2 = (IGNode?)_p2.Next();
                _nextNode1 = (IGNode?)_p1.Next();
            }
        }
    }

    private IGNode? Deliver()
    {
        var current = _nextNode1;
        _nextNode1 = (IGNode?)_p1.Next();
        return current;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _p1.Dispose();
        _p2.Dispose();
        GC.SuppressFinalize(this);
    }
}
