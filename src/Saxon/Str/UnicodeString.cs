// Ported from net/sf/saxon/str/UnicodeString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Sagain.Expr.Sort;
using Sagain.Serialize.CharCode;
using Sagain.Value;

namespace Sagain.Str;

/// <summary>
/// A sequence of Unicode code points that can be addressed by code point: XPath's idea of a
/// string. Positions and lengths count code points, never UTF-16 code units, so a character
/// outside the Basic Multilingual Plane counts once.
/// </summary>
/// <remarks>
/// <para>The type is ready for code points up to 2^31 and lengths up to 2^63; the
/// implementations set lower limits (most hold at most 2^31 - 1 code points).</para>
/// <para>Equality, hash codes and ordering are by code point, and every implementation agrees
/// with every other: a <see cref="Twine8"/> equals a <see cref="StringView"/> with the same
/// characters, and has the same hash code. The hash code is Java's <c>String.hashCode()</c>
/// of the UTF-16 form, as in SaxonJ.</para>
/// <para>Differences from the Java: Java <c>codePoints()</c> returns an <c>IntIterator</c> and
/// <c>iterate()</c> a <c>PositiveIntIterator</c>; here <see cref="CodePoints"/> returns an
/// <see cref="IEnumerable{T}"/> and there's no <c>iterate()</c>. See ARCHITECTURE.md.</para>
/// </remarks>
internal abstract class UnicodeString : IAtomicMatchKey, IEquatable<UnicodeString>, IComparable<UnicodeString>
{
    /// <summary>
    /// Makes sure the string can count its code points. Usually returns this string; it may
    /// return another holding the same characters.
    /// </summary>
    public virtual UnicodeString Tidy() => this;

    /// <summary>An equivalent string in the most economical representation available.</summary>
    public virtual UnicodeString Economize() => this;

    /// <summary>The number of code points in the string.</summary>
    public abstract long Length { get; }

    /// <summary>The number of code points, as an <see cref="int"/>.</summary>
    /// <exception cref="NotSupportedException">The string is longer than 2^31 - 1 code points.</exception>
    public virtual int Length32 => RequireInt(Length);

    /// <summary>An estimate of the length, for allocating space: here, the actual length.</summary>
    public virtual long EstimatedLength => Length;

    /// <summary>Whether the string has no code points.</summary>
    public virtual bool IsEmpty => Length == 0;

    /// <summary>
    /// The number of bits needed to hold every code point in the string (Java:
    /// <c>getWidth()</c>): 7 for ASCII, 8 for Latin-1, 16 for the BMP, 24 for any code point
    /// (0 for an empty string).
    /// </summary>
    public abstract int Width { get; }

    /// <summary>The position of the first occurrence of a code point, or -1 if there's none.</summary>
    public virtual long IndexOf(int codePoint) => IndexOf(codePoint, 0);

    /// <summary>
    /// The position of the first occurrence of a code point at or after <paramref name="from"/>,
    /// or -1 if there's none. A negative <paramref name="from"/> counts as zero; one at or past
    /// the end gives -1.
    /// </summary>
    public abstract long IndexOf(int codePoint, long from);

    /// <summary>
    /// The position of the first code point at or after <paramref name="from"/> that satisfies a
    /// predicate, or -1 if there's none.
    /// </summary>
    public abstract long IndexWhere(Predicate<int> predicate, long from);

    /// <summary>
    /// The first position at or after <paramref name="from"/> where <paramref name="other"/>
    /// occurs in this string, comparing code points; -1 if it doesn't, or if
    /// <paramref name="from"/> is negative or not before the end of this string.
    /// </summary>
    public virtual long IndexOf(UnicodeString other, long from)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (from < 0 || from >= Length)
        {
            return -1;
        }
        if (other.IsEmpty)
        {
            return from;
        }
        var initial = other.CodePointAt(0);
        var len = other.Length;
        var lastPossible = Length - len;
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

