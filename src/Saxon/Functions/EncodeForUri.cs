// Ported from net/sf/saxon/functions/EncodeForUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:encode-for-uri()</c>.</summary>
/// <remarks>
/// Java's <c>UTF8CharacterSet.encode</c> is <see cref="Encoding.UTF8"/>.
/// </remarks>
internal class EncodeForUri : ScalarSystemFunction
{
    private const string Hex = "0123456789ABCDEF";

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        arg is null ? StringValue.EmptyString : Escape(arg.UnicodeStringValue, "-_.~");

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <summary>Percent-encodes every character but ASCII letters and digits and the given punctuation.</summary>
    /// <param name="s">The string.</param>
    /// <param name="allowedPunctuation">The punctuation to leave as it is.</param>
    public static StringValue Escape(UnicodeString s, string allowedPunctuation)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        if (allowedPunctuation is null)
        {
            throw new ArgumentNullException(nameof(allowedPunctuation));
        }
        s = s.Tidy();
        var tb = TwineBuilder.Make(s.Length32 + 20);
        foreach (var c in s.CodePoints())
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                tb = tb.Append(c);
            }
            else if (c <= 0x20 || c >= 0x7f)
            {
                tb = EscapeChar(c, tb);
            }
            else if (allowedPunctuation.IndexOf((char)c) >= 0)
            {
                tb = tb.Append(c);
            }
            else
            {
                tb = EscapeChar(c, tb);
            }
        }
        return new StringValue(tb.ToUnicodeString());
    }

    /// <summary>Appends a character percent-encoded as UTF-8.</summary>
    /// <param name="cp">The code point.</param>
    /// <param name="tb">The builder.</param>
    public static TwineBuilder EscapeChar(int cp, TwineBuilder tb)
    {
        if (tb is null)
        {
            throw new ArgumentNullException(nameof(tb));
        }
        foreach (var value in Encoding.UTF8.GetBytes(char.ConvertFromUtf32(cp)))
        {
            int v = value;
            tb = tb.Append('%').Append(Hex[v / 16]).Append(Hex[v % 16]);
        }
        return tb;
    }

    // The length of a UTF-8 byte sequence, by its first byte's high nibble (-1: not a first byte).
    private static readonly int[] Utf8RepresentationLength = [1, 1, 1, 1, 1, 1, 1, 1, -1, -1, -1, -1, 2, 2, 3, 4];

    /// <summary>
    /// Checks that each %-escape in a URI is two hex digits, and that each run of them is a
    /// well-formed UTF-8 sequence by its first bits.
    /// </summary>
    /// <param name="uri">The URI.</param>
    /// <exception cref="XPathException">It isn't.</exception>
    public static void CheckPercentEncoding(string uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        const string hexDigits = "0123456789abcdefABCDEF";
        int HexValue(char c)
        {
            var h = hexDigits.IndexOf(c);
            return h > 15 ? h - 6 : h;
        }
        for (var i = 0; i < uri.Length;)
        {
            var c = uri[i];
            if (c != '%')
            {
                i++;
                continue;
            }
            if (i + 2 >= uri.Length)
            {
                throw new XPathException("% sign in URI must be followed by two hex digits" + Err.Wrap(uri));
            }
            var h1 = HexValue(uri[i + 1]);
            var h2 = HexValue(uri[i + 2]);
            if (h1 < 0 || h2 < 0)
            {
                throw new XPathException("% sign in URI must be followed by two hex digits" + Err.Wrap(uri));
            }
            var expectedOctets = Utf8RepresentationLength[h1];
            if (expectedOctets == -1)
            {
                throw new XPathException("First %-encoded octet in URI is not valid as the start of a UTF-8 " +
                    "character: first two bits must not be '10'" + Err.Wrap(uri));
            }
            i += 3;
            for (var q = 1; q < expectedOctets; q++)
            {
                // As in the Java, "%C3%A" at the end reads past it (unreachable from the
                // functions, whose URIs have well-formed escapes)
                if (i + 2 > uri.Length || uri[i] != '%')
                {
                    throw new XPathException("Incomplete %-encoded UTF-8 octet sequence in URI " + Err.Wrap(uri));
                }
                h1 = HexValue(uri[i + 1]);
                h2 = HexValue(uri[i + 2]);
                if (h1 < 0 || h2 < 0)
                {
                    throw new XPathException("Invalid %-encoded UTF-8 octet sequence in URI" + Err.Wrap(uri));
                }
                if (Utf8RepresentationLength[h1] != -1)
                {
                    throw new XPathException("In a URI, a %-encoded UTF-8 octet after the first " +
                        "must have '10' as the first two bits" + Err.Wrap(uri));
                }
                i += 3;
            }
        }
    }
}
