// Ported from net/sf/saxon/serialize/charcode/UTF16CharacterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Serialize.CharCode;

/// <summary>
/// The character set of UTF-16, which can represent every character; and constants and methods
/// for UTF-16 and surrogate pairs (Java: <c>UTF16CharacterSet</c>).
/// </summary>
/// <remarks>
/// Unlike <see cref="char.ConvertFromUtf32(int)"/>, these methods
/// don't check their arguments, as in the Java: Saxon's strings can hold any 24-bit value.
/// </remarks>
public sealed class Utf16CharacterSet : ICharacterSet
{
    private Utf16CharacterSet()
    {
    }

    /// <summary>The single instance.</summary>
    public static Utf16CharacterSet Instance { get; } = new();

    /// <inheritdoc/>
    public bool InCharset(int ch) => true;

    /// <inheritdoc/>
    public string CanonicalName => "UTF-16";

    /// <summary>The first code point outside the Basic Multilingual Plane.</summary>
    public const int NonBmpMin = 0x10000;

    /// <summary>The highest Unicode code point.</summary>
    public const int NonBmpMax = 0x10FFFF;

    /// <summary>The lowest high surrogate.</summary>
    public const char Surrogate1Min = (char)0xD800;

    /// <summary>The highest high surrogate.</summary>
    public const char Surrogate1Max = (char)0xDBFF;

    /// <summary>The lowest low surrogate.</summary>
    public const char Surrogate2Min = (char)0xDC00;

    /// <summary>The highest low surrogate.</summary>
    public const char Surrogate2Max = (char)0xDFFF;

    /// <summary>The code point a surrogate pair stands for.</summary>
    public static int CombinePair(char high, char low) =>
        ((high - Surrogate1Min) * 0x400) + (low - Surrogate2Min) + NonBmpMin;

    /// <summary>The high (first) surrogate of a code point outside the BMP.</summary>
    public static char HighSurrogate(int ch) => (char)(((ch - NonBmpMin) >> 10) + Surrogate1Min);

    /// <summary>The low (second) surrogate of a code point outside the BMP.</summary>
    public static char LowSurrogate(int ch) => (char)(((ch - NonBmpMin) & 0x3FF) + Surrogate2Min);

    /// <summary>Whether a value is a high or low surrogate.</summary>
    public static bool IsSurrogate(int c) => (c & 0xF800) == 0xD800;

    /// <summary>Whether a value is a high (first) surrogate.</summary>
    public static bool IsHighSurrogate(int ch) => ch is >= Surrogate1Min and <= Surrogate1Max;

    /// <summary>Whether a value is a low (second) surrogate.</summary>
    public static bool IsLowSurrogate(int ch) => ch is >= Surrogate2Min and <= Surrogate2Max;
}
