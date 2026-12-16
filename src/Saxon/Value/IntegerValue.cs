// Ported from net/sf/saxon/value/IntegerValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:integer, or a value of a built-in subtype of it. There are two implementations:
/// <see cref="Int64Value"/> for values that fit in a long, and <see cref="BigIntegerValue"/> for
/// any size.
/// </summary>
/// <remarks>
/// Not ported: the <c>div</c>, <c>mod</c> and <c>idiv</c> overloads that take a location
/// for diagnostics, which nothing in Saxon-HE calls.
/// </remarks>
internal abstract class IntegerValue : DecimalValue
{
    private const long NoLimit = -9999;
    private const long MaxUnsignedLong = -9998;

    // Triples of type fingerprint, minimum and maximum, the most used types first. NoLimit means
    // no bound; MaxUnsignedLong stands for 2^64 - 1.
    private static readonly long[] Ranges =
    [
        StandardNames.XsDecimal, NoLimit, NoLimit,
        StandardNames.XsInteger, NoLimit, NoLimit,
        StandardNames.XsLong, long.MinValue, long.MaxValue,
        StandardNames.XsInt, int.MinValue, int.MaxValue,
        StandardNames.XsShort, short.MinValue, short.MaxValue,
        StandardNames.XsByte, sbyte.MinValue, sbyte.MaxValue,
        StandardNames.XsNonNegativeInteger, 0, NoLimit,
        StandardNames.XsPositiveInteger, 1, NoLimit,
        StandardNames.XsNonPositiveInteger, NoLimit, 0,
        StandardNames.XsNegativeInteger, NoLimit, -1,
        StandardNames.XsUnsignedLong, 0, MaxUnsignedLong,
        StandardNames.XsUnsignedInt, 0, 4294967295L,
        StandardNames.XsUnsignedShort, 0, 65535,
        StandardNames.XsUnsignedByte, 0, 255,
    ];

    /// <summary>Creates an integer with the given type.</summary>
    protected IntegerValue(IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
    }

    /// <summary>An <see cref="Int64Value"/> if the value fits in a long, otherwise a <see cref="BigIntegerValue"/>.</summary>
    public static IntegerValue MakeIntegerValue(BigInteger value)
    {
        if (value > BigIntegerValue.MaxLong || value <= BigIntegerValue.MinLong)
        {
            return new BigIntegerValue(value);
        }
        return Int64Value.MakeIntegerValue((long)value);
    }

    /// <summary>Converts a double to an integer, truncating toward zero.</summary>
    /// <returns>The integer, or a failure (FOCA0002) if the double is NaN or infinite.</returns>
    public static IConversionResult FromDouble(double value)
    {
        if (double.IsNaN(value))
        {
            return new ValidationFailure("Cannot convert double NaN to an integer", "FOCA0002");
        }
        if (double.IsInfinity(value))
        {
            return new ValidationFailure("Cannot convert double INF to an integer", "FOCA0002");
        }
        if (value > long.MaxValue || value < long.MinValue)
        {
            // A double outside the range of a long has no fractional part.
            var bits = BitConverter.DoubleToInt64Bits(value);
            var mantissa = (bits & 0x000fffffffffffffL) | 0x0010000000000000L;
            var unbiasedExponent = (int)((bits & 0x7ff0000000000000L) >> 52) - 1023;
            var result = new BigInteger(mantissa) << (unbiasedExponent - 52);
            if (value < 0)
            {
                result = -result;
            }
            return new BigIntegerValue(result);
        }
        return Int64Value.MakeIntegerValue(JavaNumbers.DoubleToLong(value));
    }

