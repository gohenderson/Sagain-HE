// Ported from net/sf/saxon/serialize/charcode/ASCIICharacterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Serialize.CharCode;

/// <summary>The character set of US-ASCII.</summary>
public sealed class AsciiCharacterSet : ICharacterSet
{
    private AsciiCharacterSet()
    {
    }

    /// <summary>The single instance.</summary>
    public static AsciiCharacterSet Instance { get; } = new();

    /// <inheritdoc/>
    public bool InCharset(int ch) => ch <= 0x7f;

    /// <inheritdoc/>
    public string CanonicalName => "US-ASCII";
}
