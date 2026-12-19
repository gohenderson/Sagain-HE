// Ported from net/sf/saxon/tree/iter/ListIterator.java (Saxon-HE 13.1).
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
/// An iterator over a list of items. (Java <c>ListIterator.Of</c>; the Java's abstract
/// <c>ListIterator</c> above it adds nothing that needs a class of its own.)
/// </summary>
/// <remarks>
/// <see cref="Current"/> is null before the first item and after the end, as
/// <see cref="IFocusIterator.Current"/> says; the Java throws before the first item and keeps
/// the last item after the end (SAXON-BUGS.md).
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
internal class ListIterator<T> : IFocusIterator, ILastPositionFinder, ILookaheadIterator,
    IGroundedIterator, IReversibleIterator
    where T : class, IItem
{
    private int _index;

    /// <summary>An iterator over the items of a list, which it holds without copying.</summary>
    public ListIterator(IReadOnlyList<T> list)
    {
        List = list ?? throw new ArgumentNullException(nameof(list));
    }

    /// <summary>The list.</summary>
    protected IReadOnlyList<T> List { get; }

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there are items still to read.</summary>
    public bool HasNext => _index < List.Count;

    /// <summary>The next item, or null at the end.</summary>
    public IItem? Next()
    {
        if (_index >= List.Count)
        {
            _index = List.Count + 1;
            return null;
        }
        return List[_index++];
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of items in the list.</summary>
    public int GetLength() => List.Count;

    /// <summary>The item last read: null before the first and after the end.</summary>
    public IItem? Current => _index > 0 && _index <= List.Count ? List[_index - 1] : null;

    /// <summary>The number of items read so far.</summary>
    /// <remarks>At the end it stays at the number of items, as in the Java.</remarks>
    public int Position => Math.Min(_index, List.Count);

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>All the items, as a <see cref="SequenceExtent{T}"/>.</summary>
    public IGroundedValue Materialize() => new SequenceExtent<T>(List);

    /// <summary>The items not yet read, as a <see cref="SequenceExtent{T}"/>.</summary>
    public IGroundedValue GetResidue()
    {
        var l2 = List;
        if (_index != 0)
        {
            var start = Math.Min(_index, List.Count);
            l2 = new ReadOnlyListSlice<T>(l2, start, List.Count - start);
        }
        return new SequenceExtent<T>(l2);
    }

    /// <summary>An iterator over all the items, last first.</summary>
    public ISequenceIterator GetReverseIterator() => Reverse.ReverseIterator(List);

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}

/// <summary>An iterator over a list of atomic values. (Java <c>ListIterator.OfAtomic</c>.)</summary>
/// <typeparam name="T">The type of the values.</typeparam>
internal class AtomicListIterator<T> : ListIterator<T>, IAtomicIterator
    where T : AtomicValue
{
    /// <summary>An iterator over the values of a list, which it holds without copying.</summary>
    public AtomicListIterator(IReadOnlyList<T> list)
        : base(list)
    {
    }

    /// <summary>The next value, or null at the end.</summary>
    public new AtomicValue? Next() => (AtomicValue?)base.Next();
}
