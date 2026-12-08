// Ported from net/sf/saxon/serialize/CharacterReferenceGenerator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Str;

namespace Saxon.Serialize;

/// <summary>Writes a character reference, for a character the output can't hold as it is.</summary>
public interface ICharacterReferenceGenerator
{
    /// <summary>Writes the reference.</summary>
    /// <param name="charval">The code point.</param>
    /// <param name="writer">The output.</param>
    /// <exception cref="IOException">Writing fails.</exception>
    void OutputCharacterReference(int charval, IUnicodeWriter writer);
}
