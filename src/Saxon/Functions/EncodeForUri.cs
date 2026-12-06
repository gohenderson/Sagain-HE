// Ported from net/sf/saxon/functions/EncodeForUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Om;
using Saxon.Str;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:encode-for-uri()</c>.</summary>
/// <remarks>
/// <c>checkPercentEncoding</c>, which only the resource resolvers use, comes with them.
/// Java's <c>UTF8CharacterSet.encode</c> is <see cref="Encoding.UTF8"/>.
/// </remarks>
public class EncodeForUri : ScalarSystemFunction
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
}
