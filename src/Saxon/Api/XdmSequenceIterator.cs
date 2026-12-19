// Ported from net/sf/saxon/s9api/XdmSequenceIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Api;

/// <summary>An enumerator over the items of a sequence, wrapping each as an <see cref="XdmItem"/>.</summary>
/// <remarks>
/// The Java's <c>Iterator</c> (with <c>hasNext()</c> and <c>next()</c>) is
/// <see cref="IEnumerator{T}"/>; <see cref="HasNext"/> is kept, as the sequence is read one item
/// ahead. Errors reading the sequence are thrown as <see cref="SaxonApiUncheckedException"/>.
/// </remarks>
/// <typeparam name="T">The kind of item.</typeparam>
public sealed class XdmSequenceIterator<T> : IEnumerator<T>
    where T : XdmItem
{
    private readonly ILookaheadIterator _base;
    private bool _closed;
    private T? _current;

    /// <summary>Wraps an iterator.</summary>
    /// <param name="base">The iterator.</param>
    internal XdmSequenceIterator(ISequenceIterator @base)
    {
        try
        {
            _base = LookaheadIteratorImpl.MakeLookaheadIterator(@base);
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    /// <summary>An enumerator over nodes.</summary>
    /// <param name="base">The iterator over the nodes.</param>
    internal static XdmSequenceIterator<XdmNode> OfNodes(ISequenceIterator @base) => new(@base);

    /// <summary>An enumerator over atomic values.</summary>
    /// <param name="base">The iterator over the values.</param>
    internal static XdmSequenceIterator<XdmAtomicValue> OfAtomicValues(ISequenceIterator @base) => new(@base);

    /// <summary>Whether there's another item.</summary>
    public bool HasNext => !_closed && _base.HasNext;

    /// <summary>The current item.</summary>
    public T Current => _current ?? throw new InvalidOperationException();

    object IEnumerator.Current => Current;

    /// <summary>Moves to the next item.</summary>
    public bool MoveNext()
    {
        if (_closed)
        {
            return false;
        }
        try
        {
            var it = _base.Next();
            if (it is null)
            {
                _current = null;
                return false;
            }
            _current = (T)XdmItem.WrapItem(it)!;
            return true;
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    /// <summary>Not supported: a sequence is read once.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <summary>Stops reading the sequence, releasing its resources.</summary>
    public void Close()
    {
        if (!_closed)
        {
            _closed = true;
            _base.Dispose();
        }
    }

    /// <summary>Same as <see cref="Close"/>.</summary>
    public void Dispose() => Close();
}
