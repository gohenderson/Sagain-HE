// Ported from net/sf/saxon/tree/iter/ArrayIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over a slice of an array of items. (Java <c>ArrayIterator</c>; the concrete
/// class is <see cref="ArrayIterator{T}"/>, Java <c>ArrayIterator.Of</c>.)
/// </summary>
internal abstract class ArrayIterator : IFocusIterator, ILastPositionFinder, ILookaheadIterator,
    IGroundedIterator, IReversibleIterator
{
    /// <summary>The position in the array of the next item to read, counting from 0.</summary>
    protected int Index { get; set; }

    /// <summary>The position in the array of the first item, counting from 0.</summary>
    protected int Start { get; set; }

    /// <summary>The position in the array after the last item, counting from 0.</summary>
    protected int End { get; set; }

    /// <summary>
    /// An iterator over part of this one's items: from position <paramref name="min"/> to
    /// <paramref name="max"/>, counting from 1 within this iterator's slice
    /// (<see cref="int.MaxValue"/> for the rest).
    /// </summary>
    public abstract ISequenceIterator MakeSliceIterator(int min, int max);

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>The number of items read so far (one more than that after the end, as in the Java).</summary>
    public int Position => Index - Start;

    /// <summary>The number of items in the slice.</summary>
    public virtual int GetLength() => End - Start;

    /// <inheritdoc/>
    public abstract IItem? Next();

    /// <inheritdoc/>
    public abstract IItem? Current { get; }

    /// <inheritdoc/>
    public abstract bool SupportsGetLength { get; }

    /// <inheritdoc/>
    public abstract bool HasNext { get; }

    /// <inheritdoc/>
    public abstract IGroundedValue GetResidue();

    /// <inheritdoc/>
    public abstract IGroundedValue Materialize();

    /// <inheritdoc/>
    public abstract ISequenceIterator GetReverseIterator();

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}

/// <summary>An iterator over a slice of an array of items. (Java <c>ArrayIterator.Of</c>.)</summary>
/// <remarks>
/// <see cref="GetResidue"/> gives the items not yet read; the Java counts the start of the
/// slice twice, and fails after the end (SAXON-BUGS.md).
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
internal class ArrayIterator<T> : ArrayIterator
    where T : class, IItem
{
    /// <summary>An iterator over all the items of an array, which it holds without copying.</summary>
    public ArrayIterator(T[] items)
    {
        Items = items ?? throw new ArgumentNullException(nameof(items));
        Start = 0;
        End = items.Length;
        Index = 0;
    }

    /// <summary>
    /// An iterator over the items of an array from <paramref name="start"/> up to (not
    /// including) <paramref name="end"/>, counting from 0.
    /// </summary>
    public ArrayIterator(T[] items, int start, int end)
    {
        Items = items ?? throw new ArgumentNullException(nameof(items));
        End = end;
        Start = start;
        Index = start;
    }

    /// <summary>The array.</summary>
    protected T[] Items { get; }

    /// <inheritdoc/>
    public override ISequenceIterator MakeSliceIterator(int min, int max)
    {
        var items = Items;
        var currentStart = StartPosition;
        var currentEnd = EndPosition;
        if (min < 1)
        {
            min = 1;
        }
        var newStart = currentStart + (min - 1);
        if (newStart < currentStart)
        {
            newStart = currentStart;
        }
        var newEnd = max == int.MaxValue ? currentEnd : newStart + max - min + 1;
        if (newEnd > currentEnd)
        {
            newEnd = currentEnd;
        }
        if (newEnd <= newStart)
        {
            return EmptyIterator.Instance;
        }
        return new ArrayIterator<T>(items, newStart, newEnd);
    }

    /// <inheritdoc/>
    public override bool HasNext => Index < End;

    /// <inheritdoc/>
    public override IItem? Next()
    {
        if (Index >= End)
        {
            Index = End + 1;
            return null;
        }
        return Items[Index++];
    }

    /// <inheritdoc/>
    public override IItem? Current => Index > Start && Index <= End ? Items[Index - 1] : null;

    /// <inheritdoc/>
    public override bool SupportsGetLength => true;

    /// <inheritdoc/>
    public override int GetLength() => End - Start;

    /// <summary>The array (Java <c>getArray()</c>).</summary>
    public ReadOnlySpan<T> Array => Items;

    /// <summary>The position in the array of the first item, counting from 0.</summary>
    public int StartPosition => Start;

    /// <summary>The position in the array after the last item, counting from 0.</summary>
    public int EndPosition => End;

    /// <summary>All the items of the slice.</summary>
    public override IGroundedValue Materialize()
    {
        SequenceExtent<T> seq;
        if (Start == 0 && End == Items.Length)
        {
            seq = new SequenceExtent<T>(Items);
        }
        else
        {
            seq = new SequenceExtent<T>(new ReadOnlyListSlice<T>(Items, Start, End - Start));
        }
        return seq.Reduce();
    }

    /// <summary>The items not yet read.</summary>
    public override IGroundedValue GetResidue()
    {
        SequenceExtent<T> seq;
        if (Start == 0 && Index == 0 && End == Items.Length)
        {
            seq = new SequenceExtent<T>(Items);
        }
        else
        {
            var from = Math.Min(Index, End);
            seq = new SequenceExtent<T>(new ReadOnlyListSlice<T>(Items, from, End - from));
        }
        return seq.Reduce();
    }

    /// <summary>An iterator over the slice's items, last first.</summary>
    public override ISequenceIterator GetReverseIterator()
    {
        if (Start == 0 && End == Items.Length)
        {
            return Reverse.ReverseIterator(Items);
        }
        return Reverse.ReverseIterator(new ReadOnlyListSlice<T>(Items, Start, End - Start));
    }
}
