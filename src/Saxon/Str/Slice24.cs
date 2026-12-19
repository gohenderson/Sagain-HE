// Ported from net/sf/saxon/str/Slice24.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Serialize.CharCode;

namespace Sagain.Str;

/// <summary>
/// Part of an array of code points held three bytes each: what a substring of a
/// <see cref="Twine24"/> gives, without copying.
/// </summary>
/// <param name="bytes">The array, three bytes per code point (shared, not copied).</param>
/// <param name="start">The first code point of the slice (a code point position, not a byte position).</param>
/// <param name="end">The code point position after the slice.</param>
internal sealed class Slice24(byte[] bytes, int start, int end) : UnicodeString
{
    private readonly byte[] _bytes = bytes;
    private int _cachedHash;

    // The code point positions in the array, for methods whose parameters have the same names.
    private int SliceStart => start;

    /// <inheritdoc/>
    public override long Length => end - start;

    /// <inheritdoc/>
    public override int Width => 24;

    private int CodePointAtByte(int offset) => (_bytes[offset] << 16) | (_bytes[offset + 1] << 8) | _bytes[offset + 2];

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        var b0 = (byte)((codePoint >> 16) & 0xff);
        var b1 = (byte)((codePoint >> 8) & 0xff);
        var b2 = (byte)(codePoint & 0xff);
        for (var i = (start + RequireNonNegativeInt(from)) * 3; i < end * 3; i += 3)
        {
            if (_bytes[i + 2] == b2 && _bytes[i + 1] == b1 && _bytes[i] == b0)
            {
                return (i / 3) - start;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = (start + RequireInt(from)) * 3; i < end * 3; i += 3)
        {
            if (predicate(CodePointAtByte(i)))
            {
                return (i / 3) - start;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var index32 = RequireInt(index);
        if (index32 < 0 || index32 >= Length32)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return CodePointAtByte((start + index32) * 3);
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        return end == start
            ? EmptyUnicodeString.Instance
            : new Slice24(_bytes, RequireInt(start) + SliceStart, RequireInt(end) + SliceStart);
    }

    internal override void Copy24Bit(byte[] target, int offset) => Array.Copy(_bytes, start * 3, target, offset, (end - start) * 3);

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        for (var i = start * 3; i < end * 3; i += 3)
        {
            yield return CodePointAtByte(i);
        }
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (_cachedHash != 0)
        {
            return _cachedHash;
        }
        var h = 0;
        for (var i = start * 3; i < end * 3; i += 3)
        {
            var cp = CodePointAtByte(i);
            if ((cp & 0xff0000) != 0)
            {
                h = (31 * h) + Utf16CharacterSet.HighSurrogate(cp);
                h = (31 * h) + Utf16CharacterSet.LowSurrogate(cp);
            }
            else
            {
                h = (31 * h) + cp;
            }
        }
        return _cachedHash = h;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder(Length32);
        foreach (var cp in CodePoints())
        {
            StringTool.AppendCodePoint(sb, cp);
        }
        return sb.ToString();
    }
}
