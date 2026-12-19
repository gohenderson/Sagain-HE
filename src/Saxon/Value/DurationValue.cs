// Ported from net/sf/saxon/value/DurationValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:duration value: a whole number of months (limited to 32 bits) and a decimal number of
/// seconds (unlimited). If both are non-zero they have the same sign.
/// </summary>
/// <remarks>
/// xs:dayTimeDuration and xs:yearMonthDuration are the subclasses
/// <see cref="DayTimeDurationValue"/> and <see cref="YearMonthDurationValue"/>.
/// </remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
#pragma warning disable CA1034 // Nested type keeps Java's structure: DurationValue.DurationComparable.
internal class DurationValue : AtomicValue, IXPathComparable, IAtomicMatchKey
{
    private static readonly UnicodeString ZeroDuration = Latin1.Of("PT0S");

    private readonly int _months;
    private readonly BigDecimal _seconds;

    /// <summary>A duration from a number of months and a number of seconds.</summary>
    /// <param name="months">The whole number of months.</param>
    /// <param name="seconds">The number of seconds, of the same sign as the months unless either is zero.</param>
    /// <param name="typeLabel">
    /// xs:duration or a type derived from it (but not xs:dayTimeDuration or xs:yearMonthDuration,
    /// which have their own classes).
    /// </param>
    /// <exception cref="ArgumentException">The months and seconds have different signs.</exception>
    public DurationValue(int months, BigDecimal seconds, IAtomicType typeLabel)
        : base(typeLabel)
    {
        if (seconds is null)
        {
            throw new ArgumentNullException(nameof(seconds));
        }
        if (Math.Sign(months) * seconds.Signum == -1)
        {
            throw new ArgumentException("The months and seconds components of a duration cannot have different sign");
        }
        _months = months;
        _seconds = seconds;
    }

    /// <summary>
    /// A duration from its ISO 8601 form <c>[-]PnYnMnDTnHnMnS</c>, or a
    /// <see cref="ValidationFailure"/> if the string isn't one.
    /// </summary>
    public static IConversionResult MakeDuration(UnicodeString s) => MakeDuration(s, true, true);

