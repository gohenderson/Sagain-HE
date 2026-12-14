// Ported from net/sf/saxon/str/BMPString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Serialize.CharCode;

namespace Saxon.Str;

/// <summary>
/// A <see cref="UnicodeString"/> over a .NET string that holds only BMP characters (no
/// surrogates), so its code points are its <see cref="char"/>s (Java: <c>BMPString</c>, renamed
/// as .NET names acronyms).
/// </summary>
internal class BmpString : UnicodeString
{
    private readonly string _baseString;

    /// <summary>A string over <paramref name="baseString"/>, which must hold no surrogates.</summary>
    protected internal BmpString(string baseString)
    {
        if (baseString is null)
        {
            throw new ArgumentNullException(nameof(baseString));
        }
        _baseString = baseString;
    }

    /// <summary>A string over <paramref name="baseString"/>, which must hold no surrogates.</summary>
    public static UnicodeString Of(string baseString)
    {
        if (baseString is null)
        {
            throw new ArgumentNullException(nameof(baseString));
        }
        System.Diagnostics.Debug.Assert(!HasSurrogates(baseString), "BmpString holds no surrogates");
        return new BmpString(baseString);
    }

    private static bool HasSurrogates(string s)
    {
        foreach (var c in s)
        {
            if (Utf16CharacterSet.IsSurrogate(c))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override long Length => _baseString.Length;

    /// <inheritdoc/>
    public override bool IsEmpty => _baseString.Length == 0;

    /// <inheritdoc/>
    public override int Width => 16;

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints() => StringTool.CodePoints(_baseString);

    /// <inheritdoc/>
    public override long IndexOf(int codePoint) =>
        codePoint > 65535 ? -1 : _baseString.IndexOf((char)codePoint);

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        // Java's String.indexOf(ch, from) takes any from; .NET's throws outside 0..Length. As
        // in the Java, a negative code point is cast to a char (so -1 finds U+FFFF).
        var from32 = Math.Max(RequireInt(from), 0);
        if (codePoint > 65535 || from32 >= _baseString.Length)
        {
            return -1;
        }
        return _baseString.IndexOf((char)codePoint, from32);
    }

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        for (var i = RequireNonNegativeInt(from); i < _baseString.Length; i++)
        {
            if (predicate(_baseString[i]))
            {
                return i;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var index32 = RequireInt(index);
        if (index32 < 0 || index32 >= _baseString.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _baseString[index32];
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        var start32 = RequireInt(start);
        var end32 = RequireInt(end);
        CheckSubstringBounds(start, end);
        return new BmpString(_baseString.Substring(start32, end32 - start32));
    }

    /// <summary>This string followed by <paramref name="other"/>; two BMP strings make a BMP string.</summary>
    public override UnicodeString Concat(UnicodeString other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return other is BmpString b
            ? new BmpString(_baseString + b._baseString)
            : new UnicodeBuilder().Append(this).Append(other).ToUnicodeString();
    }

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other) =>
        other is BmpString b ? string.CompareOrdinal(_baseString, b._baseString) : base.CompareToCore(other);

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) =>
        other is BmpString b ? _baseString == b._baseString : base.EqualsCore(other);

    /// <inheritdoc/>
    public override int GetHashCode() => StringTool.JavaHashCode(_baseString);

    /// <summary>The .NET string.</summary>
    public override string ToString() => _baseString;

    internal override void Copy16Bit(char[] target, int offset) => _baseString.CopyTo(0, target, offset, _baseString.Length);

    internal override void Copy24Bit(byte[] target, int offset)
    {
        for (int i = 0, j = offset; i < _baseString.Length;)
        {
            var c = _baseString[i++];
            target[j++] = 0;
            target[j++] = (byte)(c >> 8);
            target[j++] = (byte)(c & 0xff);
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        for (int i = 0, j = offset; i < _baseString.Length;)
        {
            target[j++] = _baseString[i++];
        }
    }
}
