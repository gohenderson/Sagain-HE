// Ported from net/sf/saxon/om/AtomicSequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// A sequence of atomic values, which can be enumerated as <see cref="AtomicValue"/>s. (Java
/// <c>AtomicSequence</c>.)
/// </summary>
internal interface IAtomicSequence : IGroundedValue, IEnumerable<AtomicValue>
{
    /// <summary>The first value, or null if the sequence is empty.</summary>
    new AtomicValue? Head();

    /// <summary>An iterator over the values.</summary>
    new IAtomicIterator Iterate();

    /// <summary>The value at a position counted from 0, or null if there is none.</summary>
    new AtomicValue? ItemAt(int n);

    /// <summary>The string value of the sequence: its values' string values, space-separated.</summary>
    new UnicodeString UnicodeStringValue { get; }

    /// <summary>The canonical lexical representation of the sequence.</summary>
    UnicodeString CanonicalLexicalRepresentation { get; }
}
