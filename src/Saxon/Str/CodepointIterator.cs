// Ported from net/sf/saxon/str/CodepointIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Str;

/// <summary>
/// An iterator over code points as xs:integer values. (Java <c>CodepointIterator</c>, over an
/// <c>IntIterator</c>; here over an <see cref="IEnumerable{T}"/> of <see cref="int"/>, such as
/// <see cref="UnicodeString.CodePoints"/>.)
/// </summary>
internal sealed class CodepointIterator : IAtomicIterator
{
    private readonly IEnumerator<int> _codepoints;

    /// <summary>An iterator over code points.</summary>
    public CodepointIterator(IEnumerable<int> codepoints)
    {
        _codepoints = (codepoints ?? throw new ArgumentNullException(nameof(codepoints))).GetEnumerator();
    }

    /// <summary>The next code point as an xs:integer, or null at the end.</summary>
    public AtomicValue? Next() => _codepoints.MoveNext() ? new Int64Value(_codepoints.Current) : null;

    IItem? ISequenceIterator.Next() => Next();

    /// <summary>Releases the code points' enumerator.</summary>
    public void Dispose() => _codepoints.Dispose();
}
