// Ported from net/sf/saxon/tree/iter/UntypedAtomizingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over the atomized values of items that each atomize to exactly one atomic
/// value, such as untyped nodes. (Java <c>UntypedAtomizingIterator</c>.)
/// </summary>
internal class UntypedAtomizingIterator : IAtomicIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _base;

    /// <summary>An iterator over the atomized values of <paramref name="base"/>'s items.</summary>
    public UntypedAtomizingIterator(ISequenceIterator @base)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>The next atomic value, or null at the end.</summary>
    /// <exception cref="Trans.XPathException">The item can't be atomized.</exception>
    public AtomicValue? Next()
    {
        var nextSource = _base.Next();
        return nextSource is null ? null : (AtomicValue)nextSource.Atomize();
    }

    IItem? ISequenceIterator.Next() => Next();

    /// <summary>Closes the other iterator.</summary>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Whether the other iterator knows its length.</summary>
    public bool SupportsGetLength => SequenceTool.SupportsGetLength(_base);

    /// <summary>The other iterator's length.</summary>
    public int GetLength() => SequenceTool.GetLength(_base);

    /// <summary>Whether the other iterator can look ahead.</summary>
    public bool SupportsHasNext => _base is ILookaheadIterator la && la.SupportsHasNext;

    /// <summary>Whether the other iterator has more items.</summary>
    public bool HasNext => ((ILookaheadIterator)_base).HasNext;
}
