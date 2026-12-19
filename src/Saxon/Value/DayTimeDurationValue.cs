// Ported from net/sf/saxon/value/DayTimeDurationValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:dayTimeDuration value: a decimal number of seconds.</summary>
/// <remarks>
/// Java's <c>fromJavaDuration</c> and <c>toJavaDuration</c> are <see cref="FromTimeSpan"/> and
/// <see cref="ToTimeSpan"/>.
/// </remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal sealed class DayTimeDurationValue : DurationValue
{
    /// <summary>A dayTimeDuration of the given number of seconds.</summary>
    public DayTimeDurationValue(BigDecimal seconds)
        : this(seconds, BuiltInAtomicType.DayTimeDuration)
    {
    }

    /// <summary>A value of xs:dayTimeDuration or a type derived from it.</summary>
    public DayTimeDurationValue(BigDecimal seconds, IAtomicType typeLabel)
        : base(0, seconds, typeLabel)
    {
    }

    /// <summary>
    /// A dayTimeDuration from its lexical form (<c>[-]PnDTnHnMnS</c>), or a
    /// <see cref="ValidationFailure"/>.
    /// </summary>
    public static IConversionResult MakeDayTimeDurationValue(UnicodeString s)
    {
        var d = MakeDuration(s, false, true);
        if (d is ValidationFailure)
        {
            return d;
        }
        return Converter.DurationToDayTimeDuration.Instance.Convert((DurationValue)d);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        new DayTimeDurationValue(TotalSeconds, (metadata ?? throw new ArgumentNullException(nameof(metadata))).Type);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.DayTimeDuration;

    /// <summary>The canonical form, such as <c>P1DT2H</c>; zero is <c>PT0S</c>.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var sb = new UnicodeBuilder(16);
            if (Signum < 0)
            {
                sb.Append('-');
            }
            var parts = GetDaysHoursMinutesAndSeconds();
            var days = parts[0].Abs().StripTrailingZeros();
            var hours = parts[1].Abs().StripTrailingZeros();
            var minutes = parts[2].Abs().StripTrailingZeros();
            var seconds = parts[3].Abs().StripTrailingZeros();
            sb.Append('P');
            if (days.Signum != 0)
            {
                BigDecimalValue.DecimalToUnicodeString(days, sb).Append('D');
            }
            if (days.Signum == 0 || hours.Signum != 0 || minutes.Signum != 0 || seconds.Signum != 0)
            {
                sb.Append('T');
            }
            if (hours.Signum != 0)
            {
                BigDecimalValue.DecimalToUnicodeString(hours, sb).Append('H');
            }
            if (minutes.Signum != 0)
            {
                BigDecimalValue.DecimalToUnicodeString(minutes, sb).Append('M');
            }
            if (parts[3].Signum != 0 || (days.Signum == 0 && minutes.Signum == 0 && hours.Signum == 0))
            {
                BigDecimalValue.DecimalToUnicodeString(seconds, sb).Append('S');
            }
            return sb.ToUnicodeString();
        }
    }

    /// <summary>A debugging form, such as <c>DayTimeDuration 90S</c>, as in the Java.</summary>
    public override string ToString() => "DayTimeDuration " + TotalSeconds + "S";

    /// <summary>The length in seconds, as a double.</summary>
    public double LengthInSeconds => TotalSeconds.ToDouble();

    /// <summary>The length in microseconds, truncated toward zero.</summary>
    /// <exception cref="ArithmeticException">The length doesn't fit in a long.</exception>
    public long LengthInMicroseconds
    {
        get
        {
            if (TotalSeconds.Abs().CompareTo(BigDecimal.ValueOf(long.MaxValue / 1_000_000)) > 0)
            {
                throw new ArithmeticException("Value is too large to be expressed in microseconds");
            }
            return TotalSeconds.Multiply(BigDecimalValue.OneMillion).ToLong();
        }
    }

    /// <summary>A dayTimeDuration of the given number of milliseconds.</summary>
    public static DayTimeDurationValue FromMilliseconds(long milliseconds) =>
        new(new BigDecimal(new BigInteger(milliseconds), 3));

    /// <summary>A dayTimeDuration of the given number of nanoseconds.</summary>
    public static DayTimeDurationValue FromNanoseconds(long nanoseconds) =>
        new(new BigDecimal(new BigInteger(nanoseconds), 9));

    /// <summary>
    /// A dayTimeDuration of the same length as a <see cref="TimeSpan"/>. (Java
    /// <c>fromJavaDuration</c>, which takes a <c>java.time.Duration</c>.)
    /// </summary>
    public static DayTimeDurationValue FromTimeSpan(TimeSpan duration) =>
        new(new BigDecimal(new BigInteger(duration.Ticks), 7));

    /// <summary>
    /// The length as a <see cref="TimeSpan"/>, truncated to whole ticks of 100 nanoseconds. (Java
    /// <c>toJavaDuration</c>, which gives a <c>java.time.Duration</c>.)
    /// </summary>
    /// <exception cref="OverflowException">The length is beyond what a TimeSpan holds.</exception>
    public TimeSpan ToTimeSpan()
    {
        var ticks = TotalSeconds.Multiply(BigDecimal.ValueOf(TimeSpan.TicksPerSecond)).ToBigInteger();
        if (ticks < long.MinValue || ticks > long.MaxValue)
        {
            throw new OverflowException("Duration is too long for a TimeSpan");
        }
        return TimeSpan.FromTicks((long)ticks);
    }

    /// <inheritdoc/>
    public override DurationValue Multiply(long factor) =>
        new DayTimeDurationValue(TotalSeconds.Multiply(BigDecimal.ValueOf(factor)));

    /// <summary>Multiplies by a double.</summary>
    /// <exception cref="XPathException">The factor is NaN (FOCA0005) or infinite (FODT0002).</exception>
    public override DurationValue Multiply(double factor)
    {
        if (double.IsNaN(factor))
        {
            throw new XPathException("Cannot multiply a duration by NaN", "FOCA0005");
        }
        if (double.IsInfinity(factor))
        {
            throw new XPathException("Cannot multiply a duration by infinity", "FODT0002");
        }
        return Multiply(BigDecimal.ValueOf(factor));
    }

    /// <inheritdoc/>
    public override DurationValue Multiply(BigDecimal factor) =>
        new DayTimeDurationValue(TotalSeconds.Multiply(factor), BuiltInAtomicType.DayTimeDuration);

    /// <summary>Divides by a double.</summary>
    /// <exception cref="XPathException">The divisor is NaN (FOCA0005) or zero (FODT0002).</exception>
    /// <exception cref="ArithmeticException">
    /// The quotient has no exact decimal form (as in the Java, which divides exactly).
    /// </exception>
    public override DurationValue Divide(double factor)
    {
        if (double.IsNaN(factor))
        {
            throw new XPathException("Cannot divide a duration by NaN", "FOCA0005");
        }
        if (factor == 0)
        {
            throw new XPathException("Cannot divide a duration by zero", "FODT0002");
        }
        return new DayTimeDurationValue(TotalSeconds.Divide(BigDecimal.ValueOf(factor)), BuiltInAtomicType.DayTimeDuration);
    }

    /// <summary>The ratio of two dayTimeDurations, to 20 decimal places.</summary>
    /// <exception cref="XPathException">
    /// The other duration is zero (FOAR0001) or not a dayTimeDuration (XPTY0004).
    /// </exception>
    public override BigDecimalValue Divide(DurationValue other)
    {
        if (other is DayTimeDurationValue)
        {
            var v1 = TotalSeconds;
            var v2 = other.TotalSeconds;
            if (v2.Signum == 0)
            {
                throw new XPathException("Divide by zero (durations)", "FOAR0001");
            }
            return new BigDecimalValue(v1.Divide(v2, 20, RoundingMode.HalfEven));
        }
        throw new XPathException("Cannot divide two durations of different type", "XPTY0004");
    }

    /// <summary>Adds a dayTimeDuration.</summary>
    /// <exception cref="XPathException">The other duration isn't a dayTimeDuration (XPTY0004).</exception>
    public override DurationValue Add(DurationValue other)
    {
        if (other is DayTimeDurationValue d2)
        {
            return new DayTimeDurationValue(TotalSeconds.Add(d2.TotalSeconds));
        }
        throw new XPathException("Cannot add two durations of different type", "XPTY0004");
    }

    /// <summary>Subtracts a dayTimeDuration.</summary>
    /// <exception cref="XPathException">The other duration isn't a dayTimeDuration (XPTY0004).</exception>
    public override DurationValue Subtract(DurationValue other)
    {
        if (other is DayTimeDurationValue d2)
        {
            return new DayTimeDurationValue(TotalSeconds.Subtract(d2.TotalSeconds));
        }
        throw new XPathException("Cannot subtract two durations of different type", "XPTY0004").AsTypeError();
    }

    /// <inheritdoc/>
    public override DurationValue Negate() => new DayTimeDurationValue(TotalSeconds.Negate());

    /// <summary>
    /// Under XPath 4.0, an xs:duration of the same length (so that it compares with any
    /// duration); otherwise the value itself.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DurationValue(TotalMonths, TotalSeconds, BuiltInAtomicType.Duration) : this;
}