    /// <summary>
    /// A duration from its ISO 8601 form, allowing only the year and month components or only
    /// the day and time components if asked.
    /// </summary>
    protected static IConversionResult MakeDuration(UnicodeString s, bool allowYM, bool allowDT)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var seconds = BigDecimal.Zero;
        var months = 0;
        var negative = false;
        var tok = new JavaStringTokenizer(Whitespace.Trim(s).ToString(), "-+PYMDTHS");
        var components = 0;
        if (!tok.HasMoreTokens)
        {
            return BadDuration("empty string", s);
        }
        var part = tok.NextToken();
        if (part == "+")
        {
            return BadDuration("+ sign not allowed in a duration", s);
        }
        else if (part == "-")
        {
            negative = true;
            if (tok.HasMoreTokens)
            {
                part = tok.NextToken();
            }
            else
            {
                return BadDuration("'-' on its own is not a valid duration", s);
            }
        }
        if (part != "P")
        {
            return BadDuration("missing 'P'", s);
        }
        var state = 0;
        while (tok.HasMoreTokens)
        {
            part = tok.NextToken();
            if (part == "T")
            {
                state = 4;
                if (!tok.HasMoreTokens)
                {
                    return BadDuration("T must be followed by time components", s);
                }
                part = tok.NextToken();
            }
            if (!tok.HasMoreTokens)
            {
                return BadDuration("missing unit letter at end", s);
            }
            var delim = tok.NextToken()[0];
            if (!IsUnsignedInteger(part))
            {
                if (delim != 'S')
                {
                    return BadDuration("components other than 'S' must be unsigned integers", s);
                }
                if (!IsUnsignedDecimal(part))
                {
                    return BadDuration("invalid decimal format for 'S' component", s);
                }
            }
            BigDecimal partValue;
            try
            {
                partValue = BigDecimal.Parse(part).StripTrailingZeros();
            }
            catch (FormatException)
            {
                // Can't happen: the part has been checked.
                return BadDuration("non-numeric '" + delim + "' component", s);
            }
            switch (delim)
            {
                case 'Y':
                    if (state > 0)
                    {
                        return BadDuration("Y is out of sequence", s);
                    }
                    if (!allowYM)
                    {
                        return BadDuration("Year component is not allowed in dayTimeDuration", s);
                    }
                    try
                    {
                        months += checked(partValue.ToIntExact() * 12);
                    }
                    catch (ArithmeticException)
                    {
                        return BadDuration("Year component exceeds Saxon limits", s, "FODT0002");
                    }
                    state = 1;
                    components++;
                    break;
                case 'M':
                    if (state == 4 || state == 5)
                    {
                        if (!allowDT)
                        {
                            return BadDuration("Minute component is not allowed in yearMonthDuration", s);
                        }
                        seconds = seconds.Add(partValue.Multiply(BigDecimalValue.Sixty));
                        state = 6;
                        components++;
                        break;
                    }
                    else if (state == 0 || state == 1)
                    {
                        if (!allowYM)
                        {
                            return BadDuration("Month component is not allowed in dayTimeDuration", s);
                        }
                        try
                        {
                            months = checked(months + partValue.ToIntExact());
                        }
                        catch (ArithmeticException)
                        {
                            return BadDuration("Month component exceeds Saxon limits", s, "FODT0002");
                        }
                        state = 2;
                        components++;
                        break;
                    }
                    else
                    {
                        return BadDuration("M is out of sequence", s);
                    }
                case 'D':
                    if (state > 2)
                    {
                        return BadDuration("D is out of sequence", s);
                    }
                    if (!allowDT)
                    {
                        return BadDuration("Day component is not allowed in yearMonthDuration", s);
                    }
                    seconds = seconds.Add(partValue.Multiply(BigDecimalValue.SecondsPerDay));
                    state = 3;
                    components++;
                    break;
                case 'H':
                    if (state != 4)
                    {
                        return BadDuration("H is out of sequence", s);
                    }
                    if (!allowDT)
                    {
                        return BadDuration("Hour component is not allowed in yearMonthDuration", s);
                    }
                    seconds = seconds.Add(partValue.Multiply(BigDecimalValue.SecondsPerHour));
                    state = 5;
                    components++;
                    break;
                case 'S':
                    if (state < 4 || state > 7)
                    {
                        return BadDuration("S is out of sequence", s);
                    }
                    if (!allowDT)
                    {
                        return BadDuration("Seconds component is not allowed in yearMonthDuration", s);
                    }
                    seconds = seconds.Add(partValue);
                    state = 8;
                    components++;
                    break;
                default:
                    return BadDuration("misplaced " + delim, s);
            }
        }
        if (components == 0)
        {
            return BadDuration("Duration specifies no components", s);
        }
        if (negative)
        {
            months = -months;
            seconds = seconds.Negate();
        }
        return new DurationValue(months, seconds, BuiltInAtomicType.Duration);
    }

    private static bool IsUnsignedInteger(string s)
    {
        if (s.Length == 0)
        {
            return false;
        }
        foreach (var c in s)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }
        return true;
    }

    // Java's pattern [0-9]+(\.[0-9]+): the fraction is required.
    private static bool IsUnsignedDecimal(string s)
    {
        var dot = s.IndexOf('.');
        return dot > 0 && IsUnsignedInteger(s.Substring(0, dot)) && IsUnsignedInteger(s.Substring(dot + 1));
    }

    /// <summary>A FORG0001 failure for an invalid duration.</summary>
    protected static ValidationFailure BadDuration(string msg, UnicodeString s) =>
        BadDuration(msg, s, "FORG0001");

    /// <summary>A failure for an invalid duration, with the given error code.</summary>
    protected static ValidationFailure BadDuration(string msg, UnicodeString s, string errorCode) =>
        new("Invalid duration value '" + s + "' (" + msg + ')', errorCode);

    /// <summary>
    /// An unsigned whole number from its digits, with no sign or whitespace: -1 if the string
    /// isn't all digits, or -2 if it doesn't fit in a long.
    /// </summary>
    protected static long SimpleInteger(string s) =>
        JavaStringTokenizer.SimpleInteger(s ?? throw new ArgumentNullException(nameof(s)));

    /// <summary>
    /// The same duration with another type label. For xs:dayTimeDuration or
    /// xs:yearMonthDuration this makes a value of that class, keeping only its part of the duration.
    /// </summary>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata)
    {
        if (metadata is null)
        {
            throw new ArgumentNullException(nameof(metadata));
        }
        var req = metadata.Type.PrimitiveAtomicType;
        if (ReferenceEquals(req, BuiltInAtomicType.DayTimeDuration))
        {
            return new DayTimeDurationValue(_seconds);
        }
        else if (ReferenceEquals(req, BuiltInAtomicType.YearMonthDuration))
        {
            return new YearMonthDurationValue(_months, BuiltInAtomicType.YearMonthDuration);
        }
        else
        {
            return new DurationValue(_months, _seconds, metadata.Type);
        }
    }

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Duration;

    /// <summary>-1 for a negative duration, 0 for a zero-length one, +1 for a positive one.</summary>
    public int Signum => Math.Sign(Math.Sign(_months) + _seconds.Signum);

    /// <summary>The years of the normalized duration; never negative.</summary>
    public int Years => JavaNumbers.Abs(_months / 12);

    /// <summary>The months of the normalized duration, 0 to 11; never negative.</summary>
    public int Months => JavaNumbers.Abs(_months % 12);

    /// <summary>The days of the normalized duration; never negative.</summary>
    public long Days => JavaNumbers.Abs(GetDaysHoursMinutesAndSeconds()[0].ToLong());

    /// <summary>
    /// The days, hours, minutes and seconds of the normalized duration (the first three whole
    /// numbers), all with the sign of the duration.
    /// </summary>
    public BigDecimal[] GetDaysHoursMinutesAndSeconds()
    {
        var result = new BigDecimal[4];
        var (days, hms) = _seconds.DivideAndRemainder(BigDecimalValue.SecondsPerDay);
        result[0] = days;
        var (hours, ms) = hms.DivideAndRemainder(BigDecimalValue.SecondsPerHour);
        result[1] = hours;
        var (minutes, secs) = ms.DivideAndRemainder(BigDecimalValue.SecondsPerMinute);
        result[2] = minutes;
        result[3] = secs;
        return result;
    }

    /// <summary>The hours of the normalized duration, 0 to 23; never negative.</summary>
    public int Hours => (int)JavaNumbers.Abs(GetDaysHoursMinutesAndSeconds()[1].ToLong());

    /// <summary>The minutes of the normalized duration, 0 to 59; never negative.</summary>
    public int Minutes => (int)JavaNumbers.Abs(GetDaysHoursMinutesAndSeconds()[2].ToLong());

    /// <summary>
    /// The seconds of the normalized duration, with any fraction, under 60; never negative.
    /// </summary>
    public BigDecimal Seconds => GetDaysHoursMinutesAndSeconds()[3].Abs();

    /// <summary>The total months (ignoring days and time), with the sign of the duration.</summary>
    public int TotalMonths => _months;

    /// <summary>The total seconds (ignoring years and months), with the sign of the duration.</summary>
    public BigDecimal TotalSeconds => _seconds;

    /// <summary>
    /// The ISO 8601 form. XML Schema gives xs:duration no canonical form: zero components are
    /// left out, and a zero-length duration is <c>PT0S</c>.
    /// </summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            if (_months == 0 && _seconds.Signum == 0)
            {
                return ZeroDuration;
            }
            var sb = new UnicodeBuilder(16);
            if (Signum < 0)
            {
                sb.Append('-');
            }
            var years = Years;
            var months = Months;
            var dhms = GetDaysHoursMinutesAndSeconds();
            var days = dhms[0].Abs().ToLongExact();
            var hours = dhms[1].Abs().ToIntExact();
            var minutes = dhms[2].Abs().ToIntExact();
            var seconds = dhms[3].Abs();
            sb.Append('P');
            if (years != 0)
            {
                sb.Append(UnicodeString.FromLong(years)).Append('Y');
            }
            if (months != 0)
            {
                sb.Append(UnicodeString.FromLong(months)).Append('M');
            }
            if (days != 0)
            {
                sb.Append(UnicodeString.FromLong(days)).Append('D');
            }
            if (hours != 0 || minutes != 0 || seconds.Signum != 0)
            {
                sb.Append('T');
            }
            if (hours != 0)
            {
                sb.Append(UnicodeString.FromLong(hours)).Append('H');
            }
            if (minutes != 0)
            {
                sb.Append(UnicodeString.FromLong(minutes)).Append('M');
            }
            if (seconds.Signum != 0)
            {
                BigDecimalValue.DecimalToUnicodeString(seconds.StripTrailingZeros(), sb);
                sb.Append('S');
            }
            return sb.ToUnicodeString();
        }
    }

    /// <summary>A component of the normalized duration, negative if the duration is.</summary>
    public override AtomicValue? GetComponent(AccessorComponent component)
    {
        var negative = Signum < 0;
        switch (component)
        {
            case AccessorComponent.Year:
                return Int64Value.MakeIntegerValue(negative ? -Years : Years);
            case AccessorComponent.Month:
                return Int64Value.MakeIntegerValue(negative ? -Months : Months);
            case AccessorComponent.Day:
                return Int64Value.MakeIntegerValue(negative ? -Days : Days);
            case AccessorComponent.Hours:
                return Int64Value.MakeIntegerValue(negative ? -Hours : Hours);
            case AccessorComponent.Minutes:
                return Int64Value.MakeIntegerValue(negative ? -Minutes : Minutes);
            case AccessorComponent.Seconds:
                return new BigDecimalValue(negative ? Seconds.Negate() : Seconds);
            case AccessorComponent.WholeSeconds:
                var decimalSeconds = negative ? Seconds.Negate() : Seconds;
                return Int64Value.MakeIntegerValue(decimalSeconds.ToLong());
            default:
                throw new ArgumentException("Unknown component for duration: " + component, nameof(component));
        }
    }

    /// <inheritdoc/>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion) => this;

    /// <summary>
    /// The value itself under XPath 4.0, where any two durations can be compared; otherwise null,
    /// because xs:duration (unlike its two subtypes) isn't ordered.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? this : null;

    /// <summary>Compares the months, then the seconds.</summary>
    /// <exception cref="InvalidCastException">The other value isn't a duration.</exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is DurationValue d2)
        {
            var mDiff = _months.CompareTo(d2.TotalMonths);
            return mDiff == 0 ? _seconds.CompareTo(d2.TotalSeconds) : mDiff;
        }
        throw new InvalidCastException();
    }

    /// <summary>True if the other value is a duration of the same months and seconds.</summary>
    public override bool Equals(object? obj) =>
        obj is DurationValue d2 && _months == d2._months && _seconds.CompareTo(d2._seconds) == 0;

    /// <inheritdoc/>
    public override int GetHashCode() => _months ^ TotalSeconds.GetHashCode();

    /// <summary>Adds a duration; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual DurationValue Add(DurationValue other) =>
        throw new XPathException("Only subtypes of xs:duration can be added", "XPTY0004").AsTypeError();

    /// <summary>Subtracts a duration; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual DurationValue Subtract(DurationValue other) =>
        throw new XPathException("Only subtypes of xs:duration can be subtracted")
            .WithErrorCode("XPTY0004")
            .AsTypeError();

    /// <summary>The duration with its sign reversed, of the same type.</summary>
    public virtual DurationValue Negate() => new DurationValue(-_months, _seconds.Negate(), ItemType);

    /// <summary>Multiplies by a whole number.</summary>
    /// <exception cref="XPathException">The type can't be multiplied, or the result is out of range.</exception>
    public virtual DurationValue Multiply(long factor) => Multiply((double)factor);

    /// <summary>Multiplies by a double; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual DurationValue Multiply(double factor) =>
        throw new XPathException("Only subtypes of xs:duration can be multiplied by a number", "XPTY0004").AsTypeError();

    /// <summary>Multiplies by a decimal; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual DurationValue Multiply(BigDecimal factor) =>
        throw new XPathException("Only subtypes of xs:duration can be multiplied by a number", "XPTY0004").AsTypeError();

    /// <summary>Divides by a number; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual DurationValue Divide(double factor) =>
        throw new XPathException("Only subtypes of xs:duration can be divided by a number", "XPTY0004").AsTypeError();

    /// <summary>Divides by another duration; only the subtypes can.</summary>
    /// <exception cref="XPathException">Always, for xs:duration (XPTY0004).</exception>
    public virtual BigDecimalValue Divide(DurationValue other) =>
        throw new XPathException("Only subtypes of xs:duration can be divided by another duration", "XPTY0004").AsTypeError();

    /// <summary>A key that orders durations by XML Schema's rules (a partial order).</summary>
    public virtual DurationComparable GetSchemaComparable() => new(_months, _seconds);

    /// <summary>
    /// Stands for a duration under XML Schema's ordering, where a month has no fixed length, so
    /// some pairs (P1M and P30D) have no order.
    /// </summary>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "A partial order: CompareTo can answer SequenceTool.IndeterminateOrdering, which operators can't express.")]
    public class DurationComparable : IComparable<DurationComparable>
    {
        private static readonly int[] Shortest = { 0, 28, 59, 89, 120, 150, 181, 212, 242, 273, 303, 334 };
        private static readonly int[] Longest = { 0, 31, 62, 92, 123, 153, 184, 215, 245, 276, 306, 337 };

        private readonly int _months;
        private readonly BigDecimal _seconds;

        /// <summary>A key for a duration of the given months and seconds.</summary>
        public DurationComparable(int months, BigDecimal seconds)
        {
            _months = months;
            _seconds = seconds ?? throw new ArgumentNullException(nameof(seconds));
        }

        /// <summary>
        /// Compares by XML Schema's rules: -1, 0 or +1, or
        /// <see cref="SequenceTool.IndeterminateOrdering"/> if there is no defined order.
        /// </summary>
        public int CompareTo(DurationComparable? other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            if (_months == other._months)
            {
                return _seconds.CompareTo(other._seconds);
            }
            // The months differ, but enough seconds could tip the balance. As in the Java,
            // fractions of a second are assumed not to matter.
            var oneDay = 24e0 * 60e0 * 60e0;
            var min0 = (MonthsToDaysMinimum(_months) * oneDay) + _seconds.ToDouble();
            var max0 = (MonthsToDaysMaximum(_months) * oneDay) + _seconds.ToDouble();
            var min1 = (MonthsToDaysMinimum(other._months) * oneDay) + other._seconds.ToDouble();
            var max1 = (MonthsToDaysMaximum(other._months) * oneDay) + other._seconds.ToDouble();
            if (max0 < min1)
            {
                return -1;
            }
            else if (min0 > max1)
            {
                return +1;
            }
            else
            {
                return SequenceTool.IndeterminateOrdering;
            }
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is DurationComparable d && CompareTo(d) == 0;

        /// <inheritdoc/>
        public override int GetHashCode() => _months ^ _seconds.GetHashCode();

        private static int MonthsToDaysMinimum(int months)
        {
            if (months < 0)
            {
                return -MonthsToDaysMaximum(-months);
            }
            if (months < 12)
            {
                return Shortest[months];
            }
            var years = months / 12;
            var remainingMonths = months % 12;
            // The -1 allows for missing a leap day by starting at a bad time.
            var yearDays = unchecked((years * 365) + (years % 4) - (years % 100) + (years % 400) - 1);
            return unchecked(yearDays + MonthsToDaysMinimum(remainingMonths));
        }

        private static int MonthsToDaysMaximum(int months)
        {
            if (months < 0)
            {
                return -MonthsToDaysMinimum(-months);
            }
            if (months < 12)
            {
                return Longest[months];
            }
            var years = months / 12;
            var remainingMonths = months % 12;
            // The +1 allows for missing a leap day by starting at a bad time.
            var yearDays = unchecked((years * 365) + (years % 4) - (years % 100) + (years % 400) + 1);
            return unchecked(yearDays + MonthsToDaysMaximum(remainingMonths));
        }
    }
}
#pragma warning restore CA1034
