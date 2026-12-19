// Ported from net/sf/saxon/value/Whitespace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Str;

namespace Sagain.Value;

/// <summary>
/// Whitespace handling: XML's four whitespace characters (space, tab, newline, carriage
/// return), the XML Schema whitespace facet, and trimming, collapsing and tokenizing.
/// </summary>
internal static class Whitespace
{
    /// <summary>Whitespace facet: keep whitespace as it is.</summary>
    public const int Preserve = 0;

    /// <summary>Whitespace facet: replace tab, newline and carriage return with spaces.</summary>
    public const int Replace = 1;

    /// <summary>Whitespace facet: replace, then collapse runs of spaces and trim.</summary>
    public const int Collapse = 2;

    /// <summary>
    /// Trim leading and trailing whitespace only (not an XML Schema facet). Java <c>TRIM</c>,
    /// renamed because C# can't have a constant and methods both called <c>Trim</c>.
    /// </summary>
    public const int TrimOnly = 3;

    /// <summary>Whitespace stripping: strip none.</summary>
    public const int None = 0;

    /// <summary>Whitespace stripping: strip ignorable whitespace.</summary>
    public const int Ignorable = 1;

    /// <summary>Whitespace stripping: strip all whitespace text nodes.</summary>
    public const int All = 2;

    /// <summary>Whitespace stripping: not specified.</summary>
    public const int Unspecified = 3;

    /// <summary>Whitespace stripping: as xsl:strip-space and xsl:preserve-space say.</summary>
    public const int Xslt = 4;

    private static readonly bool[] C0White =
    [
        false, false, false, false, false, false, false, false, // 0-7
        false, true, true, false, false, true, false, false, // 8-15
        false, false, false, false, false, false, false, false, // 16-23
        false, false, false, false, false, false, false, false, // 24-31
        true, // 32
    ];

    /// <summary>Applies a whitespace facet (<see cref="Preserve"/>, <see cref="Replace"/>, <see cref="Collapse"/> or <see cref="TrimOnly"/>).</summary>
    /// <exception cref="ArgumentException">The action isn't one of those.</exception>
    public static UnicodeString ApplyWhitespaceNormalization(int action, UnicodeString value) => action switch
    {
        Preserve => value,
        Replace => NormalizeWhitespace(value),
        Collapse => CollapseWhitespace(value),
        TrimOnly => Trim(value),
        _ => throw new ArgumentException("Unknown whitespace facet value"),
    };

