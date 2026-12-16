// Ported from net/sf/saxon/expr/IntersectionIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// The nodes in both of two sequences, each in document order (the <c>intersect</c> operator).
/// </summary>
internal class IntersectionIterator : ISequenceIterator
{
    private readonly ISequenceIterator _e1;
    private readonly ISequenceIterator _e2;
    private readonly IComparer<IGNode> _comparer;
    private IGNode? _nextNode1;
    private IGNode? _nextNode2;

    /// <summary>Creates the iterator.</summary>
    /// <param name="p1">The first sequence, in document order.</param>
    /// <param name="p2">The second sequence, in document order.</param>
    /// <param name="comparer">The document-order comparer.</param>
    public IntersectionIterator(ISequenceIterator p1, ISequenceIterator p2, IComparer<IGNode> comparer)
    {
        _e1 = p1 ?? throw new ArgumentNullException(nameof(p1));
        _e2 = p2 ?? throw new ArgumentNullException(nameof(p2));
        _comparer = comparer;
        _nextNode1 = (IGNode?)_e1.Next();
        _nextNode2 = (IGNode?)_e2.Next();
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_nextNode1 is null)
        {
            _e2.Dispose();
            return null;
        }
        if (_nextNode2 is null)
        {
            _e1.Dispose();
            return null;
        }
        while (_nextNode1 is not null && _nextNode2 is not null)
        {
            var c = _comparer.Compare(_nextNode1, _nextNode2);
            if (c < 0)
            {
                _nextNode1 = (IGNode?)_e1.Next();
            }
            else if (c > 0)
            {
                _nextNode2 = (IGNode?)_e2.Next();
            }
            else
            {
                // the nodes are the same
                var current = _nextNode2;
                _nextNode2 = (IGNode?)_e2.Next();
                _nextNode1 = (IGNode?)_e1.Next();
                return current;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _e1.Dispose();
        _e2.Dispose();
        GC.SuppressFinalize(this);
    }
}
