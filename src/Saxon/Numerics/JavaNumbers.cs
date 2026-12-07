// New in the port: Java's rules for converting between doubles, floats and decimal strings,
// which Saxon relies on (Double.parseDouble, Double.toString, Float.toString, and the
// saturating casts from double to long and int). .NET's own conversions differ in format,
// and on .NET Framework parsing isn't always correctly rounded.
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using System.Text;

namespace Saxon.Numerics;

/// <summary>
/// Java's conversions between <see cref="double"/>, <see cref="float"/>, decimal strings and
/// integers, done the same way on every .NET (ARCHITECTURE.md, "Numbers").
/// </summary>
public static class JavaNumbers
{
    private const long DoubleFractMask = 0xFFFFFFFFFFFFFL;

    /// <summary>
    /// Java's <c>Double.parseDouble</c>: an optional sign, digits with an optional point, and
    /// an optional exponent, correctly rounded; also "NaN", "Infinity" with an optional sign,
    /// and an optional <c>f</c>, <c>F</c>, <c>d</c> or <c>D</c> suffix. Leading and trailing
    /// characters up to U+0020 are ignored, as Java's <c>String.trim()</c> does. Hexadecimal
    /// floating-point literals aren't supported.
    /// </summary>
    /// <exception cref="FormatException">The string isn't a number (Java's <c>NumberFormatException</c>).</exception>
    public static double ParseDouble(string s)
    {
        var (negative, mantissa, exp10, special) = ParseDecimal(s);
        double d;
        if (special is not null)
        {
            d = special.Value;
        }
        else
        {
            d = DecimalToBinary(mantissa, exp10, 53, -1074, 1023);
        }
        return negative ? -d : d;
    }

    /// <summary>Java's <c>Float.parseFloat</c>: as <see cref="ParseDouble"/>, rounded once, to a float.</summary>
    /// <exception cref="FormatException">The string isn't a number.</exception>
    public static float ParseFloat(string s)
    {
        var (negative, mantissa, exp10, special) = ParseDecimal(s);
        float f;
        if (special is not null)
        {
            f = (float)special.Value;
        }
        else
        {
            f = (float)DecimalToBinary(mantissa, exp10, 24, -149, 127);
        }
        return negative ? -f : f;
    }

    /// <summary>A decimal value <c>mantissa × 10^exp10</c> as the nearest double, ties to even.</summary>
    public static double DecimalToDouble(BigInteger mantissa, int exp10)
    {
        if (mantissa.Sign < 0)
        {
            return -DecimalToBinary(-mantissa, exp10, 53, -1074, 1023);
        }
        return DecimalToBinary(mantissa, exp10, 53, -1074, 1023);
    }

