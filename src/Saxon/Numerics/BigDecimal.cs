// New in the port: the part of Java's java.math.BigDecimal that Saxon uses, for xs:decimal.
// .NET's decimal holds only 28 digits, and xs:decimal has no limit.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using System.Text;

namespace Sagain.Numerics;

/// <summary>How to round when a decimal has to lose digits (Java <c>java.math.RoundingMode</c>).</summary>
public enum RoundingMode
{
    /// <summary>Away from zero.</summary>
    Up,

    /// <summary>Toward zero.</summary>
    Down,

    /// <summary>Toward positive infinity.</summary>
    Ceiling,

    /// <summary>Toward negative infinity.</summary>
    Floor,

    /// <summary>To the nearest, and away from zero when halfway.</summary>
    HalfUp,

    /// <summary>To the nearest, and toward zero when halfway.</summary>
    HalfDown,

    /// <summary>To the nearest, and to the even neighbour when halfway.</summary>
    HalfEven,

    /// <summary>No rounding: it's an error if digits would be lost.</summary>
    Unnecessary,
}

/// <summary>
/// An arbitrary-precision decimal number: an integer <see cref="UnscaledValue"/> and a
/// <see cref="Scale"/>, its value being <c>UnscaledValue × 10^-Scale</c>. It behaves as Java's
/// <c>java.math.BigDecimal</c> for the operations Saxon uses: in particular, 1.0 and 1.00 are
/// different (<see cref="Equals(BigDecimal)"/> is false) but compare as equal
/// (<see cref="CompareTo(BigDecimal)"/> is 0).
/// </summary>
public sealed class BigDecimal : IComparable<BigDecimal>, IEquatable<BigDecimal>
{
    private static readonly BigInteger Ten = new(10);

    /// <summary>0, with scale 0.</summary>
    public static BigDecimal Zero { get; } = new(BigInteger.Zero, 0);

    /// <summary>1, with scale 0.</summary>
    public static BigDecimal One { get; } = new(BigInteger.One, 0);

    /// <summary>A decimal from an unscaled value and a scale: <c>unscaled × 10^-scale</c>.</summary>
    public BigDecimal(BigInteger unscaledValue, int scale)
    {
        UnscaledValue = unscaledValue;
        Scale = scale;
    }

    /// <summary>An integer as a decimal, with scale 0.</summary>
    public BigDecimal(BigInteger value)
        : this(value, 0)
    {
    }

    /// <summary>The unscaled value.</summary>
    public BigInteger UnscaledValue { get; }

    /// <summary>The scale: the number of digits after the decimal point (negative for trailing zeros before it).</summary>
    public int Scale { get; }

    /// <summary>A long as a decimal, with scale 0 (Java <c>BigDecimal.valueOf(long)</c>).</summary>
    public static BigDecimal ValueOf(long value) => new(new BigInteger(value), 0);

    /// <summary>
    /// A double as the decimal Java's <c>Double.toString</c> writes for it, so 0.1 gives 0.1
    /// (Java <c>BigDecimal.valueOf(double)</c>).
    /// </summary>
    /// <exception cref="FormatException">The double is infinite or NaN.</exception>
    public static BigDecimal ValueOf(double value) => Parse(JavaNumbers.DoubleToString(value));

