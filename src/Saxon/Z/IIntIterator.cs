// Ported from net/sf/saxon/z/IntIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>
/// An iterator over ints, as Java's <c>hasNext()</c> and <c>next()</c>. The regular expression
/// engine (<c>Saxon.Regex</c>) iterates over match positions with it, because its
/// iterators do work, and record captured groups, in <see cref="HasNext"/>; the order of those
/// calls is part of how Saxon matches. Elsewhere the port uses <see cref="IEnumerable{T}"/> of
/// <see cref="int"/> (for example <see cref="Saxon.Str.UnicodeString.CodePoints"/>).
/// </summary>
public interface IIntIterator
{
    /// <summary>Whether there's another int; may advance the iterator.</summary>
    bool HasNext();

    /// <summary>The next int; call only after <see cref="HasNext"/> answers true.</summary>
    int Next();
}
