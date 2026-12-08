// Ported from net/sf/saxon/serialize/charcode/UTF8CharacterSet.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Serialize.CharCode;

/// <summary>The character set of UTF-8, which can represent every character.</summary>
/// <remarks>The Java's methods that encode UTF-8 are for its UTF-8 writer; .NET's encoders do that here.</remarks>
public sealed class Utf8CharacterSet : ICharacterSet
{
    private Utf8CharacterSet()
    {
    }

    /// <summary>The single instance.</summary>
    public static Utf8CharacterSet Instance { get; } = new();

    /// <inheritdoc/>
    public bool InCharset(int ch) => true;

    /// <inheritdoc/>
    public string CanonicalName => "UTF-8";
}