    /// <summary>
    /// The exact value of a double, so 0.1 gives 0.1000000000000000055511151231257827…
    /// (Java <c>new BigDecimal(double)</c>).
    /// </summary>
    /// <exception cref="FormatException">The double is infinite or NaN.</exception>
    public static BigDecimal FromDouble(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new FormatException("Infinite or NaN");
        }
        var bits = BitConverter.DoubleToInt64Bits(value);
        var negative = bits < 0;
        var rawExp = (int)((bits >> 52) & 0x7FF);
        var fraction = bits & 0xFFFFFFFFFFFFFL;
        var mant = rawExp == 0 ? fraction : fraction | (1L << 52);
        var exp2 = rawExp == 0 ? -1074 : rawExp - 1075;
        if (mant == 0)
        {
            return Zero;
        }
        while ((mant & 1) == 0)
        {
            mant >>= 1;
            exp2++;
        }
        BigInteger unscaled;
        int scale;
        if (exp2 >= 0)
        {
            unscaled = new BigInteger(mant) << exp2;
            scale = 0;
        }
        else
        {
            unscaled = new BigInteger(mant) * BigInteger.Pow(5, -exp2);
            scale = -exp2;
        }
        return new BigDecimal(negative ? -unscaled : unscaled, scale);
    }

    /// <summary>
    /// A decimal from a string as Java's <c>new BigDecimal(String)</c> reads it: an optional
    /// sign, digits with an optional point, and an optional exponent (<c>1.5E+3</c>).
    /// </summary>
    /// <exception cref="FormatException">The string isn't a decimal number.</exception>
    public static BigDecimal Parse(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var i = 0;
        var negative = false;
        if (i < s.Length && (s[i] == '+' || s[i] == '-'))
        {
            negative = s[i] == '-';
            i++;
        }
        var digits = new StringBuilder(s.Length);
        var scale = 0L;
        var seenPoint = false;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
                if (seenPoint)
                {
                    scale++;
                }
            }
            else if (c == '.' && !seenPoint)
            {
                seenPoint = true;
            }
            else
            {
                break;
            }
        }
        if (digits.Length == 0)
        {
            throw new FormatException("No digits in " + s);
        }
        if (i < s.Length)
        {
            if (s[i] != 'e' && s[i] != 'E')
            {
                throw new FormatException("Invalid character in " + s);
            }
            i++;
            var exponent = s.Substring(i);
            if (exponent.Length == 0 || !long.TryParse(exponent, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exp)
                || exponent.IndexOf(' ') >= 0)
            {
                throw new FormatException("Invalid exponent in " + s);
            }
            scale -= exp;
        }
        if (scale is > int.MaxValue or < int.MinValue)
        {
            throw new FormatException("Scale out of range in " + s);
        }
        var unscaled = BigInteger.Parse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
        return new BigDecimal(negative ? -unscaled : unscaled, (int)scale);
    }

    /// <summary>-1, 0 or 1 as the value is negative, zero or positive.</summary>
    public int Signum => UnscaledValue.Sign;

    /// <summary>The number of digits in the unscaled value (1 for zero).</summary>
    public int Precision => UnscaledValue.IsZero ? 1 : BigInteger.Abs(UnscaledValue).ToString(CultureInfo.InvariantCulture).Length;

    /// <summary>The negated value, with the same scale.</summary>
    public BigDecimal Negate() => new(-UnscaledValue, Scale);

    /// <summary>The absolute value, with the same scale.</summary>
    public BigDecimal Abs() => UnscaledValue.Sign < 0 ? Negate() : this;

    /// <summary>The sum; the scale is the larger of the two.</summary>
    public BigDecimal Add(BigDecimal other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var (a, b, scale) = Align(this, other);
        return new BigDecimal(a + b, scale);
    }

    /// <summary>The difference; the scale is the larger of the two.</summary>
    public BigDecimal Subtract(BigDecimal other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var (a, b, scale) = Align(this, other);
        return new BigDecimal(a - b, scale);
    }

    /// <summary>The product; the scale is the sum of the two.</summary>
    public BigDecimal Multiply(BigDecimal other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new BigDecimal(UnscaledValue * other.UnscaledValue, checked(Scale + other.Scale));
    }

    /// <summary>The quotient, with a given scale, rounded as <paramref name="mode"/> says.</summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    /// <exception cref="ArithmeticException">The mode is <see cref="RoundingMode.Unnecessary"/> and digits would be lost.</exception>
    public BigDecimal Divide(BigDecimal divisor, int scale, RoundingMode mode)
    {
        if (divisor is null)
        {
            throw new ArgumentNullException(nameof(divisor));
        }
        if (divisor.UnscaledValue.IsZero)
        {
            throw new DivideByZeroException("Division by zero");
        }
        // this / divisor = (u1 / u2) × 10^(s2 - s1); wanted: q × 10^-scale.
        var power = (long)scale - Scale + divisor.Scale;
        var numerator = UnscaledValue;
        var denominator = divisor.UnscaledValue;
        if (power >= 0)
        {
            numerator *= BigInteger.Pow(Ten, (int)power);
        }
        else
        {
            denominator *= BigInteger.Pow(Ten, (int)-power);
        }
        return new BigDecimal(DivideAndRound(numerator, denominator, mode), scale);
    }

    /// <summary>
    /// The exact quotient (Java <c>divide(BigDecimal)</c>), with the scale nearest to
    /// <c>this.Scale - divisor.Scale</c> that holds it.
    /// </summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    /// <exception cref="ArithmeticException">The quotient has no exact decimal form (such as 1/3).</exception>
    public BigDecimal Divide(BigDecimal divisor)
    {
        if (divisor is null)
        {
            throw new ArgumentNullException(nameof(divisor));
        }
        if (divisor.UnscaledValue.IsZero)
        {
            throw new DivideByZeroException("Division by zero");
        }
        var preferredScale = (long)Scale - divisor.Scale;
        if (UnscaledValue.IsZero)
        {
            return new BigDecimal(BigInteger.Zero, SaturateScale(preferredScale));
        }
        var gcd = BigInteger.GreatestCommonDivisor(UnscaledValue, divisor.UnscaledValue);
        var numerator = UnscaledValue / gcd;
        var denominator = divisor.UnscaledValue / gcd;
        if (denominator.Sign < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }
        // The quotient is exact only if the denominator is 2^twos × 5^fives.
        var rest = denominator;
        var twos = 0;
        var fives = 0;
        while (rest.IsEven)
        {
            rest /= 2;
            twos++;
        }
        while ((rest % 5).IsZero)
        {
            rest /= 5;
            fives++;
        }
        if (!rest.IsOne)
        {
            throw new ArithmeticException("Non-terminating decimal expansion; no exact representable decimal result.");
        }
        var k = Math.Max(twos, fives);
        var unscaled = numerator * (BigInteger.Pow(Ten, k) / denominator);
        var scale = preferredScale + k;
        while (scale > preferredScale)
        {
            var q = BigInteger.DivRem(unscaled, Ten, out var r);
            if (!r.IsZero)
            {
                break;
            }
            unscaled = q;
            scale--;
        }
        return new BigDecimal(unscaled, checked((int)scale));
    }

    /// <summary>
    /// The integer part of the quotient, truncated toward zero (Java
    /// <c>divideToIntegralValue</c>), with Java's choice of scale.
    /// </summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public BigDecimal DivideToIntegralValue(BigDecimal divisor)
    {
        if (divisor is null)
        {
            throw new ArgumentNullException(nameof(divisor));
        }
        if (divisor.UnscaledValue.IsZero)
        {
            throw new DivideByZeroException("Division by zero");
        }
        var preferredScale = SaturateScale((long)Scale - divisor.Scale);
        var (a, b, _) = Align(this, divisor);
        var n = BigInteger.Divide(a, b);
        if (n.IsZero)
        {
            return new BigDecimal(BigInteger.Zero, preferredScale);
        }
        var scale = 0;
        while (scale > preferredScale)
        {
            var q = BigInteger.DivRem(n, Ten, out var r);
            if (!r.IsZero)
            {
                break;
            }
            n = q;
            scale--;
        }
        var result = new BigDecimal(n, scale);
        return scale < preferredScale ? result.SetScale(preferredScale, RoundingMode.Unnecessary) : result;
    }

    /// <summary>
    /// The integer part of the quotient and the remainder (Java <c>divideAndRemainder</c>):
    /// <c>DivideToIntegralValue(divisor)</c> and <c>this - quotient × divisor</c>.
    /// </summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public (BigDecimal Quotient, BigDecimal Remainder) DivideAndRemainder(BigDecimal divisor)
    {
        var quotient = DivideToIntegralValue(divisor);
        return (quotient, Subtract(quotient.Multiply(divisor)));
    }

    /// <summary>The remainder of truncating division, <c>this - this.DivideToIntegralValue(divisor) × divisor</c>.</summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public BigDecimal Remainder(BigDecimal divisor) => DivideAndRemainder(divisor).Remainder;

    private static int SaturateScale(long scale) =>
        scale > int.MaxValue ? int.MaxValue : scale < int.MinValue ? int.MinValue : (int)scale;

    /// <summary>The value with a new scale, rounded as <paramref name="mode"/> says if digits are lost.</summary>
    /// <exception cref="ArithmeticException">The mode is <see cref="RoundingMode.Unnecessary"/> and digits would be lost.</exception>
    public BigDecimal SetScale(int newScale, RoundingMode mode)
    {
        if (newScale == Scale)
        {
            return this;
        }
        if (newScale > Scale)
        {
            return new BigDecimal(UnscaledValue * BigInteger.Pow(Ten, newScale - Scale), newScale);
        }
        return new BigDecimal(DivideAndRound(UnscaledValue, BigInteger.Pow(Ten, Scale - newScale), mode), newScale);
    }

    /// <summary>
    /// The value divided by 10^n (Java <c>movePointLeft</c>): the scale grows by n, and a negative
    /// scale becomes zero.
    /// </summary>
    public BigDecimal MovePointLeft(int n)
    {
        if (n == 0)
        {
            return this;
        }
        var result = new BigDecimal(UnscaledValue, checked(Scale + n));
        return result.Scale < 0 ? result.SetScale(0, RoundingMode.Unnecessary) : result;
    }

    /// <summary>The value times 10^n, by changing only the scale (Java <c>scaleByPowerOfTen</c>).</summary>
    public BigDecimal ScaleByPowerOfTen(int n) => new(UnscaledValue, checked(Scale - n));

    /// <summary>
    /// The same value with no trailing zeros in the unscaled value (so 1.500 becomes 1.5, and
    /// 1500 becomes 1.5E+3); zero becomes 0 with scale 0.
    /// </summary>
    public BigDecimal StripTrailingZeros()
    {
        if (UnscaledValue.IsZero)
        {
            return Zero;
        }
        var u = UnscaledValue;
        long scale = Scale;
        while (true)
        {
            var q = BigInteger.DivRem(u, Ten, out var r);
            if (!r.IsZero)
            {
                break;
            }
            u = q;
            scale--;
        }
        return scale == Scale ? this : new BigDecimal(u, checked((int)scale));
    }

    /// <summary>The integer part, truncated toward zero.</summary>
    public BigInteger ToBigInteger()
    {
        if (Scale <= 0)
        {
            return UnscaledValue * BigInteger.Pow(Ten, -Scale);
        }
        return BigInteger.Divide(UnscaledValue, BigInteger.Pow(Ten, Scale));
    }

    /// <summary>The value as a long, if it is a whole number that fits (Java <c>longValueExact</c>).</summary>
    /// <exception cref="ArithmeticException">The value has a fraction or doesn't fit.</exception>
    public long ToLongExact()
    {
        var n = ToBigInteger();
        if (CompareTo(new BigDecimal(n)) != 0 || n < long.MinValue || n > long.MaxValue)
        {
            throw new ArithmeticException("Rounding necessary or overflow");
        }
        return (long)n;
    }

    /// <summary>The value as an int, if it is a whole number that fits (Java <c>intValueExact</c>).</summary>
    /// <exception cref="ArithmeticException">The value has a fraction or doesn't fit.</exception>
    public int ToIntExact()
    {
        var n = ToLongExact();
        if (n < int.MinValue || n > int.MaxValue)
        {
            throw new ArithmeticException("Overflow");
        }
        return (int)n;
    }

    /// <summary>The nearest double (Java <c>doubleValue()</c>).</summary>
    public double ToDouble() => JavaNumbers.DecimalToDouble(UnscaledValue, -Scale);

    /// <summary>
    /// The integer part as a long, keeping only the low 64 bits if it's too big, as Java's
    /// <c>longValue()</c> does.
    /// </summary>
    public long ToLong() => JavaNumbers.LowBits(ToBigInteger());

    /// <summary>Compares the values, ignoring the scale: 1.0 and 1.00 compare as equal.</summary>
    public int CompareTo(BigDecimal? other)
    {
        if (other is null)
        {
            return 1;
        }
        if (Scale == other.Scale)
        {
            return UnscaledValue.CompareTo(other.UnscaledValue);
        }
        var sign = Signum;
        var otherSign = other.Signum;
        if (sign != otherSign)
        {
            return sign > otherSign ? 1 : -1;
        }
        if (sign == 0)
        {
            return 0;
        }

        // As Java's compareMagnitude: if the exponents of the leading digits differ, so do the
        // magnitudes, without matching the scales. Matching them can need a power of ten past
        // what an int scale difference holds (1E+2147483647 against 1E-2147483647).
        var exponent = (long)Precision - Scale;
        var otherExponent = (long)other.Precision - other.Scale;
        if (exponent != otherExponent)
        {
            var cmp = exponent > otherExponent ? 1 : -1;
            return sign > 0 ? cmp : -cmp;
        }
        var (a, b, _) = Align(this, other);
        return a.CompareTo(b);
    }

    /// <summary>Whether the values and the scales are the same, as Java's <c>equals</c>: 1.0 isn't 1.00.</summary>
    public bool Equals(BigDecimal? other) =>
        other is not null && Scale == other.Scale && UnscaledValue.Equals(other.UnscaledValue);

    /// <summary>Whether the values and the scales are the same, as Java's <c>equals</c>: 1.0 isn't 1.00.</summary>
    public override bool Equals(object? obj) => Equals(obj as BigDecimal);

    /// <summary>A hash code from the value and the scale.</summary>
    public override int GetHashCode() => unchecked((31 * JavaNumbers.BigIntegerHashCode(UnscaledValue)) + Scale);

    /// <summary>
    /// The value as Java's <c>toString()</c> writes it: plain if the scale isn't negative and
    /// the exponent is at least -6 (<c>0.000001</c>, <c>123.45</c>), otherwise in scientific
    /// notation (<c>1E-7</c>, <c>1.5E+3</c>).
    /// </summary>
    public override string ToString()
    {
        var coefficient = BigInteger.Abs(UnscaledValue).ToString(CultureInfo.InvariantCulture);
        var adjusted = -(long)Scale + (coefficient.Length - 1);
        var sb = new StringBuilder(coefficient.Length + 8);
        if (UnscaledValue.Sign < 0)
        {
            sb.Append('-');
        }
        if (Scale >= 0 && adjusted >= -6)
        {
            AppendPlain(sb, coefficient, Scale);
        }
        else
        {
            sb.Append(coefficient[0]);
            if (coefficient.Length > 1)
            {
                sb.Append('.').Append(coefficient, 1, coefficient.Length - 1);
            }
            sb.Append('E');
            if (adjusted >= 0)
            {
                sb.Append('+');
            }
            sb.Append(adjusted.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    /// <summary>The value without an exponent, keeping trailing zeros of the scale (Java <c>toPlainString()</c>).</summary>
    public string ToPlainString()
    {
        var coefficient = BigInteger.Abs(UnscaledValue).ToString(CultureInfo.InvariantCulture);
        var sb = new StringBuilder(coefficient.Length + 8);
        if (UnscaledValue.Sign < 0)
        {
            sb.Append('-');
        }
        if (Scale <= 0)
        {
            sb.Append(coefficient);
            if (!UnscaledValue.IsZero)
            {
                sb.Append('0', -Scale);
            }
        }
        else
        {
            AppendPlain(sb, coefficient, Scale);
        }
        return sb.ToString();
    }

    private static void AppendPlain(StringBuilder sb, string coefficient, int scale)
    {
        if (scale == 0)
        {
            sb.Append(coefficient);
        }
        else if (coefficient.Length > scale)
        {
            sb.Append(coefficient, 0, coefficient.Length - scale).Append('.').Append(coefficient, coefficient.Length - scale, scale);
        }
        else
        {
            sb.Append("0.").Append('0', scale - coefficient.Length).Append(coefficient);
        }
    }

    private static (BigInteger A, BigInteger B, int Scale) Align(BigDecimal x, BigDecimal y)
    {
        if (x.Scale == y.Scale)
        {
            return (x.UnscaledValue, y.UnscaledValue, x.Scale);
        }
        if (x.Scale > y.Scale)
        {
            return (x.UnscaledValue, Raise(y.UnscaledValue, (long)x.Scale - y.Scale), x.Scale);
        }
        return (Raise(x.UnscaledValue, (long)y.Scale - x.Scale), y.UnscaledValue, y.Scale);
    }

    // value × 10^raise, for a raise above zero. As Java's checkScale, a raise past an int is
    // an ArithmeticException ("Underflow") unless the value is zero (the scale difference of
    // 1E+2147483647 and 1E-2147483647 doesn't fit an int, so it can't be subtracted as one).
    private static BigInteger Raise(BigInteger value, long raise)
    {
        if (value.IsZero)
        {
            return value;
        }
        if (raise > int.MaxValue)
        {
            throw new ArithmeticException("Underflow");
        }
        return value * BigInteger.Pow(Ten, (int)raise);
    }

    // numerator / denominator, rounded as the mode says.
    private static BigInteger DivideAndRound(BigInteger numerator, BigInteger denominator, RoundingMode mode)
    {
        var q = BigInteger.DivRem(numerator, denominator, out var r);
        if (r.IsZero)
        {
            return q;
        }
        var sign = numerator.Sign * denominator.Sign;
        var cmpHalf = (BigInteger.Abs(r) * 2).CompareTo(BigInteger.Abs(denominator));
        var increment = mode switch
        {
            RoundingMode.Up => true,
            RoundingMode.Down => false,
            RoundingMode.Ceiling => sign > 0,
            RoundingMode.Floor => sign < 0,
            RoundingMode.HalfUp => cmpHalf >= 0,
            RoundingMode.HalfDown => cmpHalf > 0,
            RoundingMode.HalfEven => cmpHalf > 0 || (cmpHalf == 0 && !q.IsEven),
            _ => throw new ArithmeticException("Rounding necessary"),
        };
        return increment ? q + sign : q;
    }

    /// <summary>Compares the values, ignoring the scale.</summary>
    public static bool operator <(BigDecimal left, BigDecimal right) => Compare(left, right) < 0;

    /// <summary>Compares the values, ignoring the scale.</summary>
    public static bool operator <=(BigDecimal left, BigDecimal right) => Compare(left, right) <= 0;

    /// <summary>Compares the values, ignoring the scale.</summary>
    public static bool operator >(BigDecimal left, BigDecimal right) => Compare(left, right) > 0;

    /// <summary>Compares the values, ignoring the scale.</summary>
    public static bool operator >=(BigDecimal left, BigDecimal right) => Compare(left, right) >= 0;

    /// <summary>Equality as <see cref="Equals(BigDecimal)"/>: the values and the scales.</summary>
    public static bool operator ==(BigDecimal? left, BigDecimal? right) => left is null ? right is null : left.Equals(right);

    /// <summary>Inequality as <see cref="Equals(BigDecimal)"/>: the values or the scales differ.</summary>
    public static bool operator !=(BigDecimal? left, BigDecimal? right) => !(left == right);

    private static int Compare(BigDecimal left, BigDecimal right)
    {
        if (left is null)
        {
            throw new ArgumentNullException(nameof(left));
        }
        return left.CompareTo(right);
    }
}
