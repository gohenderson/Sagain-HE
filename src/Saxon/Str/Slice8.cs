// Ported from net/sf/saxon/str/Slice8.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Str;

/// <summary>
/// Part of an array of Latin-1 bytes, one per code point: what a substring of a
/// <see cref="Twine8"/> gives, without copying.
/// </summary>
/// <param name="bytes">The array (shared, not copied).</param>
/// <param name="start">The first position of the slice.</param>
/// <param name="end">The position after the slice.</param>
public sealed class Slice8(byte[] bytes, int start, int end) : UnicodeString
{
    private readonly byte[] _bytes = bytes;
    private int _cachedHash;

    /// <inheritdoc/>
    public override long Length => end - start;

    /// <inheritdoc/>
    public override int Width => 8;

    /// <summary>The whole underlying array (Java: <c>getByteArray()</c>).</summary>
    public ReadOnlySpan<byte> UnderlyingBytes => _bytes;

    /// <summary>A copy of the slice's bytes (Java: <c>asByteArray()</c>).</summary>
    public byte[] ToByteArray() => _bytes.AsSpan(start, end - start).ToArray();

    /// <summary>The position of the slice's first byte in the array (Java: <c>getStart()</c>).</summary>
    public int Start => start;

    /// <summary>The position after the slice's last byte in the array (Java: <c>getEnd()</c>).</summary>
    public int End => end;

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        if (codePoint > 255)
        {
            return -1;
        }
        var b = (byte)(codePoint & 0xff);
        for (var i = start + RequireNonNegativeInt(from); i < end; i++)
        {
            if (_bytes[i] == b)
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
        return _bytes[start + index32];
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        return end == start
            ? EmptyUnicodeString.Instance
            : new Slice8(_bytes, RequireInt(start) + Start, RequireInt(end) + Start);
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
            if (predicate(_bytes[i]))
            {
                return i - start;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        for (var i = start; i < end; i++)
        {
            yield return _bytes[i];
        }
    }

    internal override void Copy8Bit(byte[] target, int offset) => Array.Copy(_bytes, start, target, offset, end - start);

    internal override void Copy16Bit(char[] target, int offset)
    {
        for (int i = start, j = offset; i < end;)
        {
            target[j++] = (char)_bytes[i++];
        }
    }

    internal override void Copy24Bit(byte[] target, int offset)
    {
        for (int i = start, j = offset; i < end;)
        {
            target[j++] = 0;
            target[j++] = 0;
            target[j++] = _bytes[i++];
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        for (int i = start, j = offset; i < end;)
        {
            target[j++] = _bytes[i++];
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
            h = (31 * h) + _bytes[i];
        }
        return _cachedHash = h;
    }

    /// <inheritdoc/>
    public override string ToString() => StringTool.Latin1.GetString(_bytes, start, end - start);
}
