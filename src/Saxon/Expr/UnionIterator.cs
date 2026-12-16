// Ported from net/sf/saxon/expr/UnionIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>
/// Merges several sequences of nodes, each in document order, into one in document order without
/// duplicates (the <c>union</c> operator).
/// </summary>
/// <remarks>The Java keeps the inputs in a <c>TreeSet</c>; the port uses a <see cref="SortedSet{T}"/>.</remarks>
internal class UnionIterator : ILookaheadIterator
{
    private sealed class Intake
    {
        public Intake(ISequenceIterator iter, IGNode nextNode)
        {
            Iter = iter;
            NextNode = nextNode;
        }

        public ISequenceIterator Iter { get; }

        public IGNode NextNode { get; }
    }

    private sealed class IntakeComparer : IComparer<Intake>
    {
        private readonly IComparer<IGNode> _itemOrderComparer;

        public IntakeComparer(IComparer<IGNode> itemOrderComparer)
        {
            _itemOrderComparer = itemOrderComparer;
        }

        public int Compare(Intake? x, Intake? y) => _itemOrderComparer.Compare(x!.NextNode, y!.NextNode);
    }

    private readonly SortedSet<Intake> _intakes;

    /// <summary>Creates the iterator.</summary>
    /// <param name="inputs">The inputs, each in document order.</param>
    /// <param name="comparer">The document-order comparer.</param>
    public UnionIterator(IEnumerable<ISequenceIterator> inputs, IComparer<IGNode> comparer)
    {
        if (inputs is null)
        {
            throw new ArgumentNullException(nameof(inputs));
        }
        _intakes = new SortedSet<Intake>(new IntakeComparer(comparer));
        foreach (var seq in inputs)
        {
            var next = (IGNode?)seq.Next();
            while (next is not null)
            {
                if (_intakes.Add(new Intake(seq, next)))
                {
                    break;
                }
                next = (IGNode?)seq.Next();
            }
        }
    }

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => _intakes.Count > 0;

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_intakes.Count == 0)
        {
            return null;
        }
        // take the first and remove it from the set
        var nextIntake = _intakes.Min!;
        _intakes.Remove(nextIntake);
        var iter = nextIntake.Iter;
        var nextNode = (IGNode?)iter.Next();
        while (nextNode is not null)
        {
            var added = false;
            if (!nextNode.Equals(nextIntake.NextNode))
            {
                added = _intakes.Add(new Intake(iter, nextNode));
            }
            if (added)
            {
                break;
            }
            nextNode = (IGNode?)iter.Next();
        }
        return nextIntake.NextNode;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var intake in _intakes)
        {
            intake.Iter.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
