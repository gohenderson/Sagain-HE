// Ported from net/sf/saxon/str/Slice16.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// Part of an array of BMP characters, one per code point: what a substring of a
/// <see cref="Twine16"/> gives, without copying.
/// </summary>
/// <param name="chars">The array (shared, not copied; no surrogates).</param>
/// <param name="start">The first position of the slice.</param>
/// <param name="end">The position after the slice.</param>
public sealed class Slice16(char[] chars, int start, int end) : UnicodeString
{
    private readonly char[] _chars = chars;
    private int _cachedHash;

    /// <inheritdoc/>
    public override long Length => end - start;

    /// <inheritdoc/>
    public override int Width => 16;

    /// <summary>The whole underlying array (Java: <c>getCharArray()</c>).</summary>
    public ReadOnlySpan<char> UnderlyingChars => _chars;

    /// <summary>The position of the slice's first character in the array (Java: <c>getStart()</c>).</summary>
    public int Start => start;

    /// <summary>The position after the slice's last character in the array (Java: <c>getEnd()</c>).</summary>
    public int End => end;

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        if (codePoint > 65535)
        {
            return -1;
        }
        var c = (char)(codePoint & 0xffff);
        for (var i = start + RequireNonNegativeInt(from); i < end; i++)
        {
            if (_chars[i] == c)
            {
                return i - start;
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
        return _chars[start + index32];
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        return end == start
            ? EmptyUnicodeString.Instance
            : new Slice16(_chars, RequireInt(start) + Start, RequireInt(end) + Start);
    }

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = RequireNonNegativeInt(from) + start; i < end; i++)
        {
            if (predicate(_chars[i]))
            {
                return i - start;
            }
        }
        return -1;
    }

    internal override void Copy16Bit(char[] target, int offset) => Array.Copy(_chars, start, target, offset, end - start);

    internal override void Copy24Bit(byte[] target, int offset)
    {
        for (int i = start, j = offset; i < end;)
        {
            var c = _chars[i++];
            target[j++] = 0;
            target[j++] = (byte)(c >> 8);
            target[j++] = (byte)(c & 0xff);
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        for (int i = start, j = offset; i < end;)
        {
            target[j++] = _chars[i++];
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        for (var i = start; i < end; i++)
        {
            yield return _chars[i];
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
        for (var i = start; i < end; i++)
        {
            h = (31 * h) + _chars[i];
        }
        return _cachedHash = h;
    }

    /// <inheritdoc/>
    public override string ToString() => new(_chars, start, end - start);
}
