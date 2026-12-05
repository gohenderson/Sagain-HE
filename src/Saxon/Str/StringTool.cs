// Ported from net/sf/saxon/str/StringTool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Serialize.CharCode;

namespace Saxon.Str;

/// <summary>Helpers for .NET strings and <see cref="UnicodeString"/>s.</summary>
public static class StringTool
{
    /// <summary>
    /// ISO-8859-1 (code page 28591), for <see cref="Twine8"/>'s one byte per code point. New in
    /// the port, standing in for Java's <c>StandardCharsets.ISO_8859_1</c>; .NET 5 and later also
    /// have <c>Encoding.Latin1</c>, but .NET Framework doesn't.
    /// </summary>
    internal static Encoding Latin1 { get; } = Encoding.GetEncoding(28591);

    /// <summary>
    /// The length of a string as XPath counts it, in code points: a surrogate pair counts once.
    /// </summary>
    public static int GetStringLength(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var n = 0;
        foreach (var c in s)
        {
            if (c is < (char)55296 or > (char)56319)
            {
                n++; // don't count high surrogates, D800 to DBFF
            }
        }
        return n;
    }

    /// <summary>The bits needed for the highest code point in a string: 8, 16 or 24.</summary>
    public static int GetWidth(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var isLatin = true;
        foreach (var c in s)
        {
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                return 24;
            }
            if (c > 255)
            {
                isLatin = false;
            }
        }
        return isLatin ? 8 : 16;
    }

    /// <summary>The code points of a string, as an array.</summary>
    public static int[] Expand(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var array = new int[s.Length32];
        s.Copy32Bit(array, 0);
        return array;
    }

    /// <summary>Whether a string holds surrogates (characters outside the BMP, as surrogate pairs).</summary>
    public static bool ContainsSurrogates(string str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        foreach (var c in str)
        {
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>A string of the first <paramref name="used"/> code points in <paramref name="codes"/>.</summary>
    public static UnicodeString FromCodePoints(int[] codes, int used)
    {
        if (codes is null)
        {
            throw new ArgumentNullException(nameof(codes));
        }
        var tb = TwineBuilder.Make(codes.Length);
        for (var i = 0; i < used; i++)
        {
            tb = tb.Append(codes[i]);
        }
        return tb.ToUnicodeString();
    }

    /// <summary>
    /// The <see cref="UnicodeString"/> of a .NET string (Java: from a <c>CharSequence</c>): a
    /// <see cref="Twine8"/>, <see cref="BmpString"/> or <see cref="Twine24"/>, whichever is
    /// narrowest.
    /// </summary>
    /// <exception cref="NotSupportedException">A string outside the BMP is too long (over 2^31 / 3 code points).</exception>
    public static UnicodeString FromCharSequence(string chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var len = chars.Length;
        if (len == 0)
        {
            return EmptyUnicodeString.Instance;
        }
        var width = GetWidth(chars);
        if (width == 8)
        {
            return new Twine8(chars);
        }
        if (width == 16)
        {
            return new BmpString(chars);
        }
        var uLength = GetStringLength(chars);
        if (uLength > int.MaxValue / 3)
        {
            throw new NotSupportedException($"Non-BMP string (length {uLength}) exceeds Saxon limits");
        }
        var triples = new byte[uLength * 3];
        for (int i = 0, j = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                var cp = Utf16CharacterSet.CombinePair(c, chars[++i]);
                triples[j++] = (byte)((cp >> 16) & 0xff);
                triples[j++] = (byte)((cp >> 8) & 0xff);
                triples[j++] = (byte)(cp & 0xff);
            }
            else
            {
                triples[j++] = 0;
                triples[j++] = (byte)((c >> 8) & 0xff);
                triples[j++] = (byte)(c & 0xff);
            }
        }
        return new Twine24(triples);
    }

    /// <summary>
    /// The <see cref="UnicodeString"/> of a .NET string that holds only Latin-1 characters
    /// (the caller warrants none is above 255).
    /// </summary>
    public static UnicodeString FromLatin1(string str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        var bytes = new byte[str.Length];
        for (var i = 0; i < str.Length; i++)
        {
            bytes[i] = (byte)(str[i] & 0xff);
        }
        return new Twine8(bytes);
    }

    /// <summary>The code points of a .NET string, joining surrogate pairs (lazily).</summary>
    /// <exception cref="InvalidOperationException">(While enumerating) a high surrogate isn't followed by a low one.</exception>
    public static IEnumerable<int> CodePoints(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        return Iterate(value);

        static IEnumerable<int> Iterate(string value)
        {
            var i = 0;
            while (i < value.Length)
            {
                int c = value[i++];
                if (Utf16CharacterSet.IsHighSurrogate(c))
                {
                    var d = i < value.Length ? value[i++] : -1;
                    if (!Utf16CharacterSet.IsLowSurrogate(d))
                    {
                        throw new InvalidOperationException($"Unmatched surrogate code value {c} at position {i}");
                    }
                    yield return Utf16CharacterSet.CombinePair((char)c, (char)d);
                }
                else
                {
                    yield return c;
                }
            }
        }
    }

    /// <summary>A string with each character outside printable ASCII shown as a \uXXXX escape, for diagnostics.</summary>
    public static string DiagnosticDisplay(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var fsb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (c is >= (char)0x20 and <= (char)0x7e)
            {
                fsb.Append(c);
            }
            else
            {
                fsb.Append("\\u").Append(((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        return fsb.ToString();
    }

    /// <summary>Inserts a code point (as a surrogate pair if it's outside the BMP) at the start of a builder.</summary>
    public static void PrependWideChar(StringBuilder builder, int ch)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }
        if (ch > 0xffff)
        {
            builder.Insert(0, [Utf16CharacterSet.HighSurrogate(ch), Utf16CharacterSet.LowSurrogate(ch)]);
        }
        else
        {
            builder.Insert(0, (char)ch);
        }
    }

    /// <summary>Inserts a character <paramref name="count"/> times at the start of a builder.</summary>
    public static void PrependRepeated(StringBuilder builder, char ch, int count)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }
        builder.Insert(0, new string(ch, count));
    }

    /// <summary>Appends a character <paramref name="count"/> times to a builder.</summary>
    public static void AppendRepeated(StringBuilder builder, char ch, int count)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }
        builder.Append(ch, count);
    }

    /// <summary>The last code point of a string.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The string is empty.</exception>
    public static int LastCodePoint(UnicodeString str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        return str.CodePointAt(str.Length - 1);
    }

    /// <summary>The position of the last occurrence of a code point in a string, or -1 if there's none.</summary>
    public static long LastIndexOf(UnicodeString str, int codePoint)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        for (var i = str.Length - 1; i >= 0; i--)
        {
            if (str.CodePointAt(i) == codePoint)
            {
                return i;
            }
        }
        return -1L;
    }

    /// <summary>
    /// The characters <paramref name="input"/>[<paramref name="offset"/>..+<paramref name="len"/>]
    /// as the most compact string: if <paramref name="compressWS"/> and they're all whitespace,
    /// possibly a <see cref="CompressedWhitespace"/>; otherwise a <see cref="Twine8"/>,
    /// <see cref="Twine16"/> or <see cref="Twine24"/>. The first thing done to a text node.
    /// </summary>
    public static UnicodeString Compress(char[] input, int offset, int len, bool compressWS)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (len == 0)
        {
            return EmptyUnicodeString.Instance;
        }
        var max = 255;
        var end = offset + len;
        var allWhite = compressWS;
        var surrogates = 0;
        // Find the highest code value, and whether it's all whitespace or has surrogates.
        var k = offset;
        if (compressWS)
        {
            while (k < end)
            {
                if (!IsWhite(input[k]))
                {
                    allWhite = false;
                    break;
                }
                k++;
            }
            if (allWhite)
            {
                return CompressedWhitespace.CompressWS(input, offset, len);
            }
        }
        while (k < end)
        {
            int c = input[k++];
            max |= c;
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                surrogates++;
            }
        }
        if (max < 256)
        {
            var array = new byte[len];
            for (int i = offset, j = 0; i < end;)
            {
                array[j++] = (byte)input[i++];
            }
            return new Twine8(array);
        }
        if (surrogates == 0)
        {
            return new Twine16(input.AsSpan(offset, len).ToArray());
        }
        var triples = new byte[3 * (len - (surrogates / 2))];
        for (int i = offset, j = 0; i < end;)
        {
            var c = input[i++];
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                var cp = Utf16CharacterSet.CombinePair(c, input[i++]);
                triples[j++] = (byte)((cp & 0xffffff) >> 16);
                triples[j++] = (byte)((cp & 0xffff) >> 8);
                triples[j++] = (byte)(cp & 0xff);
            }
            else
            {
                triples[j++] = 0;
                triples[j++] = (byte)((c & 0xffff) >> 8);
                triples[j++] = (byte)(c & 0xff);
            }
        }
        return new Twine24(triples);
    }

    // Java: net.sf.saxon.value.Whitespace.isWhite (space, tab, newline, carriage return), until
    // net.sf.saxon.value is ported.
    private static bool IsWhite(int c) => c is ' ' or '\t' or '\n' or '\r';

    /// <summary>Copies one-byte code points into an array of characters.</summary>
    public static void Copy8To16(byte[] source, int sourcePos, char[] dest, int destPos, int count)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (dest is null)
        {
            throw new ArgumentNullException(nameof(dest));
        }
        var last = sourcePos + count;
        for (int i = sourcePos, j = destPos; i < last;)
        {
            dest[j++] = (char)source[i++];
        }
    }

    /// <summary>
    /// Copies one-byte code points into an array of three bytes per code point;
    /// <paramref name="destPos"/> counts code points, not bytes.
    /// </summary>
    public static void Copy8To24(byte[] source, int sourcePos, byte[] dest, int destPos, int count)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (dest is null)
        {
            throw new ArgumentNullException(nameof(dest));
        }
        var last = sourcePos + count;
        for (int i = sourcePos, j = destPos * 3; i < last;)
        {
            dest[j++] = 0;
            dest[j++] = 0;
            dest[j++] = source[i++];
        }
    }

    /// <summary>
    /// Copies BMP characters (no surrogates) into an array of three bytes per code point;
    /// <paramref name="destPos"/> counts code points, not bytes.
    /// </summary>
    public static void Copy16To24(char[] source, int sourcePos, byte[] dest, int destPos, int count)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (dest is null)
        {
            throw new ArgumentNullException(nameof(dest));
        }
        var last = sourcePos + count;
        for (int i = sourcePos, j = destPos * 3; i < last;)
        {
            var c = source[i++];
            dest[j++] = 0;
            dest[j++] = (byte)((c >> 8) & 0xff);
            dest[j++] = (byte)(c & 0xff);
        }
    }

    /// <summary>A 64-bit hash code of the code points, unrelated to <see cref="UnicodeString.GetHashCode"/>.</summary>
    public static long LongHashCode(UnicodeString str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        long h = 0;
        foreach (var cp in str.CodePoints())
        {
            h = (31L * h) + cp;
        }
        return h;
    }

    /// <summary>
    /// Appends a code point to a builder, as a surrogate pair if it's outside the BMP. New in
    /// the port: Java's <c>StringBuilder.appendCodePoint</c>, which .NET's builder doesn't have.
    /// </summary>
    internal static void AppendCodePoint(StringBuilder sb, int cp)
    {
        if (cp < Utf16CharacterSet.NonBmpMin)
        {
            sb.Append((char)cp);
        }
        else
        {
            sb.Append(Utf16CharacterSet.HighSurrogate(cp)).Append(Utf16CharacterSet.LowSurrogate(cp));
        }
    }

    /// <summary>
    /// Java's <c>String.hashCode()</c> of a .NET string (UTF-16 code units). New in the port:
    /// every <see cref="UnicodeString"/>'s hash code is this, as in SaxonJ, where .NET's own
    /// string hash codes differ from run to run.
    /// </summary>
    internal static int JavaHashCode(string s)
    {
        var h = 0;
        foreach (var c in s)
        {
            h = (31 * h) + c;
        }
        return h;
    }
}
