// Ported from net/sf/saxon/serialize/charcode/UTF8CharacterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Serialize.CharCode;

/// <summary>The character set of UTF-8, which can represent every character.</summary>
/// <remarks>Not ported: <c>getUTF8Encoding</c>, <c>encode</c> and <c>decodeUTF8</c>, the Java's
/// methods that encode UTF-8 for its UTF-8 writer and URI escaping; .NET's encoders do that
/// here.</remarks>
internal sealed class Utf8CharacterSet : ICharacterSet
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