    private static (bool Negative, BigInteger Mantissa, int Exp10, double? Special) ParseDecimal(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var start = 0;
        var end = s.Length;
        while (start < end && s[start] <= ' ')
        {
            start++;
        }
        while (end > start && s[end - 1] <= ' ')
        {
            end--;
        }
        var i = start;
        var negative = false;
        if (i < end && (s[i] == '+' || s[i] == '-'))
        {
            negative = s[i] == '-';
            i++;
        }
        var rest = s.Substring(i, end - i);
        if (rest == "NaN")
        {
            return (false, BigInteger.Zero, 0, double.NaN);
        }
        if (rest == "Infinity")
        {
            return (negative, BigInteger.Zero, 0, double.PositiveInfinity);
        }
        if (end > i && s[end - 1] is 'f' or 'F' or 'd' or 'D')
        {
            end--;
        }
        var digits = new StringBuilder(end - i);
        var fractionDigits = 0;
        var seenDigit = false;
        var seenPoint = false;
        while (i < end)
        {
            var c = s[i];
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
                seenDigit = true;
                if (seenPoint)
                {
                    fractionDigits++;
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
            i++;
        }
        if (!seenDigit)
        {
            throw new FormatException("For input string: \"" + s + "\"");
        }
        long exponent = 0;
        if (i < end && (s[i] == 'e' || s[i] == 'E'))
        {
            i++;
            var expNegative = false;
            if (i < end && (s[i] == '+' || s[i] == '-'))
            {
                expNegative = s[i] == '-';
                i++;
            }
            var expDigits = false;
            while (i < end && s[i] is >= '0' and <= '9')
            {
                if (exponent < 1_000_000_000L)
                {
                    exponent = (exponent * 10) + (s[i] - '0');
                }
                expDigits = true;
                i++;
            }
            if (!expDigits)
            {
                throw new FormatException("For input string: \"" + s + "\"");
            }
            if (expNegative)
            {
                exponent = -exponent;
            }
        }
        if (i != end)
        {
            throw new FormatException("For input string: \"" + s + "\"");
        }
        var mantissa = BigInteger.Parse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
        var exp10 = exponent - fractionDigits;
        exp10 = Math.Max(Math.Min(exp10, 2_000_000_000L), -2_000_000_000L);
        return (negative, mantissa, (int)exp10, null);
    }

    // The nearest binary floating-point value to mantissa × 10^exp10 (mantissa not negative),
    // with `precision` significant bits, a least exponent of `minExp` for the last bit of a
    // subnormal, and a greatest exponent of `maxExp` for the first bit; rounding half to even.
    // Returns a double holding the value (exactly representable as a float when precision is 24).
    private static double DecimalToBinary(BigInteger mantissa, int exp10, int precision, int minExp, int maxExp)
    {
        if (mantissa.IsZero)
        {
            return 0.0;
        }
        var digitCount = mantissa.ToString(CultureInfo.InvariantCulture).Length;
        if (digitCount + (long)exp10 > 400)
        {
            return double.PositiveInfinity;
        }
        if (digitCount + (long)exp10 < -400)
        {
            return 0.0;
        }
        if (exp10 >= 0)
        {
            return RoundToBinary(mantissa * BigInteger.Pow(10, exp10), false, 0, precision, minExp, maxExp);
        }
        var divisor = BigInteger.Pow(10, -exp10);
        // Enough quotient bits for the rounding to see at least two bits below the last one
        // kept, also when the result is subnormal (its last bit is then at minExp).
        var shift = BitLength(divisor) - BitLength(mantissa) + precision + 3;
        var topExp = BitLength(mantissa) - BitLength(divisor);
        if (topExp - precision < minExp + 2)
        {
            shift = Math.Max(shift, -minExp + 3);
        }
        shift = Math.Max(shift, 0);
        var q = BigInteger.DivRem(mantissa << shift, divisor, out var r);
        return RoundToBinary(q, !r.IsZero, -shift, precision, minExp, maxExp);
    }

    // The nearest binary value to q × 2^e2 (q positive), with `sticky` meaning there's a little
    // more than that. For precision 24, the result is a float held in a double.
    private static double RoundToBinary(BigInteger q, bool sticky, int e2, int precision, int minExp, int maxExp)
    {
        var bl = BitLength(q);
        var topExp = bl - 1 + e2;
        var lsbExp = Math.Max(topExp - (precision - 1), minExp);
        var drop = lsbExp - e2;
        BigInteger mant;
        if (drop <= 0)
        {
            mant = q << -drop;
        }
        else
        {
            mant = q >> drop;
            var rem = q - (mant << drop);
            var half = BigInteger.One << (drop - 1);
            var cmp = rem.CompareTo(half);
            if (cmp > 0 || (cmp == 0 && (sticky || !mant.IsEven)))
            {
                mant += 1;
                if (BitLength(mant) > precision)
                {
                    mant >>= 1;
                    lsbExp++;
                }
            }
        }
        if (mant.IsZero)
        {
            return 0.0;
        }
        var m = (long)mant;
        var normal = BitLength(mant) == precision;
        if (normal && lsbExp + (precision - 1) > maxExp)
        {
            return double.PositiveInfinity;
        }
        if (precision == 53)
        {
            var bits = normal ? ((long)(lsbExp + 52 + 1023) << 52) | (m & DoubleFractMask) : m;
            return BitConverter.Int64BitsToDouble(bits);
        }
        var fbits = normal ? ((lsbExp + 23 + 127) << 23) | (int)(m & 0x7FFFFF) : (int)m;
        return IntBitsToFloat(fbits);
    }

    private static int BitLength(BigInteger value)
    {
        if (value.Sign < 0)
        {
            value = -value;
        }
        var bytes = value.ToByteArray();
        var top = bytes.Length - 1;
        while (top > 0 && bytes[top] == 0)
        {
            top--;
        }
        var b = bytes[top];
        var bits = 0;
        while (b != 0)
        {
            bits++;
            b >>= 1;
        }
        return (top * 8) + bits;
    }

    /// <summary>
    /// Java's <c>Double.toString</c> (JDK 19 and later): the shortest decimal that reads back as
    /// the same double, the closest such if there are several, written as <c>123.45</c> between
    /// 10^-3 and 10^7, otherwise as <c>1.2345E10</c>; "NaN", "Infinity", "-0.0" and so on.
    /// </summary>
    public static string DoubleToString(double d)
    {
        if (double.IsNaN(d))
        {
            return "NaN";
        }
        if (double.IsPositiveInfinity(d))
        {
            return "Infinity";
        }
        if (double.IsNegativeInfinity(d))
        {
            return "-Infinity";
        }
        var bits = BitConverter.DoubleToInt64Bits(d);
        var negative = bits < 0;
        if (d == 0)
        {
            return negative ? "-0.0" : "0.0";
        }
        var rawExp = (int)((bits >> 52) & 0x7FF);
        var fraction = bits & DoubleFractMask;
        long mant = rawExp == 0 ? fraction : fraction | (1L << 52);
        var exp2 = rawExp == 0 ? -1074 : rawExp - 1075;
        var (digits, exp10) = Shortest(mant, exp2, x => DecimalToBinary(x.Mantissa, x.Exp10, 53, -1074, 1023) == Math.Abs(d));
        return Format(negative, digits, exp10);
    }

    /// <summary>Java's <c>Float.toString</c> (JDK 19 and later), as <see cref="DoubleToString"/> for floats.</summary>
    public static string FloatToString(float f)
    {
        if (float.IsNaN(f))
        {
            return "NaN";
        }
        if (float.IsPositiveInfinity(f))
        {
            return "Infinity";
        }
        if (float.IsNegativeInfinity(f))
        {
            return "-Infinity";
        }
        var bits = FloatToIntBits(f);
        var negative = bits < 0;
        if (f == 0)
        {
            return negative ? "-0.0" : "0.0";
        }
        var rawExp = (bits >> 23) & 0xFF;
        var fraction = bits & 0x7FFFFF;
        long mant = rawExp == 0 ? fraction : fraction | (1 << 23);
        var exp2 = rawExp == 0 ? -149 : rawExp - 150;
        var abs = Math.Abs(f);
        var (digits, exp10) = Shortest(mant, exp2, x => (float)DecimalToBinary(x.Mantissa, x.Exp10, 24, -149, 127) == abs);
        return Format(negative, digits, exp10);
    }

    /// <summary>The bits of a float (Java <c>Float.floatToIntBits</c>; .NET Framework has no <c>BitConverter.SingleToInt32Bits</c>).</summary>
    public static int FloatToIntBits(float f)
    {
        if (float.IsNaN(f))
        {
            return 0x7fc00000;
        }
        var bytes = BitConverter.GetBytes(f);
        return BitConverter.ToInt32(bytes, 0);
    }

    /// <summary>The float with these bits (Java <c>Float.intBitsToFloat</c>).</summary>
    public static float IntBitsToFloat(int bits) => BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);

