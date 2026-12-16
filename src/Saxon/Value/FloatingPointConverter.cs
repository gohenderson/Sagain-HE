// Ported from net/sf/saxon/value/FloatingPointConverter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using Sagain.Numerics;
using Sagain.Str;

namespace Sagain.Value;

/// <summary>
/// Formats doubles and floats as strings by the XPath rules.
/// </summary>
/// <remarks>
/// <para>The algorithm is (FPP)² from Guy L. Steele and Jon L. White, <i>How to Print
/// Floating-Point Numbers Accurately</i>, ACM SIGPLAN 1990, in three versions: one with long
/// arithmetic giving plain notation, one with big integers giving plain notation, and one with big
/// integers giving exponential notation. Which one is used depends on the value.</para>
/// <para>Saxon formats numbers itself because XPath's format differs from the platform's (no ".0"
/// on whole numbers, and its own range for exponential notation).</para>
/// <para>Subnormal numbers are handed to Java's <c>Double.toString</c> or <c>Float.toString</c>;
/// here they go to <see cref="JavaNumbers.DoubleToString"/> and
/// <see cref="JavaNumbers.FloatToString"/>, which give the same strings. Java's unused singleton
/// <c>THE_INSTANCE</c> isn't ported, so this is a static class.</para>
/// </remarks>
internal static class FloatingPointConverter
{
    private const string NegativeInfinity = "-INF";
    private const string PositiveInfinity = "INF";
    private const string NaNString = "NaN";

    private static readonly char[] CharForDigit = ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9'];

    /// <summary>The sign bit of a double.</summary>
    public const long DoubleSignMask = unchecked((long)0x8000000000000000L);
    private const long DoubleExpMask = 0x7ff0000000000000L;
    private const int DoubleExpShift = 52;
    private const int DoubleExpBias = 1023;
    private const long DoubleFractMask = 0xfffffffffffffL;

    /// <summary>The sign bit of a float.</summary>
    public const int FloatSignMask = unchecked((int)0x80000000);
    private const int FloatExpMask = 0x7f800000;
    private const int FloatExpShift = 23;
    private const int FloatExpBias = 127;
    private const int FloatFractMask = 0x7fffff;

    private static readonly BigInteger Ten = new(10);
    private static readonly BigInteger Nine = new(9);

    /// <summary>Appends an int in decimal.</summary>
    public static TwineBuilder AppendInt(TwineBuilder tb, int i)
    {
        if (tb is null)
        {
            throw new ArgumentNullException(nameof(tb));
        }
        // Java unrolls this for up to ten digits; it's only used for exponents.
        return tb.Append(i.ToString(CultureInfo.InvariantCulture));
    }

    // (FPP)² for doubles from 0.01 to 1000000 and floats from 0.000001 to 1000000, where XPath
    // wants plain notation and longs are big enough. The number is f × 2^(e-p).
    private static TwineBuilder Fppfpp(TwineBuilder tb, int e, long f, int p)
    {
        var r = f << Math.Max(e - p, 0);
        var s = 1L << Math.Max(0, -(e - p));
        var mMinus = 1L << Math.Max(e - p, 0);
        var mPlus = mMinus;
        var initial = true;

        // simpleFixup
        if (f == 1L << (p - 1))
        {
            mPlus <<= 1;
            r <<= 1;
            s <<= 1;
        }
        var k = 0;
        while (r < (s + 9) / 10)
        {
            // (s + 9) / 10 is ceiling(s / 10)
            k--;
            r *= 10;
            mMinus *= 10;
            mPlus *= 10;
        }
        while ((2 * r) + mPlus >= 2 * s)
        {
            s *= 10;
            k++;
        }
        for (var z = k; z < 0; z++)
        {
            if (initial)
            {
                tb = tb.Append('0').Append('.');
            }
            initial = false;
            tb = tb.Append('0');
        }
        // end simpleFixup

        bool low;
        bool high;
        int u;
        while (true)
        {
            k--;
            var r10 = r * 10;
            u = (int)(r10 / s);
            r = r10 - (u * s); // r * 10 % s, saving a division
            mMinus *= 10;
            mPlus *= 10;
            low = 2 * r < mMinus;
            high = 2 * r > (2 * s) - mPlus;
            if (low || high)
            {
                break;
            }
            if (k == -1)
            {
                if (initial)
                {
                    tb = tb.Append('0');
                }
                tb = tb.Append('.');
            }
            tb = tb.Append(CharForDigit[u]);
            initial = false;
        }
        if (high && (!low || 2 * r > s))
        {
            u++;
        }
        if (k == -1)
        {
            if (initial)
            {
                tb = tb.Append('0');
            }
            tb = tb.Append('.');
        }
        tb = tb.Append(CharForDigit[u]);
        for (var z = 0; z < k; z++)
        {
            tb = tb.Append('0');
        }
        return tb;
    }

