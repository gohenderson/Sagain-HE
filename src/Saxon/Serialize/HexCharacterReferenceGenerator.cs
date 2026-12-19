// Ported from net/sf/saxon/serialize/HexCharacterReferenceGenerator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Str;

namespace Sagain.Serialize;

/// <summary>Writes character references in hexadecimal, such as <c>&amp;#xa0;</c>.</summary>
internal sealed class HexCharacterReferenceGenerator : ICharacterReferenceGenerator
{
    private HexCharacterReferenceGenerator()
    {
    }

    /// <summary>The single instance.</summary>
    public static HexCharacterReferenceGenerator Instance { get; } = new();

    /// <inheritdoc/>
    public void OutputCharacterReference(int charval, IUnicodeWriter writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        writer.WriteCodePoint('&');
        writer.WriteCodePoint('#');
        writer.WriteCodePoint('x');
        writer.Write(charval.ToString("x", CultureInfo.InvariantCulture));
        writer.WriteCodePoint(';');
    }
}