    // The shortest decimal digits (no leading or trailing zeros) and exponent (value is
    // 0.digits × 10^exp10) that read back as mant × 2^exp2, the closest such, and Java's
    // rule that a one-digit result may be two digits if that's closer.
    private static (string Digits, int Exp10) Shortest(long mant, int exp2, Func<(BigInteger Mantissa, int Exp10), bool> readsBack)
    {
        // The exact decimal expansion: mant × 2^exp2 = exact × 10^exactExp.
        BigInteger exact;
        int exactExp;
        if (exp2 >= 0)
        {
            exact = new BigInteger(mant) << exp2;
            exactExp = 0;
        }
        else
        {
            exact = new BigInteger(mant) * BigInteger.Pow(5, -exp2);
            exactExp = exp2;
        }
        var exactDigits = exact.ToString(CultureInfo.InvariantCulture);
        // value = 0.exactDigits × 10^point
        var point = exactDigits.Length + exactExp;
        for (var p = 1; p <= 17; p++)
        {
            var (candidate, candidatePoint) = RoundDigits(exactDigits, point, p);
            if (readsBack((BigInteger.Parse(candidate, CultureInfo.InvariantCulture), candidatePoint - candidate.Length)))
            {
                if (p == 1)
                {
                    var (two, twoPoint) = RoundDigits(exactDigits, point, 2);
                    if (readsBack((BigInteger.Parse(two, CultureInfo.InvariantCulture), twoPoint - two.Length)))
                    {
                        (candidate, candidatePoint) = (two, twoPoint);
                    }
                }
                return Trim(candidate, candidatePoint);
            }
            // The nearest p-digit decimal doesn't read back; the next one up might, as the
            // interval of values that read back is wider above a power of two than below.
            var up = Increment(TruncateDigits(exactDigits, p), point);
            if (readsBack((BigInteger.Parse(up.Digits, CultureInfo.InvariantCulture), up.Point - up.Digits.Length)))
            {
                return Trim(up.Digits, up.Point);
            }
        }
        return Trim(exactDigits, point);
    }