    /// <inheritdoc/>
    public override int TransitiveCompareTo(NumericValue other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other is IntegerValue iv)
        {
            return AsBigInteger().CompareTo(iv.AsBigInteger());
        }
        if (other is DecimalValue)
        {
            return ToBigDecimal().CompareTo(other.ToBigDecimal());
        }
        var dbl = other.ToDouble();
        if (double.IsInfinity(dbl))
        {
            return JavaNumbers.Compare(0.0e0, dbl);
        }
        return ToBigDecimal().CompareTo(BigDecimal.FromDouble(dbl));
    }

    /// <summary>
    /// Checks the value against a built-in subtype of xs:integer, for which the caller then labels
    /// the value.
    /// </summary>
    /// <returns>Null if the value is in range, otherwise the failure.</returns>
    public abstract ValidationFailure? ValidateAgainstSubType(BuiltInAtomicType type);

    /// <summary>Whether a value is in range for a built-in subtype of xs:integer.</summary>
    /// <exception cref="ArgumentException">The type isn't a built-in subtype of xs:integer.</exception>
    public static bool CheckRange(long value, BuiltInAtomicType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var fp = type.Fingerprint;
        for (var i = 0; i < Ranges.Length; i += 3)
        {
            if (Ranges[i] == fp)
            {
                var min = Ranges[i + 1];
                if (min != NoLimit && value < min)
                {
                    return false;
                }
                var max = Ranges[i + 2];
                return max == NoLimit || max == MaxUnsignedLong || value <= max;
            }
        }
        throw new ArgumentException("No range information found for integer subtype " + type.Description, nameof(type));
    }

    /// <summary>The minInclusive facet of a built-in subtype of xs:integer, or null if there's no lower bound.</summary>
    public static IntegerValue? GetMinInclusive(BuiltInAtomicType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var fp = type.Fingerprint;
        for (var i = 0; i < Ranges.Length; i += 3)
        {
            if (Ranges[i] == fp)
            {
                var min = Ranges[i + 1];
                return min == NoLimit ? null : Int64Value.MakeIntegerValue(min);
            }
        }
        return null;
    }

    /// <summary>The maxInclusive facet of a built-in subtype of xs:integer, or null if there's no upper bound.</summary>
    public static IntegerValue? GetMaxInclusive(BuiltInAtomicType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var fp = type.Fingerprint;
        for (var i = 0; i < Ranges.Length; i += 3)
        {
            if (Ranges[i] == fp)
            {
                var max = Ranges[i + 2];
                if (max == NoLimit)
                {
                    return null;
                }
                return max == MaxUnsignedLong
                    ? MakeIntegerValue(BigIntegerValue.MaxUnsignedLong)
                    : Int64Value.MakeIntegerValue(max);
            }
        }
        return null;
    }

    /// <summary>
    /// Whether a big integer is in range for a built-in subtype of xs:integer. Slower than
    /// <see cref="CheckRange"/>, so only for values outside the range of a long.
    /// </summary>
    /// <exception cref="ArgumentException">The type isn't a built-in subtype of xs:integer.</exception>
    public static bool CheckBigRange(BigInteger big, BuiltInAtomicType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        for (var i = 0; i < Ranges.Length; i += 3)
        {
            if (Ranges[i] == type.Fingerprint)
            {
                var min = Ranges[i + 1];
                if (min != NoLimit && new BigInteger(min) > big)
                {
                    return false;
                }
                var max = Ranges[i + 2];
                if (max == NoLimit)
                {
                    return true;
                }
                return max == MaxUnsignedLong ? BigIntegerValue.MaxUnsignedLong >= big : new BigInteger(max) >= big;
            }
        }
        throw new ArgumentException("No range information found for integer subtype " + type.Description, nameof(type));
    }

    /// <summary>Converts a string to an integer, allowing leading and trailing whitespace.</summary>
    /// <returns>An <see cref="Int64Value"/> or <see cref="BigIntegerValue"/>, or the failure if the string isn't an integer.</returns>
    public static IConversionResult StringToInteger(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var len = s.Length;
        var start = 0;
        var last = len - 1;
        while (start < len && s[start] <= 0x20)
        {
            start++;
        }
        while (last > start && s[last] <= 0x20)
        {
            last--;
        }
        if (start > last)
        {
            return new ValidationFailure("Cannot convert zero-length string to an integer");
        }
        if (last - start < 16)
        {
            // Short numbers are converted here, to avoid throwing exceptions.
            var negative = false;
            long value = 0;
            var i = start;
            if (s[i] == '+')
            {
                i++;
            }
            else if (s[i] == '-')
            {
                negative = true;
                i++;
            }
            if (i > last)
            {
                return new ValidationFailure("Cannot convert string " + Err.Wrap(s, Err.Value)
                                             + " to integer: no digits after the sign");
            }
            while (i <= last)
            {
                int d = s[i++];
                if (d is >= '0' and <= '9')
                {
                    value = (10 * value) + (d - '0');
                }
                else
                {
                    return new ValidationFailure("Cannot convert string " + Err.Wrap(s, Err.Value) + " to an integer");
                }
            }
            return Int64Value.MakeIntegerValue(negative ? -value : value);
        }
        if (start > 0 || last < len - 1)
        {
            s = s.Substring(start, last + 1 - start);
        }
        var signed = s[0] == '+';
        if (signed)
        {
            s = s.Substring(1);
        }
        // SAXON-BUGS.md 126: the Java parses with Long.parseLong and BigInteger(String), which
        // also take non-ASCII digits and a "-" after the "+"; this takes ASCII digits after one
        // sign, as the short path does.
        if (s.Length > 0 && (s[0] != '-' || (!signed && s.Length > 1)) && IsAsciiDigits(s, s[0] == '-' ? 1 : 0))
        {
            return s.Length < 16
                ? new Int64Value(long.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture))
                : new BigIntegerValue(BigInteger.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
        }
        return new ValidationFailure("Cannot convert string " + Err.Wrap(s, Err.Value) + " to an integer");
    }

    private static bool IsAsciiDigits(string s, int from)
    {
        for (var i = from; i < s.Length; i++)
        {
            if (s[i] is < '0' or > '9')
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Whether a string can be cast to an integer.</summary>
    /// <returns>Null if it can, otherwise the failure.</returns>
    public static ValidationFailure? CastableAsInteger(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        // 0: initial whitespace; 1: expecting digits; 2: expecting digits, final whitespace or the
        // end; 3: expecting final whitespace or the end.
        var state = 0;
        foreach (var c in input.CodePoints())
        {
            switch (state)
            {
                case 0:
                    if (Whitespace.IsWhite(c))
                    {
                        state = 0;
                    }
                    else if (c is '+' or '-')
                    {
                        state = 1;
                    }
                    else if (c is >= '0' and <= '9')
                    {
                        state = 2;
                    }
                    else
                    {
                        return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value)
                                                     + " to an integer: contains a character "
                                                     + Err.DepictCodepoint(c)
                                                     + " that is not a digit");
                    }
                    break;
                case 1:
                    if (c is >= '0' and <= '9')
                    {
                        state = 2;
                    }
                    else
                    {
                        return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value)
                                                     + " to an integer: expected a digit, found "
                                                     + Err.DepictCodepoint(c));
                    }
                    break;
                case 2:
                    if (c is >= '0' and <= '9')
                    {
                        state = 2;
                    }
                    else if (Whitespace.IsWhite(c))
                    {
                        state = 3;
                    }
                    else
                    {
                        return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value)
                                                     + " to an integer: expected a digit, found "
                                                     + Err.DepictCodepoint(c));
                    }
                    break;
                default:
                    if (!Whitespace.IsWhite(c))
                    {
                        return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value)
                                                     + " to an integer: found " + c.ToString(CultureInfo.InvariantCulture)
                                                     + " after final whitespace");
                    }
                    break;
            }
        }
        if (state is 0 or 1)
        {
            return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value) + " to an integer: no digits found");
        }
        return null;
    }

    /// <summary>xs:integer.</summary>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Integer;

    /// <summary>Always true.</summary>
    public override bool IsWholeNumber => true;

    /// <summary>Adds another integer.</summary>
    public abstract IntegerValue Plus(IntegerValue other);

    /// <summary>Subtracts another integer.</summary>
    public abstract IntegerValue Minus(IntegerValue other);

    /// <summary>Multiplies by another integer.</summary>
    public abstract IntegerValue Times(IntegerValue other);

    /// <summary>Divides by another integer, giving an integer if it divides exactly and a decimal if not.</summary>
    /// <exception cref="XPathException">The other integer is zero (FOAR0001).</exception>
    public abstract NumericValue Div(IntegerValue other);

    /// <summary>The remainder after dividing by another integer.</summary>
    /// <exception cref="XPathException">The other integer is zero (FOAR0001).</exception>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "XPath's mod operator, as in the Java; it clashes only with VB's Mod.")]
    public abstract IntegerValue Mod(IntegerValue other);

    /// <summary>Integer division by another integer, truncating toward zero.</summary>
    /// <exception cref="XPathException">The other integer is zero (FOAR0001).</exception>
    public abstract IntegerValue Idiv(IntegerValue other);

    /// <summary>The value as a big integer.</summary>
    public abstract BigInteger AsBigInteger();

    /// <summary>-1, 0 or +1 by the sign of an int (Java <c>signum</c>; <c>Signum</c> is the inherited property).</summary>
    protected static int SignumOf(int i) => (i >> 31) | (int)((uint)-i >> 31);

    /// <summary>
    /// Whether the other value is the same integer, ignoring the type annotation: the integer 3 and
    /// the short 3 are identical.
    /// </summary>
    public override bool IsIdentical(AtomicValue v) => v is IntegerValue && Equals(v);
}
