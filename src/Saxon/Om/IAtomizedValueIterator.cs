// Ported from net/sf/saxon/om/AtomizedValueIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// An iterator that can deliver the atomized values of its items without making the items
/// themselves (nodes of a tiny tree, say). (Java <c>AtomizedValueIterator</c>.)
/// </summary>
public interface IAtomizedValueIterator : ISequenceIterator
{
    /// <summary>The atomized value of the next item, or null at the end.</summary>
    /// <exception cref="Trans.XPathException">Reading or atomizing the next item failed.</exception>
    IAtomicSequence? NextAtomizedValue();
}