    private static string TruncateDigits(string digits, int p) =>
        digits.Length <= p ? digits.PadRight(p, '0') : digits.Substring(0, p);

    private static (string Digits, int Point) Increment(string digits, int point)
    {
        var value = BigInteger.Parse(digits, CultureInfo.InvariantCulture) + 1;
        var s = value.ToString(CultureInfo.InvariantCulture);
        return s.Length > digits.Length ? (s.Substring(0, digits.Length), point + 1) : (s, point);
    }

    // Rounds 0.digits × 10^point to p significant digits, half to even.
    private static (string Digits, int Point) RoundDigits(string digits, int point, int p)
    {
        if (digits.Length <= p)
        {
            return (digits.PadRight(p, '0'), point);
        }
        var kept = digits.Substring(0, p);
        var next = digits[p];
        var restNonZero = false;
        for (var i = p + 1; i < digits.Length; i++)
        {
            if (digits[i] != '0')
            {
                restNonZero = true;
                break;
            }
        }
        var roundUp = next > '5' || (next == '5' && (restNonZero || (kept[kept.Length - 1] - '0') % 2 == 1));
        return roundUp ? Increment(kept, point) : (kept, point);
    }

    private static (string Digits, int Exp10) Trim(string digits, int point)
    {
        var end = digits.Length;
        while (end > 1 && digits[end - 1] == '0')
        {
            end--;
        }
        return (digits.Substring(0, end), point);
    }

