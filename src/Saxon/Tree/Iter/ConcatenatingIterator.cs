// Ported from net/sf/saxon/tree/iter/ConcatenatingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over the items of one iterator followed by those of another. (Java
/// <c>ConcatenatingIterator</c>.)
/// </summary>
internal class ConcatenatingIterator : ISequenceIterator
{
    private readonly ISequenceIterator _first;
    private readonly ISequenceIterator _second;
    private ISequenceIterator _active;

    /// <summary>An iterator over the first iterator's items, then the second's.</summary>
    public ConcatenatingIterator(ISequenceIterator first, ISequenceIterator second)
    {
        _first = first ?? throw new ArgumentNullException(nameof(first));
        _second = second ?? throw new ArgumentNullException(nameof(second));
        _active = first;
    }

    /// <summary>The next item, or null at the end.</summary>
    public IItem? Next()
    {
        var n = _active.Next();
        if (n is null && _active == _first)
        {
            _active = _second;
            n = _second.Next();
        }
        return n;
    }

    /// <summary>Closes both iterators.</summary>
    public void Dispose()
    {
        _first.Dispose();
        _second.Dispose();
        GC.SuppressFinalize(this);
    }
}
