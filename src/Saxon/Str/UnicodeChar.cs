// Ported from net/sf/saxon/str/UnicodeChar.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Serialize.CharCode;

namespace Sagain.Str;

/// <summary>A string of one code point.</summary>
/// <param name="codePoint">The code point (Java: <c>codepoint</c>).</param>
internal sealed class UnicodeChar(int codePoint) : UnicodeString
{
    /// <summary>The code point (Java: <c>getCodepoint()</c>).</summary>
    public int CodePoint { get; } = codePoint;

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints() => [CodePoint];

    /// <inheritdoc/>
    public override long Length => 1;

    /// <inheritdoc/>
    public override int Width => CodePoint switch
    {
        < 128 => 7,
        < 256 => 8,
        < 65536 => 16,
        _ => 24,
    };

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from) => CodePoint == codePoint && from <= 0 ? 0 : -1;

    /// <inheritdoc/>
    public override int CodePointAt(long index) =>
        index == 0
            ? CodePoint
            : throw new ArgumentOutOfRangeException(nameof(index), index, "Only valid index for a single-character string is zero");

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        return start == 0 && end == 1 ? this : EmptyUnicodeString.Instance;
    }

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return from == 0 && predicate(CodePoint) ? 0 : -1;
    }

    /// <inheritdoc/>
    public override string ToString() =>
        CodePoint < 65536
            ? ((char)CodePoint).ToString()
            : string.Concat(Utf16CharacterSet.HighSurrogate(CodePoint), Utf16CharacterSet.LowSurrogate(CodePoint));

    internal override void Copy8Bit(byte[] target, int offset) => target[offset] = (byte)(CodePoint & 0xFF);

    internal override void Copy16Bit(char[] target, int offset) => target[offset] = (char)CodePoint;

    internal override void Copy24Bit(byte[] target, int offset)
    {
        target[offset] = (byte)(CodePoint >> 16);
        target[offset + 1] = (byte)(CodePoint >> 8);
        target[offset + 2] = (byte)(CodePoint & 0xff);
    }

    internal override void Copy32Bit(int[] target, int offset) => target[offset] = CodePoint;
}
