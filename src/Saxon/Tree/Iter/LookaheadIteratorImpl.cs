// Ported from net/sf/saxon/tree/iter/LookaheadIteratorImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator that adds look-ahead to another by reading one item ahead. (Java
/// <c>LookaheadIteratorImpl</c>.)
/// </summary>
internal sealed class LookaheadIteratorImpl : ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private IItem? _next;

    private LookaheadIteratorImpl(ISequenceIterator @base)
    {
        _base = @base;
        _next = @base.Next();
    }

    /// <summary>
    /// An iterator over the same items that can look ahead: the iterator itself if it can
    /// already, otherwise one that reads its first item now.
    /// </summary>
    /// <exception cref="Trans.XPathException">Reading the first item failed.</exception>
    public static ILookaheadIterator MakeLookaheadIterator(ISequenceIterator @base)
    {
        if (@base is null)
        {
            throw new ArgumentNullException(nameof(@base));
        }
        if (@base is ILookaheadIterator la && la.SupportsHasNext)
        {
            return la;
        }
        return new LookaheadIteratorImpl(@base);
    }

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there are more items.</summary>
    public bool HasNext => _next is not null;

    /// <summary>The next item, or null at the end.</summary>
    public IItem? Next()
    {
        var current = _next;
        if (_next is not null)
        {
            _next = _base.Next();
        }
        return current;
    }

    /// <summary>Closes the other iterator.</summary>
    public void Dispose() => _base.Dispose();
}