    /// <summary>
    /// Whether <paramref name="other"/> occurs in this string starting at
    /// <paramref name="offset"/>. It's false, not an error, if <paramref name="other"/> would run
    /// past the end.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is negative or past the end.</exception>
    public virtual bool HasSubstring(UnicodeString other, long offset)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (offset < 0 || offset > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }
        var len = other.Length;
        if (len + offset > Length)
        {
            return false;
        }
        for (long k = 0; k < len; k++)
        {
            if (CodePointAt(offset + k) != other.CodePointAt(k))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The string's code points, in order (lazily).</summary>
    public abstract IEnumerable<int> CodePoints();

    /// <summary>The code point at a position (counting code points from zero).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is out of range.</exception>
    public abstract int CodePointAt(long index);

    /// <summary>The code points from <paramref name="start"/> to the end.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is out of range.</exception>
    public virtual UnicodeString Substring(long start) => Substring(start, Length);

    /// <summary>
    /// The code points from <paramref name="start"/> up to but not including
    /// <paramref name="end"/>, with the same rules as Java's <c>String.substring</c> (note: an
    /// end position, not a length as in <see cref="string.Substring(int, int)"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The positions are out of range.</exception>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The Java's name, as Range.End; it clashes only with VB's End.")]
    public abstract UnicodeString Substring(long start, long end);

    /// <summary>The code points before <paramref name="end"/>.</summary>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The Java's name, as Range.End; it clashes only with VB's End.")]
    public virtual UnicodeString Prefix(long end) => Substring(0, end);

    /// <summary>This string followed by <paramref name="other"/>, as a new string.</summary>
    public virtual UnicodeString Concat(UnicodeString other) => ZenoString.Of(this).Concat(other);

    /// <summary>Throws unless <c>0 &lt;= start &lt;= end &lt;= Length</c>.</summary>
    protected void CheckSubstringBounds(long start, long end)
    {
        if (start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "UnicodeString.Substring(): start < 0");
        }
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, $"UnicodeString.Substring(): end < start ({start})");
        }
        if (end > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, $"UnicodeString.Substring(): end > length ({Length})");
        }
    }

    /// <inheritdoc/>
    public sealed override bool Equals(object? obj) => obj is UnicodeString other && Equals(other);

    /// <summary>Whether the two strings have the same code points (XPath's codepoint collation).</summary>
    public bool Equals(UnicodeString? other) => other is not null && (ReferenceEquals(this, other) || EqualsCore(other));

    /// <summary>
    /// Compares code points with another string (Java: <c>equals</c>). Implementations override
    /// it for faster comparisons between strings of the same kind.
    /// </summary>
    protected virtual bool EqualsCore(UnicodeString other)
    {
        if (Length != other.Length)
        {
            return false;
        }
        using var iter1 = CodePoints().GetEnumerator();
        using var iter2 = other.CodePoints().GetEnumerator();
        while (true)
        {
            var more1 = iter1.MoveNext();
            var more2 = iter2.MoveNext();
            if (more1 && more2)
            {
                if (iter1.Current != iter2.Current)
                {
                    return false;
                }
            }
            else
            {
                return !(more1 || more2);
            }
        }
    }

    /// <summary>
    /// The hash code, the same for every implementation: Java's <c>String.hashCode()</c> of the
    /// string in UTF-16, so a code point outside the BMP is hashed as its surrogate pair.
    /// </summary>
    public override int GetHashCode()
    {
        var h = 0;
        foreach (var cp in CodePoints())
        {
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
        return h;
    }

    /// <summary>A 64-bit hash code, unrelated to <see cref="GetHashCode"/>.</summary>
    public virtual long LongHashCode() => StringTool.LongHashCode(this);

    /// <summary>
    /// Compares code point by code point: negative if this string comes first, zero if they're
    /// equal, positive if <paramref name="other"/> comes first. A null string comes first.
    /// </summary>
    public int CompareTo(UnicodeString? other) => other is null ? 1 : CompareToCore(other);

    /// <summary>Whether two strings have the same code points (or are both null).</summary>
    public static bool operator ==(UnicodeString? left, UnicodeString? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Whether two strings differ.</summary>
    public static bool operator !=(UnicodeString? left, UnicodeString? right) => !(left == right);

    /// <summary>Whether <paramref name="left"/> comes before <paramref name="right"/> by code point.</summary>
    public static bool operator <(UnicodeString? left, UnicodeString? right) =>
        left is null ? right is not null : left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> comes before <paramref name="right"/> or equals it.</summary>
    public static bool operator <=(UnicodeString? left, UnicodeString? right) => left is null || left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> comes after <paramref name="right"/> by code point.</summary>
    public static bool operator >(UnicodeString? left, UnicodeString? right) => left is not null && left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> comes after <paramref name="right"/> or equals it.</summary>
    public static bool operator >=(UnicodeString? left, UnicodeString? right) =>
        left is null ? right is null : left.CompareTo(right) >= 0;

    /// <summary>The string as a .NET string (UTF-16).</summary>
    public abstract override string ToString();

    /// <summary>
    /// Compares with another string (Java: <c>compareTo</c>). Implementations override it for
    /// faster comparisons between strings of the same kind.
    /// </summary>
    protected virtual int CompareToCore(UnicodeString other)
    {
        using var iter1 = CodePoints().GetEnumerator();
        using var iter2 = other.CodePoints().GetEnumerator();
        while (true)
        {
            var more1 = iter1.MoveNext();
            var more2 = iter2.MoveNext();
            if (more1 && more2)
            {
                var diff = iter1.Current - iter2.Current;
                if (diff != 0)
                {
                    return diff;
                }
            }
            else if (!more1 && !more2)
            {
                return 0;
            }
            else
            {
                return more1 ? 1 : -1;
            }
        }
    }

    /// <summary>
    /// The code points as bytes, three per code point (most significant first), as a collation
    /// key for the codepoint collation. (Java: the private <c>getCodepointCollationKey()</c>,
    /// used by <c>asAtomic()</c>, which comes with <c>net.sf.saxon.value</c>.)
    /// </summary>
    internal byte[] GetCodepointCollationKey()
    {
        var prep = Tidy();
        var len = RequireInt(prep.Length);
        var result = new byte[len * 3];
        var j = 0;
        foreach (var c in prep.CodePoints())
        {
            result[j++] = (byte)(c >> 16);
            result[j++] = (byte)(c >> 8);
            result[j++] = (byte)c;
        }
        return result;
    }

    /// <summary>
    /// The string's codepoint collation key as an atomic value: three bytes for each code
    /// point, as xs:base64Binary (the string is its own match key under the codepoint collation).
    /// </summary>
    public AtomicValue AsAtomic()
    {
        var prep = Tidy();
        var len = RequireInt(prep.Length);
        var result = new byte[len * 3];
        var j = 0;
        foreach (var c in prep.CodePoints())
        {
            result[j++] = (byte)(c >> 16);
            result[j++] = (byte)(c >> 8);
            result[j++] = (byte)c;
        }
        return new Base64BinaryValue(result);
    }

    /// <summary>A position or length as an <see cref="int"/>, where longer strings aren't supported yet.</summary>
    /// <exception cref="NotSupportedException"><paramref name="value"/> is more than <see cref="int.MaxValue"/>.</exception>
    public static int RequireInt(long value)
    {
        if (value > int.MaxValue)
        {
            throw new NotSupportedException("String offset or length exceeds 2^31 characters");
        }
        return (int)value;
    }

    /// <summary>As <see cref="RequireInt"/>, but a negative value becomes zero.</summary>
    /// <exception cref="NotSupportedException"><paramref name="value"/> is more than <see cref="int.MaxValue"/>.</exception>
    public static int RequireNonNegativeInt(long value)
    {
        if (value > int.MaxValue)
        {
            throw new NotSupportedException("String exceeds 2^31 characters");
        }
        return (int)Math.Max(value, 0);
    }

    /// <summary>
    /// Copies the string, one byte per code point, into <paramref name="target"/>; the caller
    /// makes sure it fits.
    /// </summary>
    /// <exception cref="NotSupportedException">The string can hold code points above 255.</exception>
    internal virtual void Copy8Bit(byte[] target, int offset) => throw new NotSupportedException();

    /// <summary>Copies the string, one <see cref="char"/> per code point, into <paramref name="target"/>.</summary>
    /// <exception cref="NotSupportedException">The string can hold code points above 65535.</exception>
    internal virtual void Copy16Bit(char[] target, int offset) => throw new NotSupportedException();

    /// <summary>
    /// Copies the string, three bytes per code point, into <paramref name="target"/>;
    /// <paramref name="offset"/> counts bytes (three times the code point offset).
    /// </summary>
    internal virtual void Copy24Bit(byte[] target, int offset) => throw new NotSupportedException();

    /// <summary>Copies the code points into <paramref name="target"/>.</summary>
    internal virtual void Copy32Bit(int[] target, int offset)
    {
        foreach (var cp in CodePoints())
        {
            target[offset++] = cp;
        }
    }

    /// <summary>
    /// The decimal form of a <see cref="long"/>, as a string (Java: <c>fromLong</c>, which
    /// formats the digits itself; .NET's invariant formatting gives the same characters).
    /// </summary>
    public static UnicodeString FromLong(long value) =>
        value == long.MinValue
            ? StringConstants.MinLong
            : new Twine8(StringConstants.Bytes(value.ToString(CultureInfo.InvariantCulture)));
}