    /// <summary>A string with all whitespace characters removed.</summary>
    public static string RemoveAllWhitespace(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (!IsWhite(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    /// <summary>A string with leading whitespace removed.</summary>
    public static UnicodeString RemoveLeadingWhitespace(UnicodeString value)
    {
        var start = TrimmedStart(value);
        if (start == 0)
        {
            return value;
        }
        return start < 0 ? EmptyUnicodeString.Instance : value.Substring(start);
    }

    /// <summary>Whether a sequence of code points contains any whitespace.</summary>
    public static bool ContainsWhitespace(IEnumerable<int> codePoints)
    {
        if (codePoints is null)
        {
            throw new ArgumentNullException(nameof(codePoints));
        }
        foreach (var c in codePoints)
        {
            if (IsWhite(c))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether a string is empty or all whitespace.</summary>
    public static bool IsAllWhite(UnicodeString content)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (content is WhitespaceString)
        {
            return true;
        }
        return content.IndexWhere(ch => !IsWhite(ch), 0) < 0;
    }

    /// <summary>Whether a character is one of XML's four whitespace characters.</summary>
    public static bool IsWhite(int c) => c is >= 0 and <= 32 && C0White[c];

    /// <summary>A string with tab, newline and carriage return replaced by spaces (the "replace" facet).</summary>
    public static UnicodeString NormalizeWhitespace(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var tb = TwineBuilder.Make(input.Length32);
        foreach (var c in input.CodePoints())
        {
            tb = c is '\n' or '\r' or '\t' ? tb.Append(' ') : tb.Append(c);
        }
        return tb.ToUnicodeString();
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed and each run of whitespace inside
    /// replaced by one space (the "collapse" facet).
    /// </summary>
    public static UnicodeString CollapseWhitespace(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (!ContainsWhitespace(input.CodePoints()))
        {
            return input;
        }
        var len = TrimmedEnd(input);
        var tb = TwineBuilder.Make(input.Length32);
        var inWhitespace = true;
        for (long i = 0; i < len; i++)
        {
            var c = input.CodePointAt(i);
            if (c is '\n' or '\r' or '\t' or ' ')
            {
                if (!inWhitespace)
                {
                    tb = tb.Append(0x20);
                    inWhitespace = true;
                }
            }
            else
            {
                tb = tb.Append(c);
                inWhitespace = false;
            }
        }
        return tb.ToUnicodeString();
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed and each run of whitespace inside
    /// replaced by one space (the "collapse" facet).
    /// </summary>
    public static string CollapseWhitespace(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (!ContainsWhitespace(StringTool.CodePoints(input)))
        {
            return input;
        }
        var sb = new StringBuilder(input.Length);
        var inWhitespace = false;
        foreach (var c in input)
        {
            if (IsWhite(c))
            {
                if (!inWhitespace)
                {
                    sb.Append(' ');
                    inWhitespace = true;
                }
            }
            else
            {
                sb.Append(c);
                inWhitespace = false;
            }
        }
        return Trim(sb.ToString())!;
    }

    /// <summary>The position of the first character that isn't whitespace, or -1 if there is none.</summary>
    public static long TrimmedStart(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var len = input.Length;
        for (long i = 0; i < len; i++)
        {
            if (!IsWhite(input.CodePointAt(i)))
            {
                return i;
            }
        }
        return -1L;
    }

    /// <summary>The position after the last character that isn't whitespace, or 0 if there is none.</summary>
    public static long TrimmedEnd(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        for (var i = input.Length - 1; i >= 0; i--)
        {
            if (!IsWhite(input.CodePointAt(i)))
            {
                return i + 1;
            }
        }
        return 0;
    }

    /// <summary>A string with leading and trailing whitespace removed.</summary>
    public static UnicodeString Trim(UnicodeString input)
    {
        var start = TrimmedStart(input);
        if (start == -1)
        {
            return EmptyUnicodeString.Instance;
        }
        var end = TrimmedEnd(input);
        if (start == 0 && end == input.Length)
        {
            return input;
        }
        return input.Substring(start, end);
    }

    /// <summary>A string with leading and trailing whitespace removed.</summary>
    /// <remarks>Java's version returns null for null; this one doesn't accept null.</remarks>
    public static string Trim(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var firstNonWhite = -1;
        var lastNonWhite = -1;
        var len = input.Length;
        for (var i = 0; i < len; i++)
        {
            if (!IsWhite(input[i]))
            {
                firstNonWhite = i;
                break;
            }
        }
        if (firstNonWhite == -1)
        {
            return string.Empty;
        }
        for (var i = len - 1; i >= firstNonWhite; i--)
        {
            if (!IsWhite(input[i]))
            {
                lastNonWhite = i;
                break;
            }
        }
        if (firstNonWhite == 0 && lastNonWhite + 1 == input.Length)
        {
            return input;
        }
        return input.Substring(firstNonWhite, lastNonWhite + 1 - firstNonWhite);
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed and each run of whitespace inside
    /// replaced by one space (as <c>fn:normalize-space</c>). Java <c>collapse</c>.
    /// </summary>
    public static UnicodeString CollapseTokens(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var builder = new UnicodeBuilder(input.Length32);
        foreach (var (s, e, category) in Tokenize(input.CodePoints()))
        {
            if (category == TokenCategory.Content)
            {
                builder.Accept(input.Substring(s, e));
            }
            else if (category == TokenCategory.SeparatorWhitespace)
            {
                builder.Append(' ');
            }
        }
        return builder.ToUnicodeString();
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed and each run of whitespace inside
    /// replaced by one space (as <c>fn:normalize-space</c>). Java <c>collapse</c>.
    /// </summary>
    public static string CollapseTokens(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var builder = new StringBuilder(input.Length);
        foreach (var (s, e, category) in Tokenize(input))
        {
            if (category == TokenCategory.Content)
            {
                builder.Append(input, s, e - s);
            }
            else if (category == TokenCategory.SeparatorWhitespace)
            {
                builder.Append(' ');
            }
        }
        return builder.ToString();
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed, keeping whitespace inside but
    /// with each whitespace character replaced by a space. Java <c>normalize</c>.
    /// </summary>
    public static UnicodeString NormalizeTokens(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var builder = new UnicodeBuilder(input.Length32);
        foreach (var (s, e, category) in Tokenize(input.CodePoints()))
        {
            if (category == TokenCategory.Content)
            {
                builder.Accept(input.Substring(s, e));
            }
            else if (category == TokenCategory.SeparatorWhitespace)
            {
                for (var i = s; i < e; i++)
                {
                    builder.Append(' ');
                }
            }
        }
        return builder.ToUnicodeString();
    }

    /// <summary>
    /// A string with leading and trailing whitespace removed, keeping whitespace inside but
    /// with each whitespace character replaced by a space. Java <c>normalize</c>.
    /// </summary>
    public static string NormalizeTokens(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var builder = new StringBuilder(input.Length);
        foreach (var (s, e, category) in Tokenize(input))
        {
            if (category == TokenCategory.Content)
            {
                builder.Append(input, s, e - s);
            }
            else if (category == TokenCategory.SeparatorWhitespace)
            {
                builder.Append(' ', e - s);
            }
        }
        return builder.ToString();
    }

    /// <summary>
    /// The whitespace-separated tokens of a string, as <c>xs:string</c> values, read lazily.
    /// (Java <c>Whitespace.Tokenizer</c>.)
    /// </summary>
    public static IEnumerable<StringValue> Tokens(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return TokensCore(input.Tidy());
    }

    /// <summary>
    /// The whitespace-separated tokens of a string, as <c>xs:string</c> values, read lazily.
    /// (Java <c>Whitespace.Tokenizer</c>.)
    /// </summary>
    public static IEnumerable<StringValue> Tokens(string input) => TokensCore(StringView.Tidy(input));

    private static IEnumerable<StringValue> TokensCore(UnicodeString input)
    {
        long position = 0;
        var eol = input.Length;
        while (true)
        {
            var start = position;
            while (start < eol && IsWhite(input.CodePointAt(start)))
            {
                start++;
            }
            if (start >= eol)
            {
                yield break;
            }
            var end = start;
            while (end < eol && !IsWhite(input.CodePointAt(end)))
            {
                end++;
            }
            position = end;
            yield return new StringValue(input.Substring(start, end));
        }
    }

    private enum TokenCategory
    {
        InitialWhitespace,
        SeparatorWhitespace,
        FinalWhitespace,
        Content,
    }

    // The Java calls a handler for each token; the port yields them. Positions count code points.
    private static IEnumerable<(int Start, int End, TokenCategory Category)> Tokenize(IEnumerable<int> input)
    {
        var position = 0;
        var tokenStart = 0;
        var currentCategory = TokenCategory.InitialWhitespace;
        foreach (var ch in input)
        {
            if (IsWhite(ch))
            {
                if (currentCategory == TokenCategory.Content)
                {
                    yield return (tokenStart, position, currentCategory);
                    tokenStart = position;
                    currentCategory = TokenCategory.SeparatorWhitespace;
                }
            }
            else if (currentCategory != TokenCategory.Content)
            {
                if (position > 0)
                {
                    yield return (tokenStart, position, currentCategory);
                }
                tokenStart = position;
                currentCategory = TokenCategory.Content;
            }
            position++;
        }
        if (position > tokenStart)
        {
            yield return (tokenStart, position,
                currentCategory == TokenCategory.SeparatorWhitespace ? TokenCategory.FinalWhitespace : currentCategory);
        }
    }

    // For a .NET string, positions count UTF-16 code units. The Java tokenizes by code point but
    // takes substrings by code unit, which goes wrong after a character outside the BMP.
    private static IEnumerable<(int Start, int End, TokenCategory Category)> Tokenize(string input)
    {
        var units = new List<int>(input.Length);
        foreach (var c in input)
        {
            units.Add(c);
        }
        return Tokenize(units);
    }
}
