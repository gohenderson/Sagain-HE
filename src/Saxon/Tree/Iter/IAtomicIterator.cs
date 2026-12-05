// Ported from net/sf/saxon/tree/iter/AtomicIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Value;

namespace Saxon.Tree.Iter;

/// <summary>An iterator over atomic values. (Java <c>AtomicIterator</c>.)</summary>
public interface IAtomicIterator : ISequenceIterator
{
    /// <summary>The next atomic value, or null at the end.</summary>
    new AtomicValue? Next();
}