    // (FPP)² for doubles from 0.000001 to 0.01, where XPath wants plain notation but the scale
    // factors are too big for longs.
    private static TwineBuilder FppfppBig(TwineBuilder tb, int e, long f, int p)
    {
        var r = new BigInteger(f) << Math.Max(e - p, 0);
        var s = BigInteger.One << Math.Max(0, -(e - p));
        var mMinus = BigInteger.One << Math.Max(e - p, 0);
        var mPlus = mMinus;
        var initial = true;

        // simpleFixup
        if (f == 1L << (p - 1))
        {
            mPlus <<= 1;
            r <<= 1;
            s <<= 1;
        }
        var k = 0;
        while (r.CompareTo((s + Nine) / Ten) < 0)
        {
            k--;
            r *= Ten;
            mMinus *= Ten;
            mPlus *= Ten;
        }
        while (((r << 1) + mPlus).CompareTo(s << 1) >= 0)
        {
            s *= Ten;
            k++;
        }
        for (var z = k; z < 0; z++)
        {
            if (initial)
            {
                tb = tb.Append('0').Append('.');
            }
            initial = false;
            tb = tb.Append('0');
        }
        // end simpleFixup

        bool low;
        bool high;
        int u;
        while (true)
        {
            k--;
            var r10 = r * Ten;
            u = (int)BigInteger.Divide(r10, s);
            r = BigInteger.Remainder(r10, s);
            mMinus *= Ten;
            mPlus *= Ten;
            var r2 = r << 1;
            low = r2.CompareTo(mMinus) < 0;
            high = r2.CompareTo((s << 1) - mPlus) > 0;
            if (low || high)
            {
                break;
            }
            if (k == -1)
            {
                if (initial)
                {
                    tb = tb.Append('0');
                }
                tb = tb.Append('.');
            }
            tb = tb.Append(CharForDigit[u]);
            initial = false;
        }
        if (high && (!low || (r << 1).CompareTo(s) > 0))
        {
            u++;
        }
        if (k == -1)
        {
            if (initial)
            {
                tb = tb.Append('0');
            }
            tb = tb.Append('.');
        }
        tb = tb.Append(CharForDigit[u]);
        for (var z = 0; z < k; z++)
        {
            tb = tb.Append('0');
        }
        return tb;
    }

    // (FPP)² for numbers outside 0.000001 to 1000000, where XPath wants exponential notation.
    private static TwineBuilder FppfppExponential(TwineBuilder tb, int e, long f, int p)
    {
        var r = new BigInteger(f) << Math.Max(e - p, 0);
        var s = BigInteger.One << Math.Max(0, -(e - p));
        var mMinus = BigInteger.One << Math.Max(e - p, 0);
        var mPlus = mMinus;
        var initial = true;
        var doneDot = false;

        // simpleFixup
        if (f == 1L << (p - 1))
        {
            mPlus <<= 1;
            r <<= 1;
            s <<= 1;
        }
        var k = 0;
        while (r.CompareTo((s + Nine) / Ten) < 0)
        {
            k--;
            r *= Ten;
            mMinus *= Ten;
            mPlus *= Ten;
        }
        while (((r << 1) + mPlus).CompareTo(s << 1) >= 0)
        {
            s *= Ten;
            k++;
        }
        // end simpleFixup

        var h = k - 1;
        bool low;
        bool high;
        int u;
        while (true)
        {
            k--;
            var r10 = r * Ten;
            u = (int)BigInteger.Divide(r10, s);
            r = BigInteger.Remainder(r10, s);
            mMinus *= Ten;
            mPlus *= Ten;
            var r2 = r << 1;
            low = r2.CompareTo(mMinus) < 0;
            high = r2.CompareTo((s << 1) - mPlus) > 0;
            if (low || high)
            {
                break;
            }
            tb = tb.Append(CharForDigit[u]);
            if (initial)
            {
                tb = tb.Append('.');
                doneDot = true;
            }
            initial = false;
        }
        if (high && (!low || (r << 1).CompareTo(s) > 0))
        {
            u++;
        }
        tb = tb.Append(CharForDigit[u]);
        if (!doneDot)
        {
            tb = tb.Append(".0");
        }
        tb = tb.Append('E');
        return AppendInt(tb, h);
    }

