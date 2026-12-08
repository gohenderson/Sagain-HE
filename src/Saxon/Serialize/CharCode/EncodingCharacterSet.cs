// Ported from net/sf/saxon/serialize/charcode/JavaCharacterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Serialize.CharCode;

/// <summary>
/// The character set of a .NET <see cref="Encoding"/> (Java: of a <c>Charset</c>): whether a
/// character can be encoded is asked of the encoder, and remembered for the BMP.
/// </summary>
public sealed class EncodingCharacterSet : ICharacterSet
{
    private const byte Good = 1;
    private const byte Bad = 2;
    private static readonly Dictionary<string, EncodingCharacterSet> Map = new(StringComparer.Ordinal);
    private readonly Encoding _encoding;
    private readonly byte[] _charinfo = new byte[65536];

    private EncodingCharacterSet(Encoding encoding, string name)
    {
        _encoding = encoding;
        CanonicalName = name;
    }

    /// <summary>The character set of an encoding, one per name.</summary>
    /// <param name="encoding">An encoding that throws for a character it can't encode.</param>
    /// <param name="name">The encoding's name.</param>
    public static EncodingCharacterSet MakeCharSet(Encoding encoding, string name)
    {
        if (encoding is null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        lock (Map)
        {
            if (!Map.TryGetValue(name, out var c))
            {
                c = new EncodingCharacterSet(encoding, name);
                Map[name] = c;
            }
            return c;
        }
    }

    /// <inheritdoc/>
    public bool InCharset(int ch)
    {
        if (ch <= 127)
        {
            return true;
        }
        if (ch <= 65535)
        {
            if (_charinfo[ch] == Good)
            {
                return true;
            }
            if (_charinfo[ch] == Bad)
            {
                return false;
            }
            var ok = CanEncode([(char)ch]);
            _charinfo[ch] = ok ? Good : Bad;
            return ok;
        }
        return CanEncode([Utf16CharacterSet.HighSurrogate(ch), Utf16CharacterSet.LowSurrogate(ch)]);
    }

    private bool CanEncode(char[] chars)
    {
        if (chars.Length == 1 && char.IsSurrogate(chars[0]))
        {
            return false; // as Java's CharsetEncoder.canEncode(char)
        }
        try
        {
            lock (_encoding)
            {
                _encoding.GetByteCount(chars);
            }
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public string CanonicalName { get; }
}
