// Ported from net/sf/saxon/value/Base64BinaryValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:base64Binary value.</summary>
internal class Base64BinaryValue : BinaryValue
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    private static readonly int[] Decoding = BuildDecoding();

    /// <summary>A value from its lexical form.</summary>
    /// <exception cref="XPathException">The string isn't valid base64 (FORG0001).</exception>
    public Base64BinaryValue(UnicodeString s)
        : base(BuiltInAtomicType.Base64Binary, Decode(s))
    {
    }

    /// <summary>A value holding these bytes (the array is kept, not copied).</summary>
    public Base64BinaryValue(byte[] value)
        : base(BuiltInAtomicType.Base64Binary, value)
    {
    }

    /// <summary>A value holding these bytes, with a type derived from xs:base64Binary.</summary>
    public Base64BinaryValue(byte[] value, IAtomicMetadata metadata)
        : base(metadata, value)
    {
    }

    private static int[] BuildDecoding()
    {
        var decoding = new int[128];
        for (var i = 0; i < decoding.Length; i++)
        {
            decoding[i] = -1;
        }
        for (var i = 0; i < Alphabet.Length; i++)
        {
            decoding[Alphabet[i]] = i;
        }
        return decoding;
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new Base64BinaryValue(RawBytes, metadata);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Base64Binary;

    /// <summary>The bytes in base64.</summary>
    public override UnicodeString PrimitiveStringValue => Encode(RawBytes);

    /// <summary>Bytes in base64, with padding and no line breaks.</summary>
    public static UnicodeString Encode(ReadOnlySpan<byte> value)
    {
        var tb = TwineBuilder.Make(value.Length * 2);
        var whole = value.Length - (value.Length % 3);
        for (var i = 0; i < whole; i += 3)
        {
            var val = (value[i] << 16) + (value[i + 1] << 8) + value[i + 2];
            tb = tb.Append(Alphabet[(val >> 18) & 0x3f]);
            tb = tb.Append(Alphabet[(val >> 12) & 0x3f]);
            tb = tb.Append(Alphabet[(val >> 6) & 0x3f]);
            tb = tb.Append(Alphabet[val & 0x3f]);
        }
        switch (value.Length % 3)
        {
            case 1:
                {
                    var val = value[whole] << 4;
                    tb = tb.Append(Alphabet[(val >> 6) & 0x3f]);
                    tb = tb.Append(Alphabet[val & 0x3f]);
                    tb = tb.Append('=').Append('=');
                    break;
                }
            case 2:
                {
                    var val = (value[whole] << 10) + (value[whole + 1] << 2);
                    tb = tb.Append(Alphabet[(val >> 12) & 0x3f]);
                    tb = tb.Append(Alphabet[(val >> 6) & 0x3f]);
                    tb = tb.Append(Alphabet[val & 0x3f]);
                    tb = tb.Append("=");
                    break;
                }
            default:
                break;
        }
        return tb.ToUnicodeString();
    }

    /// <summary>Decodes base64, allowing whitespace between characters.</summary>
    /// <exception cref="XPathException">The string isn't valid base64 (FORG0001).</exception>
    public static byte[] Decode(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        input = input.Tidy();
        var unit = new int[4];
        var result = new byte[input.Length32];
        var bytesUsed = 0;
        long i = 0;
        var u = 0;
        var pad = 0;
        var chars = 0;
        var last = (char)0;
        while (i < input.Length)
        {
            var c = input.CodePointAt(i++);
            if (!Whitespace.IsWhite(c))
            {
                chars++;
                if (c == '=')
                {
                    pad = 1;
                    for (var k = i; k < input.Length; k++)
                    {
                        var ch = input.CodePointAt(k);
                        if (ch == '=')
                        {
                            pad++;
                            chars++;
                        }
                        else if (!Whitespace.IsWhite(ch))
                        {
                            throw new XPathException("Base64 padding character '=' is followed by non-padding characters", "FORG0001");
                        }
                    }
                    if (pad == 1 && "AEIMQUYcgkosw048".IndexOf(last) < 0)
                    {
                        throw new XPathException("In base64, if the value ends with a single '=' character, then the preceding character must be"
                                                 + " one of [AEIMQUYcgkosw048]", "FORG0001");
                    }
                    if (pad == 2 && "AQgw".IndexOf(last) < 0)
                    {
                        throw new XPathException("In base64, if the value ends with '==', then the preceding character must be"
                                                 + " one of [AQgw]", "FORG0001");
                    }
                    if (pad > 2)
                    {
                        throw new XPathException("Found " + pad + " '=' characters at end of base64 value; max is 2", "FORG0001");
                    }
                    if (pad != (4 - u) % 4)
                    {
                        throw new XPathException("Required " + ((4 - u) % 4) + " '=' characters at end of base64 value; found " + pad, "FORG0001");
                    }
                    for (var p = 0; p < pad; p++)
                    {
                        unit[u++] = 'A';
                    }
                    i = input.Length32;
                }
                else
                {
                    last = (char)c;
                    unit[u++] = c;
                }
                if (u == 4)
                {
                    var t = (DecodeChar(unit[0]) << 18) + (DecodeChar(unit[1]) << 12) + (DecodeChar(unit[2]) << 6)
                            + DecodeChar(unit[3]);
                    if (bytesUsed + 3 > result.Length)
                    {
                        var r2 = new byte[bytesUsed * 2];
                        Array.Copy(result, 0, r2, 0, bytesUsed);
                        result = r2;
                    }
                    result[bytesUsed++] = (byte)((t >> 16) & 0xff);
                    result[bytesUsed++] = (byte)((t >> 8) & 0xff);
                    result[bytesUsed++] = (byte)(t & 0xff);
                    u = 0;
                }
            }
            if (i >= input.Length)
            {
                bytesUsed -= pad;
                break;
            }
        }
        if (chars % 4 != 0)
        {
            throw new XPathException("Length of base64 value must be a multiple of four", "FORG0001");
        }
        var r3 = new byte[bytesUsed];
        Array.Copy(result, 0, r3, 0, bytesUsed);
        return r3;
    }

    private static int DecodeChar(int c)
    {
        var d = c is >= 0 and < 128 ? Decoding[c] : -1;
        if (d == -1)
        {
            throw new XPathException("Invalid character '" + c + "' in base64 value", "FORG0001");
        }
        return d;
    }

    /// <summary>Compares the bytes with another base64Binary or hexBinary value.</summary>
    /// <exception cref="InvalidCastException">The other isn't a binary value.</exception>
    public override int CompareTo(IXPathComparable? other)
    {
        if (other is Base64BinaryValue or HexBinaryValue)
        {
            return CompareBytes(RawBytes, ((BinaryValue)other).Bytes.ToArray());
        }
        throw new InvalidCastException("Cannot compare xs:base64Binary to " + other);
    }
}
