// Ported from net/sf/saxon/functions/Reverse.java (reverseIterator, getReverseIterator and ReverseListIterator) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Tree.Iter;

namespace Saxon.Functions;

/// <summary>The XPath function <c>reverse()</c>.</summary>
/// <remarks>
/// Only <see cref="ReverseIterator"/> and <see cref="GetReverseIterator"/> are ported so far; the function itself needs <c>expr</c>.
/// </remarks>
public static class Reverse
{
    /// <summary>An iterator over the items of a list, last first.</summary>
    public static ISequenceIterator ReverseIterator<T>(IReadOnlyList<T> list)
        where T : class, IItem =>
        new ReverseListIterator<T>(list);

    /// <summary>
    /// An iterator over the remaining items of <paramref name="forwards"/>, last first: the
    /// iterator's own reverse if it's an <see cref="IReversibleIterator"/>, otherwise its items
    /// read into memory first.
    /// </summary>
    /// <param name="forwards">The iterator.</param>
    public static ISequenceIterator GetReverseIterator(ISequenceIterator forwards) =>
        forwards is IReversibleIterator r
            ? r.GetReverseIterator()
            : Value.SequenceExtent.From(forwards).ReverseIterate();
}

/// <summary>An iterator over the items of a list, last first. (Java <c>Reverse.ReverseListIterator</c>.)</summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class ReverseListIterator<T> : ILastPositionFinder, IReversibleIterator
    where T : class, IItem
{
    private readonly IReadOnlyList<T> _list;
    private int _index;

    /// <summary>An iterator over the list's items, last first.</summary>
    public ReverseListIterator(IReadOnlyList<T> list)
    {
        _list = list ?? throw new ArgumentNullException(nameof(list));
        _index = list.Count;
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of items in the list.</summary>
    public int GetLength() => _list.Count;

    /// <summary>The previous item of the list, or null at its start.</summary>
    public IItem? Next() => _index > 0 ? _list[--_index] : null;

    /// <summary>An iterator over the list in its own order.</summary>
    public ISequenceIterator GetReverseIterator() => new ListIterator<T>(_list);

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
