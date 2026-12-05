// Ported from net/sf/saxon/ma/zeno/ZenoChainIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Ma.Zeno;

/// <summary>
/// An enumerator over the items of a <see cref="ZenoChain{T}"/>, which can also say whether
/// there are more (<see cref="HasNext"/>). (Java <c>ZenoChainIterator</c>, a Java
/// <c>Iterator</c>.)
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class ZenoChainIterator<T> : IEnumerator<T>
{
    private readonly List<List<T>> _masterList;
    private int _majorIndex;
    private int _minorIndex;
    private T _current = default!;

    internal ZenoChainIterator(List<List<T>> masterList)
    {
        _masterList = masterList;
    }

    /// <summary>Whether there are more items.</summary>
    public bool HasNext => _majorIndex < _masterList.Count && _minorIndex < _masterList[_majorIndex].Count;

    /// <summary>The next item; call it only when <see cref="HasNext"/> is true.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There are no more items.</exception>
    public T Next()
    {
        var currentSegment = _masterList[_majorIndex];
        var result = currentSegment[_minorIndex];
        if (++_minorIndex >= currentSegment.Count)
        {
            _majorIndex++;
            _minorIndex = 0;
        }
        return result;
    }

    /// <inheritdoc/>
    public T Current => _current;

    object? IEnumerator.Current => _current;

    /// <inheritdoc/>
    public bool MoveNext()
    {
        if (!HasNext)
        {
            return false;
        }
        _current = Next();
        return true;
    }

    /// <summary>Not supported, as for most .NET enumerators.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Reset() => throw new NotSupportedException();

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
