// Ported from net/sf/saxon/str/StringConstants.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Str;

/// <summary>Strings and ASCII byte sequences that Saxon uses often.</summary>
/// <remarks>
/// The byte sequences are <see cref="ReadOnlySpan{T}"/> properties over constant data, where
/// the Java has <c>byte[]</c> fields, so callers can't change them.
/// </remarks>
public static class StringConstants
{
    /// <summary>The ASCII bytes of a string (Java: <c>bytes</c>).</summary>
    public static byte[] Bytes(string s) => Encoding.ASCII.GetBytes(s);

    /// <summary>" ".</summary>
    public static UnicodeString SingleSpace { get; } = new UnicodeChar(' ');

    /// <summary>A newline.</summary>
    public static UnicodeString Newline { get; } = new UnicodeChar('\n');

    /// <summary>"true".</summary>
    public static UnicodeString True { get; } = new Twine8(Bytes("true"));

    /// <summary>"false".</summary>
    public static UnicodeString False { get; } = new Twine8(Bytes("false"));

    /// <summary>"1".</summary>
    public static UnicodeString One { get; } = new UnicodeChar('1');

    /// <summary>"0".</summary>
    public static UnicodeString Zero { get; } = new UnicodeChar('0');

    /// <summary>"null".</summary>
    public static UnicodeString Null { get; } = new Twine8(Bytes("null"));

    /// <summary>"0123456789".</summary>
    public static UnicodeString ZeroToNine { get; } = new Twine8(Bytes("0123456789"));

    /// <summary>".".</summary>
    public static UnicodeString Dot { get; } = new UnicodeChar('.');

    /// <summary>",".</summary>
    public static UnicodeString Comma { get; } = new UnicodeChar(',');

    /// <summary>"-9223372036854775808", the decimal form of <see cref="long.MinValue"/>.</summary>
    public static UnicodeString MinLong { get; } = new Twine8(Bytes("-9223372036854775808"));

    /// <summary>".0".</summary>
    public static UnicodeString PointZero { get; } = new Twine8(Bytes(".0"));

    /// <summary>"*".</summary>
    public static UnicodeString Asterisk { get; } = new UnicodeChar('*');

    /// <summary>"&lt;!--".</summary>
    public static ReadOnlySpan<byte> CommentStart => "<!--"u8;

    /// <summary>"--&gt;".</summary>
    public static ReadOnlySpan<byte> CommentEnd => "-->"u8;

    /// <summary>"--".</summary>
    public static ReadOnlySpan<byte> TwoHyphens => "--"u8;

    /// <summary>"&lt;?".</summary>
    public static ReadOnlySpan<byte> PiStart => "<?"u8;

    /// <summary>"?&gt;".</summary>
    public static ReadOnlySpan<byte> PiEnd => "?>"u8;

    /// <summary>"&gt;&lt;/".</summary>
    public static ReadOnlySpan<byte> EmptyTagMiddle => "></"u8;

    /// <summary>"/&gt;".</summary>
    public static ReadOnlySpan<byte> EmptyTagEnd => "/>"u8;

    /// <summary>" /&gt;".</summary>
    public static ReadOnlySpan<byte> EmptyTagEndXhtml => " />"u8;

    /// <summary>"&lt;/".</summary>
    public static ReadOnlySpan<byte> EndTagStart => "</"u8;

    /// <summary>"&amp;lt;".</summary>
    public static ReadOnlySpan<byte> EscapeLt => "&lt;"u8;

    /// <summary>"&amp;gt;".</summary>
    public static ReadOnlySpan<byte> EscapeGt => "&gt;"u8;

    /// <summary>"&amp;amp;".</summary>
    public static ReadOnlySpan<byte> EscapeAmp => "&amp;"u8;

    /// <summary>"&amp;#xA;".</summary>
    public static ReadOnlySpan<byte> EscapeNl => "&#xA;"u8;

    /// <summary>"&amp;#xD;".</summary>
    public static ReadOnlySpan<byte> EscapeCr => "&#xD;"u8;

    /// <summary>"&amp;#x9;".</summary>
    public static ReadOnlySpan<byte> EscapeTab => "&#x9;"u8;

    /// <summary>"&amp;#34;".</summary>
    public static ReadOnlySpan<byte> EscapeQuot => "&#34;"u8;

    /// <summary>"&amp;#39;".</summary>
    public static ReadOnlySpan<byte> EscapeApos => "&#39;"u8;

    /// <summary>"&amp;nbsp;".</summary>
    public static ReadOnlySpan<byte> EscapeNbsp => "&nbsp;"u8;
}
