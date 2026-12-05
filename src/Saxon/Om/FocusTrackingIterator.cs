// Ported from net/sf/saxon/om/FocusTrackingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Tree.Iter;
using Saxon.Value;

namespace Saxon.Om;

/// <summary>
/// An iterator that keeps track of the focus (the current item and its position) for another
/// iterator that doesn't. (Java <c>FocusTrackingIterator</c>.)
/// </summary>
/// <remarks>
/// The other iterator must be at its start, and from then on be read only through this one.
/// Not yet ported: <c>getSiblingPosition</c>, which needs nodes.
/// </remarks>
public class FocusTrackingIterator : IFocusIterator, ILookaheadIterator, IGroundedIterator, ILastPositionFinder
{
    private int _last = -1;

    /// <summary>A focus over an iterator (Java <c>track</c>).</summary>
    public static FocusTrackingIterator Track(ISequenceIterator @base) => new(@base);

    /// <summary>A focus over an iterator, which must be at its start.</summary>
    public FocusTrackingIterator(ISequenceIterator @base)
    {
        UnderlyingIterator = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>
    /// The iterator underneath. <see cref="GetLength"/> may replace it with an iterator over the
    /// items not yet read.
    /// </summary>
    public ISequenceIterator UnderlyingIterator { get; private set; }

    /// <summary>The next item, or null at the end; it moves the focus.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the next item failed.</exception>
    public IItem? Next()
    {
        Current = UnderlyingIterator.Next();
        if (Current is null)
        {
            _last = Position;
            Position = -1;
        }
        else
        {
            Position++;
        }
        return Current;
    }

    /// <inheritdoc/>
    public IItem? Current { get; private set; }

    /// <summary>The position of the current item, from 1; 0 before the first and -1 after the end.</summary>
    public int Position { get; private set; }

    /// <summary>
    /// The number of items. Asking doesn't change what <see cref="Next"/>,
    /// <see cref="Position"/> and <see cref="HasNext"/> say, but may replace
    /// <see cref="UnderlyingIterator"/>.
    /// </summary>
    /// <exception cref="Trans.XPathException">Reading the sequence failed.</exception>
    public int GetLength()
    {
        if (_last == -1)
        {
            if (SequenceTool.SupportsGetLength(UnderlyingIterator))
            {
                _last = SequenceTool.GetLength(UnderlyingIterator);
            }
            if (_last == -1)
            {
                var residue = SequenceExtent.MakeResidue(UnderlyingIterator);
                _last = Position + residue.Length;
                UnderlyingIterator = residue.Iterate();
            }
        }
        return _last;
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>Whether the iterator underneath can look ahead.</summary>
    public bool SupportsHasNext => UnderlyingIterator is ILookaheadIterator la && la.SupportsHasNext;

    /// <summary>Whether there are more items.</summary>
    /// <exception cref="InvalidCastException">The iterator underneath can't look ahead.</exception>
    public bool HasNext => ((ILookaheadIterator)UnderlyingIterator).HasNext;

    /// <summary>All the items of the iterator underneath.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the items failed.</exception>
    public IGroundedValue Materialize() => SequenceTool.ToGroundedValue(UnderlyingIterator);

    /// <summary>The items not yet read, read now.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the items failed.</exception>
    public IGroundedValue GetResidue() => SequenceExtent.From(this);

    /// <summary>Closes the iterator underneath.</summary>
    public void Dispose()
    {
        UnderlyingIterator.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Whether the iterator underneath is grounded.</summary>
    public bool IsActuallyGrounded => UnderlyingIterator is IGroundedIterator gi && gi.IsActuallyGrounded;
}
