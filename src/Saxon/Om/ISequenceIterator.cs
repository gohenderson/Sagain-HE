// Ported from net/sf/saxon/om/SequenceIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// An iterator over the items of a sequence. <see cref="Next"/> returns each item in turn,
/// then null at the end. (Java <c>SequenceIterator</c>.)
/// </summary>
/// <remarks>
/// <para>This is Saxon's own iterator, not <see cref="IEnumerator{T}"/>, because the rest of
/// Saxon asks iterators what more they can do by testing for other interfaces: whether they know
/// the sequence's length (<see cref="Expr.ILastPositionFinder"/>), can look ahead
/// (<see cref="Tree.Iter.ILookaheadIterator"/>), hold the whole sequence in memory
/// (<see cref="Tree.Iter.IGroundedIterator"/>) or can run backwards
/// (<see cref="Tree.Iter.IReversibleIterator"/>). For a .NET <c>foreach</c>, use
/// <see cref="SequenceTool.AsEnumerable(ISequenceIterator)"/>.</para>
/// <para>Java <c>close()</c> is <see cref="IDisposable.Dispose"/>, so <c>using</c> closes an
/// iterator. Closing is needed only when reading stops before the end: it lets the supplier
/// release what it holds (an open file, say). After disposing an iterator, don't call it
/// again.</para>
/// <para>The Java's <c>next()</c> throws an <c>UncheckedXPathException</c> wrapping an
/// <c>XPathException</c>; .NET has no checked exceptions, so here it throws the
/// <see cref="Trans.XPathException"/> itself.</para>
/// </remarks>
public interface ISequenceIterator : IDisposable
{
    /// <summary>
    /// The next item, or null at the end. Once it has returned null, don't call it again;
    /// Saxon's iterators keep returning null if you do.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the next item failed.</exception>
    IItem? Next();
}
