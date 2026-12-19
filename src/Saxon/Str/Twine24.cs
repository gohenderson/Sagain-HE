// Ported from net/sf/saxon/str/Twine24.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Serialize.CharCode;

namespace Sagain.Str;

/// <summary>
/// A string that can hold any code point up to 24 bits, three bytes per code point (most
/// significant first). It never holds surrogates. At most 2^31 - 1 bytes.
/// </summary>
internal class Twine24 : UnicodeString
{
    private readonly byte[] _bytes;
    private int _cachedHash;

    /// <summary>A string of the given bytes, three per code point (not copied).</summary>
    internal Twine24(byte[] bytes)
    {
        _bytes = bytes;
    }

    /// <summary>
    /// A string of the first <paramref name="used"/> code points of
    /// <paramref name="codePoints"/>, which must not hold surrogates (code points above 65535
    /// come as one value).
    /// </summary>
    public Twine24(int[] codePoints, int used)
        : this(codePoints.AsSpan(0, used))
    {
    }

    /// <summary>A string of the given code points, which must not hold surrogates.</summary>
    public Twine24(ReadOnlySpan<int> codePoints)
    {
        _bytes = new byte[codePoints.Length * 3];
        for (int i = 0, j = 0; i < codePoints.Length; i++, j += 3)
        {
            var c = codePoints[i];
            _bytes[j] = (byte)((c >> 16) & 0xff);
            _bytes[j + 1] = (byte)((c >> 8) & 0xff);
            _bytes[j + 2] = (byte)(c & 0xff);
        }
    }

    /// <summary>The code points, three bytes each, most significant first (Java: <c>getByteArray()</c>).</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <inheritdoc/>
    public override long Length => _bytes.Length / 3;

    /// <inheritdoc/>
    public override int Length32 => _bytes.Length / 3;

    /// <inheritdoc/>
    public override bool IsEmpty => _bytes.Length == 0;

    /// <inheritdoc/>
    public override int Width => 24;

    private int CodePointAtByte(int offset) => (_bytes[offset] << 16) | (_bytes[offset + 1] << 8) | _bytes[offset + 2];

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        var start32 = RequireInt(start);
        var end32 = RequireInt(end);
        CheckSubstringBounds(start, end);
        if (end == start)
        {
            return EmptyUnicodeString.Instance;
        }
        if (start == 0 && end == Length32)
        {
            return this;
        }
        return new Slice24(_bytes, start32, end32);
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var index32 = RequireInt(index);
        if (index32 < 0 || index32 >= Length32)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return CodePointAtByte(index32 * 3);
    }

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        var from32 = RequireNonNegativeInt(from);
        if (from32 >= Length32 || codePoint is < 0 or > 0xffffff)
        {
            return -1;
        }
        var a = (byte)((codePoint >> 16) & 0xff);
        var b = (byte)((codePoint >> 8) & 0xff);
        var c = (byte)(codePoint & 0xff);
        for (var i = from32 * 3; i < _bytes.Length; i += 3)
        {
            if (_bytes[i + 2] == c && _bytes[i + 1] == b && _bytes[i] == a)
            {
                return i / 3;
            }
        }
        return -1;
    }

    /// <summary>
    /// As <see cref="UnicodeString.IndexOf(UnicodeString, long)"/>, except that a negative
    /// <paramref name="from"/> counts as zero (but an empty <paramref name="other"/> still
    /// gives <paramref name="from"/> back unchanged, as in the Java).
    /// </summary>
    public override long IndexOf(UnicodeString other, long from)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var from32 = RequireInt(from);
        if (from32 < 0)
        {
            from32 = 0;
        }
        else if (from32 >= Length32)
        {
            return -1;
        }
        if (other.IsEmpty)
        {
            return from;
        }
        var initial = other.CodePointAt(0);
        var len = RequireInt(other.Length);
        var lastPossible = Length32 - len;
        while (from32 <= lastPossible)
        {
            var i = (int)IndexOf(initial, from32);
            if (i < 0)
            {
                return -1;
            }
            if (HasSubstring(other, i))
            {
                return i;
            }
            from32 = i + 1;
        }
        return -1;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        for (var i = 0; i < _bytes.Length; i += 3)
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
        for (var i = 0; i < _bytes.Length; i += 3)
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
    protected override bool EqualsCore(UnicodeString other)
    {
        if (other is Twine24 t24)
        {
            return GetHashCode() == t24.GetHashCode() && _bytes.AsSpan().SequenceEqual(t24._bytes);
        }
        return base.EqualsCore(other);
    }

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other)
    {
        if (other is Twine24 o)
        {
            var a = _bytes;
            var b = o._bytes;
            var len = Math.Min(a.Length, b.Length);
            for (var i = 0; i < len; i++)
            {
                var diff = a[i] - b[i];
                if (diff != 0)
                {
                    return diff;
                }
            }
            return a.Length.CompareTo(b.Length);
        }
        return base.CompareToCore(other);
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

    internal override void Copy24Bit(byte[] target, int offset) => _bytes.CopyTo(target, offset);

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = RequireNonNegativeInt(from); i < Length32; i++)
        {
            if (predicate(CodePointAtByte(i * 3)))
            {
                return i;
            }
        }
        return -1;
    }
}
