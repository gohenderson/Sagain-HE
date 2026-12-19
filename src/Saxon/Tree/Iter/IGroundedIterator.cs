// Ported from net/sf/saxon/tree/iter/GroundedIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over a sequence that is held in memory, which can therefore hand over the
/// whole sequence. (Java <c>GroundedIterator</c>.)
/// </summary>
/// <remarks>
/// An iterator over a <see cref="MemoSequence"/> counts as grounded too, because its sequence
/// is either in memory already or built while it's read; that's why materializing can fail.
/// .NET Framework has no default interface methods: classes that don't have a better way
/// implement <see cref="Materialize"/> as the Java's default does,
/// <c>SequenceExtent.From(this).Reduce()</c>.
/// </remarks>
internal interface IGroundedIterator : ISequenceIterator
{
    /// <summary>
    /// Whether the iterator really is grounded. Ask before calling <see cref="Materialize"/> or
    /// <see cref="GetResidue"/>: some iterators are grounded only sometimes (usually when they
    /// pass the work on to another iterator).
    /// </summary>
    bool IsActuallyGrounded { get; }

    /// <summary>
    /// The items not yet read, held in memory. Asking doesn't move the iterator.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the items failed.</exception>
    IGroundedValue GetResidue();

    /// <summary>
    /// All the items, held in memory. Call it only before reading: after that, whether the
    /// answer has every item or only those not yet read depends on the iterator, and so does
    /// whether it moves the iterator.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the items failed.</exception>
    IGroundedValue Materialize();
}
