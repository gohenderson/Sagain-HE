// Ported from net/sf/saxon/str/Twine16.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// A string whose code points are all in the Basic Multilingual Plane (0-65535, no
/// surrogates), held one <see cref="char"/> per code point. At most 2^31 - 1 code points.
/// </summary>
public class Twine16 : UnicodeString
{
    private readonly char[] _chars;
    private int _cachedHash;

    /// <summary>A string of the given characters (not copied; no surrogates).</summary>
    internal Twine16(char[] chars)
    {
        _chars = chars;
    }

    /// <summary>
    /// A string of <paramref name="len"/> characters of <paramref name="chars"/> from
    /// <paramref name="start"/>, copied. The caller warrants there are no surrogates.
    /// </summary>
    public Twine16(char[] chars, int start, int len)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        _chars = chars.AsSpan(start, len).ToArray();
    }

    /// <summary>A string of the given characters (copied; no surrogates).</summary>
    public Twine16(ReadOnlySpan<char> chars)
    {
        _chars = chars.ToArray();
    }

    /// <summary>The code points, one <see cref="char"/> each (Java: <c>getCharArray()</c>).</summary>
    public ReadOnlySpan<char> Chars => _chars;

    /// <inheritdoc/>
    public override long Length => _chars.Length;

    /// <inheritdoc/>
    public override int Length32 => _chars.Length;

    /// <inheritdoc/>
    public override bool IsEmpty => _chars.Length == 0;

    /// <inheritdoc/>
    public override int Width => 16;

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
        return new Slice16(_chars, start32, end32);
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var index32 = RequireInt(index);
        if (index32 < 0 || index32 >= Length32)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _chars[index32];
    }

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        if (codePoint is < 0 or > 65535)
        {
            return -1;
        }
        var from32 = RequireNonNegativeInt(from);
        if (from32 >= _chars.Length)
        {
            return -1;
        }
        return Array.IndexOf(_chars, (char)codePoint, from32);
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

    internal override void Copy16Bit(char[] target, int offset) => _chars.CopyTo(target, offset);

    internal override void Copy24Bit(byte[] target, int offset)
    {
        for (int i = 0, j = offset; i < _chars.Length;)
        {
            var c = _chars[i++];
            target[j++] = 0;
            target[j++] = (byte)(c >> 8);
            target[j++] = (byte)(c & 0xff);
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        for (int i = 0, j = offset; i < _chars.Length;)
        {
            target[j++] = _chars[i++];
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        foreach (var c in _chars)
        {
            yield return c;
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
        foreach (int cp in _chars)
        {
            h = (31 * h) + cp;
        }
        return _cachedHash = h;
    }

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) =>
        other is Twine16 t16 ? _chars.AsSpan().SequenceEqual(t16._chars) : base.EqualsCore(other);

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other)
    {
        if (other is Twine16 o)
        {
            var a = _chars;
            var b = o._chars;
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
    public override string ToString() => new(_chars);

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = RequireNonNegativeInt(from); i < _chars.Length; i++)
        {
            if (predicate(_chars[i]))
            {
                return i;
            }
        }
        return -1;
    }
}
