// Ported from net/sf/saxon/serialize/charcode/CharacterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Serialize.CharCode;

/// <summary>
/// The characters an output encoding can represent; the serializer writes any other character
/// as a character reference.
/// </summary>
public interface ICharacterSet
{
    /// <summary>Whether the encoding can represent a character.</summary>
    /// <param name="ch">The code point.</param>
    bool InCharset(int ch);

    /// <summary>The encoding's name.</summary>
    string CanonicalName { get; }
}
