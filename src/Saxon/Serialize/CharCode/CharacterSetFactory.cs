// Ported from net/sf/saxon/serialize/charcode/CharacterSetFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Resource;
using Sagain.Trans;

namespace Sagain.Serialize.CharCode;

/// <summary>
/// Finds the character set for an output encoding: UTF-8, UTF-16, US-ASCII and ISO-8859-1 by
/// Saxon's own classes, others by the .NET encoding of that name.
/// </summary>
/// <remarks>The Java's <c>main</c>, which lists Java's character sets, isn't ported.</remarks>
internal class CharacterSetFactory
{
    private readonly Dictionary<string, ICharacterSet> _characterSets = new(10);

    /// <summary>A factory that knows Saxon's own character sets.</summary>
    public CharacterSetFactory()
    {
        var c = _characterSets;
        c["utf8"] = Utf8CharacterSet.Instance;
        c["utf16"] = Utf16CharacterSet.Instance;
        var acs = AsciiCharacterSet.Instance;
        c["ascii"] = acs;
        c["iso646"] = acs;
        c["usascii"] = acs;
        c["iso88591"] = Iso88591CharacterSet.Instance;
    }

    /// <summary>Registers the character set for an encoding.</summary>
    /// <param name="encoding">The encoding's name.</param>
    /// <param name="charSet">The character set.</param>
    public void SetCharacterSetImplementation(string encoding, ICharacterSet charSet)
    {
        if (encoding is null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }
        lock (_characterSets)
        {
            _characterSets[NormalizeCharsetName(encoding)] = charSet;
        }
    }

    private static string NormalizeCharsetName(string name) =>
        name.Replace("-", "").Replace("_", "").ToLowerInvariant();

    /// <summary>The character set for the <c>encoding</c> serialization parameter (UTF-8 if none).</summary>
    /// <param name="details">The serialization parameters.</param>
    /// <exception cref="XPathException">The encoding isn't known (SESU0007).</exception>
    public ICharacterSet GetCharacterSet(OutputProperties details) =>
        GetCharacterSet((details ?? throw new ArgumentNullException(nameof(details))).GetProperty(OutputKeys.Encoding));

    /// <summary>The character set for an encoding (UTF-8 if none).</summary>
    /// <param name="encoding">The encoding's name, or null.</param>
    /// <exception cref="XPathException">The encoding isn't known (SESU0007).</exception>
    public ICharacterSet GetCharacterSet(string? encoding)
    {
        if (encoding is null)
        {
            return Utf8CharacterSet.Instance;
        }
        var encodingKey = NormalizeCharsetName(encoding);
        lock (_characterSets)
        {
            if (_characterSets.TryGetValue(encodingKey, out var cs))
            {
                return cs;
            }
            try
            {
                var javaEncoding = JavaCharsets.GetEncoding(encoding);
                var res = EncodingCharacterSet.MakeCharSet(javaEncoding, JavaCharsets.JavaName(javaEncoding));
                _characterSets[encodingKey] = res;
                return res;
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException)
            {
                // Java tells an invalid name ("Invalid encoding name") from an unknown one;
                // .NET doesn't, so both are "Unknown encoding requested".
                throw new XPathException("Unknown encoding requested: " + encoding, "SESU0007");
            }
        }
    }
}
