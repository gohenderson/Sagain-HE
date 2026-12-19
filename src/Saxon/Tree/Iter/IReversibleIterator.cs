// Ported from net/sf/saxon/tree/iter/ReversibleIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator that can provide another iterator over the same items in reverse order. (Java
/// <c>ReversibleIterator</c>.)
/// </summary>
internal interface IReversibleIterator : ISequenceIterator
{
    /// <summary>
    /// A new iterator over the same items, last first. For an axis iterator, it's an axis
    /// iterator too.
    /// </summary>
    ISequenceIterator GetReverseIterator();
}
