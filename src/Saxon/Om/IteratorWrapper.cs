// Ported from net/sf/saxon/om/IteratorWrapper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A sequence iterator over a .NET enumerator of items. (Java <c>IteratorWrapper</c>, over a
/// Java <c>Iterator</c>.)
/// </summary>
public class IteratorWrapper : ISequenceIterator
{
    private readonly IEnumerator<IItem> _iterator;

    /// <summary>An iterator over the items an enumerator delivers.</summary>
    public IteratorWrapper(IEnumerator<IItem> iterator)
    {
        _iterator = iterator ?? throw new ArgumentNullException(nameof(iterator));
    }

    /// <summary>The enumerator's next item, or null at the end.</summary>
    public IItem? Next() => _iterator.MoveNext() ? _iterator.Current : null;

    /// <summary>Disposes of the enumerator (the Java's iterator needs nothing).</summary>
    public void Dispose()
    {
        _iterator.Dispose();
        GC.SuppressFinalize(this);
    }
}
