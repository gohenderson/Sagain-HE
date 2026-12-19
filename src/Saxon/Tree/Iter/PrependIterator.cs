// Ported from net/sf/saxon/tree/iter/PrependIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over one item followed by the items of another iterator. (Java
/// <c>PrependIterator</c>.)
/// </summary>
internal class PrependIterator : ISequenceIterator
{
    private readonly ISequenceIterator _base;
    private IItem? _start;

    /// <summary>An iterator over <paramref name="start"/>, then the items of <paramref name="base"/>.</summary>
    public PrependIterator(IItem start, ISequenceIterator @base)
    {
        _start = start;
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>The next item, or null at the end.</summary>
    public IItem? Next()
    {
        if (_start is not null)
        {
            var temp = _start;
            _start = null;
            return temp;
        }
        return _base.Next();
    }

    /// <summary>Closes the other iterator.</summary>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
