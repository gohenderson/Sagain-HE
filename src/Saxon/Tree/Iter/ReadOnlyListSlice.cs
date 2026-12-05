// New in the port: a read-only view of part of a list, as Java's List.subList() gives.
// .NET has no list views; Saxon takes sublists of sequences without copying them.
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Tree.Iter;

/// <summary>
/// A read-only view of some items of a list, from a position, without copying them (Java <c>List.subList()</c>). A slice of a slice looks at the original
/// list.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class ReadOnlyListSlice<T> : IReadOnlyList<T>
{
    private readonly IReadOnlyList<T> _list;
    private readonly int _start;

    public ReadOnlyListSlice(IReadOnlyList<T> list, int start, int count)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (start < 0 || count < 0 || start > list.Count - count)
        {
            throw new ArgumentOutOfRangeException(nameof(start), "Slice " + start + " for " + count + " of a list of " + list.Count);
        }
        if (list is ReadOnlyListSlice<T> slice)
        {
            _list = slice._list;
            _start = slice._start + start;
        }
        else
        {
            _list = list;
            _start = start;
        }
        Count = count;
    }

    public int Count { get; }

    public T this[int index] =>
        index >= 0 && index < Count ? _list[_start + index] : throw new ArgumentOutOfRangeException(nameof(index));

    public IEnumerator<T> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
        {
            yield return _list[_start + i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
