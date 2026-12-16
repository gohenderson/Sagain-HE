// Ported from net/sf/saxon/value/HexBinaryValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:hexBinary value.</summary>
internal class HexBinaryValue : BinaryValue
{
    /// <summary>A value from its lexical form: pairs of hex digits, with leading and trailing whitespace.</summary>
    /// <exception cref="XPathException">The string isn't valid hexBinary (FORG0001).</exception>
    public HexBinaryValue(UnicodeString input)
        : base(BuiltInAtomicType.HexBinary, FromString(input))
    {
    }

    /// <summary>A value holding these bytes (the array is kept, not copied).</summary>
    public HexBinaryValue(byte[] value)
        : base(BuiltInAtomicType.HexBinary, value)
    {
    }

    /// <summary>A value holding these bytes, with a type derived from xs:hexBinary.</summary>
    public HexBinaryValue(byte[] value, IAtomicMetadata typeLabel)
        : base(typeLabel, value)
    {
    }

    private static byte[] FromString(UnicodeString input)
    {
        var s = Whitespace.Trim(input);
        var len32 = s.Length32;
        if ((len32 & 1) != 0)
        {
            throw new XPathException("A hexBinary value must contain an even number of characters", "FORG0001");
        }
        var binaryValue = new byte[len32 / 2];
        for (var i = 0; i < binaryValue.Length; i++)
        {
            binaryValue[i] = (byte)((FromHex(s.CodePointAt(2 * i)) << 4) + FromHex(s.CodePointAt((2 * i) + 1)));
        }
        return binaryValue;
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new HexBinaryValue(RawBytes, metadata);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.HexBinary;

    private static int FromHex(int c)
    {
        var d = c < 255 ? "0123456789ABCDEFabcdef".IndexOf((char)c) : -1;
        if (d > 15)
        {
            d -= 6;
        }
        if (d < 0)
        {
            throw new XPathException("Invalid hexadecimal digit '" + c + "'", "FORG0001");
        }
        return d;
    }

    /// <summary>The bytes as upper-case hex digits.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            const string digits = "0123456789ABCDEF";
            var tb = TwineBuilder.Make(RawBytes.Length * 2);
            foreach (var b in RawBytes)
            {
                tb = tb.Append(digits[(b >> 4) & 0xf]);
                tb = tb.Append(digits[b & 0xf]);
            }
            return tb.ToUnicodeString();
        }
    }
}
