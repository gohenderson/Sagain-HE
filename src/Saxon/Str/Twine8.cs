// Ported from net/sf/saxon/str/Twine8.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Str;

/// <summary>
/// A string whose code points are all 0-255 (Latin-1), held one byte per code point. At most
/// 2^31 - 1 code points.
/// </summary>
public class Twine8 : UnicodeString
{
    private readonly byte[] _bytes;
    private int _cachedHash;

    /// <summary>
    /// A string of the given Latin-1 bytes. The array isn't copied: the caller must not change
    /// it afterwards.
    /// </summary>
    public Twine8(byte[] bytes)
    {
        if (bytes is null)
        {
            throw new ArgumentNullException(nameof(bytes));
        }
        _bytes = bytes;
    }

    /// <summary>A string of the bytes from <paramref name="start"/> up to <paramref name="end"/> (copied).</summary>
    public Twine8(byte[] bytes, int start, int end)
        : this(bytes.AsSpan(start, end - start).ToArray())
    {
    }

    /// <summary>
    /// A string of <paramref name="chars"/>, which must all be 255 or less (Java: the
    /// <c>char[]</c> constructor with a start and length).
    /// </summary>
    /// <exception cref="ArgumentException">A character is above 255.</exception>
    public Twine8(ReadOnlySpan<char> chars)
    {
        _bytes = new byte[chars.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            int c = chars[i];
            if (c > 255)
            {
                throw new ArgumentException("A Twine8 holds only characters up to 255", nameof(chars));
            }
            _bytes[i] = (byte)c;
        }
    }

    /// <summary>A string of <paramref name="str"/>, whose characters must all be 255 or less.</summary>
    public Twine8(string str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        _bytes = StringTool.Latin1.GetBytes(str);
    }

    /// <summary>The code points, one byte each (Java: <c>getByteArray()</c>).</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    internal byte[] ByteArray => _bytes;

    /// <inheritdoc/>
    public override long Length => _bytes.Length;

    /// <inheritdoc/>
    public override int Length32 => _bytes.Length;

    /// <inheritdoc/>
    public override bool IsEmpty => _bytes.Length == 0;

    /// <inheritdoc/>
    public override int Width => 8;

    internal override void Copy8Bit(byte[] target, int offset) => _bytes.CopyTo(target, offset);

    internal override void Copy16Bit(char[] target, int offset)
    {
        for (int i = 0, j = offset; i < _bytes.Length;)
        {
            target[j++] = (char)_bytes[i++];
        }
    }

    internal override void Copy24Bit(byte[] target, int offset)
    {
        for (int i = 0, j = offset; i < _bytes.Length;)
        {
            target[j++] = 0;
            target[j++] = 0;
            target[j++] = _bytes[i++];
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        for (int i = 0, j = offset; i < _bytes.Length;)
        {
            target[j++] = _bytes[i++];
        }
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        var len = Length;
        if (start < 0 || end < start || end > len)
        {
            throw new ArgumentOutOfRangeException(nameof(start), $"Substring({start}, {end}) of a string of length {len}");
        }
        if (end == start)
        {
            return EmptyUnicodeString.Instance;
        }
        if (start == 0 && end == len)
        {
            return this;
        }
        return new Slice8(_bytes, RequireInt(start), RequireInt(end));
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var index32 = RequireInt(index);
        if (index32 < 0 || index32 >= Length32)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _bytes[index32];
    }

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        var from32 = RequireNonNegativeInt(from);
        if (from32 >= Length32 || codePoint is < 0 or > 255)
        {
            return -1;
        }
        return Array.IndexOf(_bytes, (byte)codePoint, from32);
    }

    /// <summary>
    /// As <see cref="UnicodeString.IndexOf(UnicodeString, long)"/>, except that a negative
    /// <paramref name="from"/> counts as zero.
    /// </summary>
    public override long IndexOf(UnicodeString other, long from)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (from < 0)
        {
            from = 0;
        }
        else if (from >= Length)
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
        while (from <= lastPossible)
        {
            var i = IndexOf(initial, from);
            if (i < 0)
            {
                return -1;
            }
            if (HasSubstring(other, i))
            {
                return i;
            }
            from = i + 1;
        }
        return -1;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        foreach (var b in _bytes)
        {
            yield return b;
        }
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (_cachedHash != 0)
        {
            return _cachedHash;
        }
        return _cachedHash = base.GetHashCode();
    }

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other)
    {
        if (other is Twine8 t8)
        {
            if (_bytes.Length != t8._bytes.Length)
            {
                return false;
            }
            if (_cachedHash != 0 && t8._cachedHash != 0 && _cachedHash != t8._cachedHash)
            {
                return false;
            }
            return _bytes.AsSpan().SequenceEqual(t8._bytes);
        }
        return base.EqualsCore(other);
    }

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other)
    {
        if (other is Twine8 o)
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
    public override string ToString() => StringTool.Latin1.GetString(_bytes);

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = RequireNonNegativeInt(from); i < _bytes.Length; i++)
        {
            if (predicate(_bytes[i]))
            {
                return i;
            }
        }
        return -1;
    }
}