    // Java's layout: plain between 10^-3 and 10^7, otherwise computerized scientific notation.
    private static string Format(bool negative, string digits, int point)
    {
        var sb = new StringBuilder(32);
        if (negative)
        {
            sb.Append('-');
        }
        if (point is > -3 and <= 7)
        {
            if (point <= 0)
            {
                sb.Append("0.").Append('0', -point).Append(digits);
            }
            else if (digits.Length <= point)
            {
                sb.Append(digits).Append('0', point - digits.Length).Append(".0");
            }
            else
            {
                sb.Append(digits, 0, point).Append('.').Append(digits, point, digits.Length - point);
            }
        }
        else
        {
            sb.Append(digits[0]).Append('.');
            if (digits.Length > 1)
            {
                sb.Append(digits, 1, digits.Length - 1);
            }
            else
            {
                sb.Append('0');
            }
            sb.Append('E').Append((point - 1).ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    /// <summary>Java's cast from double to long: NaN gives 0, and values out of range give the nearest bound.</summary>
    public static long DoubleToLong(double d)
    {
        if (double.IsNaN(d))
        {
            return 0;
        }
        if (d >= 9.2233720368547758E18)
        {
            return long.MaxValue;
        }
        if (d <= -9.2233720368547758E18)
        {
            return long.MinValue;
        }
        return (long)d;
    }

    /// <summary>Java's cast from double to int: NaN gives 0, and values out of range give the nearest bound.</summary>
    public static int DoubleToInt(double d)
    {
        if (double.IsNaN(d))
        {
            return 0;
        }
        if (d >= int.MaxValue)
        {
            return int.MaxValue;
        }
        if (d <= int.MinValue)
        {
            return int.MinValue;
        }
        return (int)d;
    }

    /// <summary>
    /// Java's <c>Math.abs(int)</c>: like <see cref="Math.Abs(int)"/>, but <see cref="int.MinValue"/>
    /// gives itself instead of throwing.
    /// </summary>
    public static int Abs(int value) => value == int.MinValue ? value : Math.Abs(value);

    /// <summary>
    /// Java's <c>Math.abs(long)</c>: like <see cref="Math.Abs(long)"/>, but
    /// <see cref="long.MinValue"/> gives itself instead of throwing.
    /// </summary>
    public static long Abs(long value) => value == long.MinValue ? value : Math.Abs(value);

    /// <summary>
    /// Java's <c>Math.ceil</c>: like <see cref="Math.Ceiling(double)"/>, but a value between -1
    /// and zero gives negative zero on every target (.NET Framework gives positive zero).
    /// </summary>
    public static double Ceiling(double d)
    {
        var result = Math.Ceiling(d);
        return result == 0 && (d < 0 || IsNegativeZero(d)) ? -0.0 : result;
    }

    /// <summary>
    /// Java's <c>Math.floor</c>: like <see cref="Math.Floor(double)"/>, but keeps the sign of a
    /// zero on every target.
    /// </summary>
    public static double Floor(double d)
    {
        var result = Math.Floor(d);
        return result == 0 ? (IsNegativeZero(d) ? -0.0 : 0.0) : result;
    }

    private static bool IsNegativeZero(double d) => d == 0 && BitConverter.DoubleToInt64Bits(d) < 0;

    /// <summary>Java's <c>Math.round(double)</c>: <c>floor(d + 0.5)</c>, computed exactly, as a long.</summary>
    public static long Round(double d)
    {
        if (double.IsNaN(d))
        {
            return 0;
        }
        var floor = Math.Floor(d);
        var diff = d - floor;
        var result = diff >= 0.5 ? floor + 1 : floor;
        return DoubleToLong(result);
    }

    /// <summary>
    /// Java's <c>Double.hashCode</c>: the two halves of the bits XORed, with every NaN the same.
    /// </summary>
    public static int DoubleHashCode(double d)
    {
        var bits = double.IsNaN(d) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(d);
        return (int)(bits ^ (long)((ulong)bits >> 32));
    }
    /// <summary>
    /// Java's <c>Double.compare</c>: a total order in which -0.0 comes before 0.0 and NaN comes after
    /// everything else, equal only to itself. (.NET's <c>CompareTo</c> puts NaN first instead.)
    /// </summary>
    public static int Compare(double a, double b)
    {
        if (a < b)
        {
            return -1;
        }
        if (a > b)
        {
            return 1;
        }
        var aBits = double.IsNaN(a) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(a);
        var bBits = double.IsNaN(b) ? 0x7ff8000000000000L : BitConverter.DoubleToInt64Bits(b);
        return aBits == bBits ? 0 : (aBits < bBits ? -1 : 1);
    }

    /// <summary>
    /// Java's <c>BigInteger.toByteArray()</c>: the two's-complement value, big-endian, in the
    /// fewest bytes that hold it with its sign bit.
    /// </summary>
    public static byte[] ToByteArray(BigInteger value)
    {
        var bytes = value.ToByteArray(); // little-endian, the fewest bytes
        Array.Reverse(bytes);
        return bytes;
    }

    /// <summary>
    /// Java's <c>BigInteger.longValue()</c>: the low 64 bits, so a value too big for a long wraps
    /// rather than failing as .NET's conversion does.
    /// </summary>
    public static long LowBits(BigInteger value)
    {
        var bytes = value.ToByteArray();
        var buffer = new byte[8];
        var fill = (byte)(bytes[bytes.Length - 1] >= 0x80 ? 0xFF : 0);
        for (var i = 0; i < 8; i++)
        {
            buffer[i] = i < bytes.Length ? bytes[i] : fill;
        }
        return BitConverter.ToInt64(buffer, 0);
    }

    /// <summary>
    /// Java's <c>BigInteger.doubleValue()</c>: the nearest double, ties to even. (.NET Framework's
    /// conversion truncates.)
    /// </summary>
    public static double ToDouble(BigInteger value) => DecimalToDouble(value, 0);
    /// <summary>
    /// Java's <c>BigInteger.hashCode()</c>, from the 32-bit words of the magnitude, most
    /// significant first, so hash codes (and the order of hashed collections) match the Java.
    /// </summary>
    public static int BigIntegerHashCode(BigInteger value)
    {
        var magnitude = BigInteger.Abs(value).ToByteArray(); // little-endian, maybe with a zero sign byte
        var length = magnitude.Length;
        while (length > 0 && magnitude[length - 1] == 0)
        {
            length--;
        }
        var words = (length + 3) / 4;
        var hash = 0;
        for (var w = words - 1; w >= 0; w--)
        {
            uint word = 0;
            for (var b = 3; b >= 0; b--)
            {
                var index = (w * 4) + b;
                word = (word << 8) | (index < length ? magnitude[index] : 0u);
            }
            hash = unchecked((31 * hash) + (int)word);
        }
        return unchecked(hash * value.Sign);
    }
}
