// Ported from net/sf/saxon/om/Sequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A value in the XDM data model: a sequence of zero or more items, possibly not yet
/// evaluated. (Java <c>Sequence</c>.)
/// </summary>
/// <remarks>
/// Some sequences (<see cref="LazySequence"/>, say) can be read only once; others evaluate
/// themselves again each time <see cref="Iterate"/> is called. A sequence of one item isn't
/// necessarily an <see cref="IItem"/>: call <see cref="Head"/> for the first item. .NET
/// Framework has no default interface methods, so the Java's defaults for
/// <see cref="Materialize"/> and <see cref="MakeRepeatable"/> are implemented by each class.
/// </remarks>
public interface ISequence
{
    /// <summary>The first item of the sequence, or null if it's empty.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    IItem? Head();

    /// <summary>An iterator over the items of the sequence.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    ISequenceIterator Iterate();

    /// <summary>
    /// The same items as a <see cref="IGroundedValue"/>, held in memory, which can be read
    /// without any further dynamic errors.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    IGroundedValue Materialize();

    /// <summary>
    /// An equivalent sequence that can be read more than once. This is not the same as
    /// materializing it: errors that haven't happened yet still wait until the items are read.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    ISequence MakeRepeatable();
}