    /// <summary>Formats a double by the XPath rules.</summary>
    /// <param name="d">The double.</param>
    /// <param name="useExponential">
    /// True to force exponential notation; otherwise the caller decides by the value's range.
    /// </param>
    public static UnicodeString ConvertDouble(double d, bool useExponential)
    {
        var tb = TwineBuilder.Make(32);
        if (double.IsNegativeInfinity(d))
        {
            tb = tb.Append(NegativeInfinity);
        }
        else if (double.IsPositiveInfinity(d))
        {
            tb = tb.Append(PositiveInfinity);
        }
        else if (double.IsNaN(d))
        {
            tb = tb.Append(NaNString);
        }
        else if (d == 0.0)
        {
            if ((BitConverter.DoubleToInt64Bits(d) & DoubleSignMask) != 0)
            {
                tb = tb.Append('-');
            }
            tb = tb.Append('0');
            if (useExponential)
            {
                tb = tb.Append(".0E0");
            }
        }
        else if (d == double.MaxValue)
        {
            tb = tb.Append("1.7976931348623157E308");
        }
        else if (d == -double.MaxValue)
        {
            tb = tb.Append("-1.7976931348623157E308");
        }
        else if (d == double.Epsilon)
        {
            tb = tb.Append("4.9E-324");
        }
        else if (d == -double.Epsilon)
        {
            tb = tb.Append("-4.9E-324");
        }
        else
        {
            if (d < 0)
            {
                tb = tb.Append('-');
                d = -d;
            }
            var bits = BitConverter.DoubleToInt64Bits(d);
            var fraction = (1L << 52) | (bits & DoubleFractMask);
            var rawExp = (bits & DoubleExpMask) >> DoubleExpShift;
            var exp = (int)rawExp - DoubleExpBias;
            if (rawExp == 0)
            {
                // Subnormal: Java hands these to Double.toString.
                return tb.Append(JavaNumbers.DoubleToString(d)).ToUnicodeString();
            }
            if (useExponential)
            {
                tb = FppfppExponential(tb, exp, fraction, 52);
            }
            else if (d <= 0.01)
            {
                tb = FppfppBig(tb, exp, fraction, 52);
            }
            else
            {
                tb = Fppfpp(tb, exp, fraction, 52);
            }
        }
        return tb.ToUnicodeString();
    }

    /// <summary>Formats a float by the XPath rules.</summary>
    /// <param name="f">The float.</param>
    /// <param name="forceExponential">
    /// True to force exponential notation; otherwise it's used only outside the range 1e-6 to 1e6.
    /// </param>
    public static UnicodeString AppendFloat(float f, bool forceExponential)
    {
        var tb = TwineBuilder.Make(16);
        if (float.IsNegativeInfinity(f))
        {
            tb = tb.Append(NegativeInfinity);
        }
        else if (float.IsPositiveInfinity(f))
        {
            tb = tb.Append(PositiveInfinity);
        }
        else if (float.IsNaN(f))
        {
            tb = tb.Append(NaNString);
        }
        else if (f == 0.0)
        {
            if ((JavaNumbers.FloatToIntBits(f) & FloatSignMask) != 0)
            {
                tb = tb.Append('-');
            }
            tb = tb.Append('0');
        }
        else if (f == float.MaxValue)
        {
            tb = tb.Append("3.4028235E38");
        }
        else if (f == -float.MaxValue)
        {
            tb = tb.Append("-3.4028235E38");
        }
        else if (f == float.Epsilon)
        {
            tb = tb.Append("1.4E-45");
        }
        else if (f == -float.Epsilon)
        {
            tb = tb.Append("-1.4E-45");
        }
        else
        {
            if (f < 0)
            {
                tb = tb.Append('-');
                f = -f;
            }
            var bits = JavaNumbers.FloatToIntBits(f);
            var fraction = (1 << 23) | (bits & FloatFractMask);
            var rawExp = (bits & FloatExpMask) >> FloatExpShift;
            var exp = rawExp - FloatExpBias;
            const int precision = 23;
            if (rawExp == 0)
            {
                // Subnormal: Java hands these to Float.toString.
                return tb.Append(JavaNumbers.FloatToString(f)).ToUnicodeString();
            }
            tb = forceExponential || f >= 1000000 || f < 0.000001F
                ? FppfppExponential(tb, exp, fraction, precision)
                : Fppfpp(tb, exp, fraction, precision);
        }
        return tb.ToUnicodeString();
    }
}
