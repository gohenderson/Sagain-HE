// Ported from net/sf/saxon/tree/iter/LookaheadIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator that can say whether there are more items to come. (Java
/// <c>LookaheadIterator</c>.)
/// </summary>
internal interface ILookaheadIterator : ISequenceIterator
{
    /// <summary>
    /// Whether <see cref="HasNext"/> can be used. Ask first: some iterators can look ahead only
    /// sometimes (usually because they pass the question on to another iterator).
    /// </summary>
    bool SupportsHasNext { get; }

    /// <summary>
    /// Whether there are more items. Asking doesn't move the iterator, and there's no need to
    /// ask before calling <see cref="ISequenceIterator.Next"/>. Use it only when
    /// <see cref="SupportsHasNext"/> is true.
    /// </summary>
    bool HasNext { get; }
}
