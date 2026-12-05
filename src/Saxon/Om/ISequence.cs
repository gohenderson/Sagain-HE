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
/// Not yet ported: <c>iterate()</c>, <c>materialize()</c> and <c>makeRepeatable()</c>, which
/// come with Saxon's sequence iterators (<c>om</c>).
/// </remarks>
public interface ISequence
{
    /// <summary>The first item of the sequence, or null if it's empty.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    IItem? Head();
}
