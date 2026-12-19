// Ported from net/sf/saxon/value/AnyURIValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:anyURI value. (Java <c>AnyURIValue</c>.)</summary>
internal sealed class AnyUriValue : StringValue
{
    /// <summary>The zero-length URI.</summary>
    public static readonly AnyUriValue EmptyUri = new(string.Empty);

    /// <summary>A URI, with its whitespace collapsed (null gives the empty URI).</summary>
    public AnyUriValue(UnicodeString? value)
        : base(value is null ? EmptyUnicodeString.Instance : Whitespace.CollapseWhitespace(value), BuiltInAtomicType.AnyUri)
    {
    }

    /// <summary>A URI from a .NET string, with its whitespace collapsed.</summary>
    public AnyUriValue(string value)
        : this(StringView.Tidy(value))
    {
    }

    /// <summary>A URI with a type derived from xs:anyURI, with its whitespace collapsed.</summary>
    public AnyUriValue(UnicodeString? value, IAtomicMetadata type)
        : base(value is null ? string.Empty : Whitespace.CollapseWhitespace(value).ToString(), type)
    {
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new AnyUriValue(UnicodeStringValue, metadata);

    /// <summary>The same characters as an xs:string.</summary>
    public StringValue ConvertToString() => new(Content, BuiltInAtomicType.String);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.AnyUri;

    /// <summary>
    /// A URI with its %-escapes decoded as UTF-8 (except between square brackets, as in an
    /// IPv6 address).
    /// </summary>
    /// <remarks>Java's version returns null for null; this one doesn't accept null.</remarks>
    public static string Decode(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var n = s.Length;
        if (n == 0 || s.IndexOf('%') < 0)
        {
            return s;
        }
        var sb = new StringBuilder(n);
        var bb = new List<byte>(n);
        var c = s[0];
        var betweenBrackets = false;
        for (var i = 0; i < n;)
        {
            if (c == '[')
            {
                betweenBrackets = true;
            }
            else if (betweenBrackets && c == ']')
            {
                betweenBrackets = false;
            }
            if (c != '%' || betweenBrackets)
            {
                sb.Append(c);
                if (++i >= n)
                {
                    break;
                }
                c = s[i];
                continue;
            }
            bb.Clear();
            while (true)
            {
                bb.Add(Hex(s[++i], s[++i]));
                if (++i >= n)
                {
                    break;
                }
                c = s[i];
                if (c != '%')
                {
                    break;
                }
            }
            sb.Append(Encoding.UTF8.GetString(bb.ToArray()));
        }
        return sb.ToString();
    }

    private static byte Hex(char high, char low) => (byte)((HexToDec(high) << 4) | HexToDec(low));

    private static int HexToDec(char c)
    {
        if (c is >= '0' and <= '9')
        {
            return c - '0';
        }
        if (c is >= 'a' and <= 'f')
        {
            return c - 'a' + 10;
        }
        if (c is >= 'A' and <= 'F')
        {
            return c - 'A' + 10;
        }
        return 0;
    }
}
