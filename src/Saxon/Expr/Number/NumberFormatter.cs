// Ported from net/sf/saxon/expr/number/NumberFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using System.Text;
using Sagain.Lib;
using Sagain.Regex.CharClass;
using Sagain.Str;

namespace Sagain.Expr.Number;

/// <summary>
/// The formatter of <c>xsl:number</c>: it splits a format string into format tokens and
/// punctuation, and formats a list of numbers with them.
/// </summary>
internal class NumberFormatter
{
    private static readonly Categories.Category Numbers = Categories.GetCategory("N")!;
    private static readonly Categories.Category Letters = Categories.GetCategory("L")!;

    private List<UnicodeString> _formatTokens = [];
    private List<UnicodeString> _punctuationTokens = [];
    private bool _startsWithPunctuation;

    /// <summary>
    /// Splits the format string into alternating format tokens (letters and digits) and
    /// punctuation tokens.
    /// </summary>
    /// <param name="format">The format; an empty one means "1".</param>
    public void Prepare(string format)
    {
        if (string.IsNullOrEmpty(format))
        {
            format = "1";
        }
        _formatTokens = new List<UnicodeString>(10);
        _punctuationTokens = new List<UnicodeString>(10);
        var uFormat = StringView.Tidy(format);
        var len = uFormat.Length32;
        var i = 0;
        var first = true;
        _startsWithPunctuation = true;
        while (i < len)
        {
            var c = uFormat.CodePointAt(i);
            var t = i;
            while (IsLetterOrDigit(c))
            {
                i++;
                if (i == len)
                {
                    break;
                }
                c = uFormat.CodePointAt(i);
            }
            if (i > t)
            {
                var tok = uFormat.Substring(t, i);
                _formatTokens.Add(tok);
                if (first)
                {
                    _punctuationTokens.Add(StringConstants.Dot);
                    _startsWithPunctuation = false;
                    first = false;
                }
            }
            if (i == len)
            {
                break;
            }
            t = i;
            c = uFormat.CodePointAt(i);
            while (!IsLetterOrDigit(c))
            {
                first = false;
                i++;
                if (i == len)
                {
                    break;
                }
                c = uFormat.CodePointAt(i);
            }
            if (i > t)
            {
                var sep = uFormat.Substring(t, i);
                _punctuationTokens.Add(sep);
            }
        }
        if (_formatTokens.Count == 0)
        {
            _formatTokens.Add(StringConstants.One);
            if (_punctuationTokens.Count == 1)
            {
                _punctuationTokens.Add(_punctuationTokens[0]);
            }
        }
    }

    /// <summary>Whether a code point is a letter (L) or a number (N).</summary>
    /// <param name="c">The code point.</param>
    public static bool IsLetterOrDigit(int c)
    {
        if (c <= 0x7F)
        {
            // Fast path for ASCII characters
            return c is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0x61 and <= 0x7A);
        }
        return Numbers.Test(c) || Letters.Test(c);
    }

    /// <summary>Formats a list of numbers with the prepared format.</summary>
    /// <param name="numbers">The numbers: each a <see cref="long"/>, a <see cref="BigInteger"/>, or
    /// a string (such as "NaN") output as it is.</param>
    /// <param name="groupSize">The grouping size, or 0.</param>
    /// <param name="groupSeparator">The grouping separator.</param>
    /// <param name="letterValue"><c>alphabetic</c>, <c>traditional</c>, or an empty string.</param>
    /// <param name="ordinal">The ordinal attribute's value, or null.</param>
    /// <param name="numberer">The numberer for the language.</param>
    public UnicodeString Format(IReadOnlyList<object> numbers, int groupSize, string groupSeparator,
                                string letterValue, string? ordinal, INumberer numberer)
    {
        if (numbers is null)
        {
            throw new ArgumentNullException(nameof(numbers));
        }
        if (numberer is null)
        {
            throw new ArgumentNullException(nameof(numberer));
        }
        var tb = TwineBuilder.Make(32);
        var num = 0;
        var tok = 0;
        // output the first punctuation token
        if (_startsWithPunctuation)
        {
            tb = tb.Append(_punctuationTokens[tok]);
        }
        // output the list of numbers
        while (num < numbers.Count)
        {
            if (num > 0)
            {
                tb = tok == 0 && _startsWithPunctuation
                    // The first punctuation token isn't a separator if it appears before the first
                    // formatting token. Such a punctuation token is used only once, at the start.
                    ? tb.Append(".")
                    : tb.Append(_punctuationTokens[tok]);
            }
            var o = numbers[num++];
            string s;
            switch (o)
            {
                case long nr:
                    {
                        var rgf = new RegularGroupFormatter(groupSize, groupSeparator, EmptyUnicodeString.Instance);
                        s = numberer.Format(nr, _formatTokens[tok], rgf, letterValue, "", ordinal);
                        break;
                    }
                case BigInteger bi:
                    {
                        // Saxon bug 2071; test case number-0111
                        var rgf = new RegularGroupFormatter(groupSize, groupSeparator, EmptyUnicodeString.Instance);
                        s = rgf.Format(bi.ToString(CultureInfo.InvariantCulture));
                        s = TranslateDigits(s, _formatTokens[tok]);
                        break;
                    }
                default:
                    // Not sure whether this can happen (the Java's comment); "NaN" in compatibility mode does
                    s = o.ToString()!;
                    break;
            }
            tb = tb.Append(s);
            tok++;
            if (tok == _formatTokens.Count)
            {
                tok--;
            }
        }
        // output the final punctuation token
        if (_punctuationTokens.Count > _formatTokens.Count)
        {
            tb = tb.Append(_punctuationTokens[_punctuationTokens.Count - 1]);
        }
        return tb.ToUnicodeString();
    }

    // Uses the digits of the picture's first character's decimal digit family
    private static string TranslateDigits(string input, UnicodeString picture)
    {
        if (picture.Length == 0)
        {
            return input;
        }
        var formchar = picture.CodePointAt(0);
        var digitValue = Alphanumeric.GetDigitValue(formchar);
        if (digitValue < 0)
        {
            return input;
        }
        var zero = formchar - digitValue;
        if (zero == '0')
        {
            return input;
        }
        var sb = new StringBuilder(128);
        foreach (var c in input)
        {
            if (c is >= '0' and <= '9')
            {
                sb.Append(char.ConvertFromUtf32(zero + (c - '0')));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
