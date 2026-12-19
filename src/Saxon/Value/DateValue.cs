// Ported from net/sf/saxon/value/DateValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:date value: a year, month and day, and an optional timezone.</summary>
/// <remarks>
/// Java's <c>DateValue(LocalDate)</c> and <c>toLocalDate()</c> are <see cref="FromSystemDate"/>
/// and <see cref="ToSystemDate"/>, with a <see cref="DateTime"/>. Left out:
/// <c>DateValue(GregorianCalendar, int)</c>.
/// </remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal class DateValue : GDateValue, IXPathComparable
{
    // Days in 12000 years, to move negative Julian day numbers into the positive range.
    private const int DaysIn12000Years = (365 * 12000) + (12000 / 4) - (12000 / 100) + (12000 / 400);

    /// <summary>A date without a timezone.</summary>
    public DateValue(int year, int month, int day)
        : base(year, month, day, NoTimezone, BuiltInAtomicType.Date)
    {
    }

    /// <summary>A date with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public DateValue(int year, int month, int day, int tz)
        : base(year, month, day, tz, BuiltInAtomicType.Date)
    {
    }

    /// <summary>A value of xs:date or a type derived from it.</summary>
    public DateValue(int year, int month, int day, int tz, IAtomicMetadata type)
        : base(year, month, day, tz, type)
    {
    }

    /// <summary>
    /// A date from its lexical form, such as <c>2026-12-05</c> or <c>-0044-03-15Z</c>, or a
    /// <see cref="ValidationFailure"/>.
    /// </summary>
    public static IConversionResult TryParseDate(string s, bool allowYearZero)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var tok = new JavaStringTokenizer(Whitespace.Trim(s), "-:+TZ");
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        var part = tok.NextToken();
        var era = +1;
        if (part == "+")
        {
            return BadDate("Date must not start with '+' sign", s);
        }
        else if (part == "-")
        {
            era = -1;
            if (!tok.HasMoreTokens)
            {
                return BadDate("No year after '-'", s);
            }
            part = tok.NextToken();
        }
        if (part.Length < 4)
        {
            return BadDate("Year is less than four digits", s);
        }
        if (part.Length > 4 && part[0] == '0')
        {
            return BadDate("When year exceeds 4 digits, leading zeroes are not allowed", s);
        }
        var value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0 || value > int.MaxValue)
        {
            return value == -1
                ? BadDate("Non-numeric year component", s)
                : BadDate("Year is outside the range that Saxon can handle", s, "FODT0001");
        }
        var year = (int)value * era;
        if (year == 0 && !allowYearZero)
        {
            return BadDate("Year zero is not allowed", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        if (tok.NextToken() != "-")
        {
            return BadDate("Wrong delimiter after year", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadDate("Month must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadDate("Non-numeric month component", s);
        }
        var month = (int)value;
        if (month < 1 || month > 12)
        {
            return BadDate("Month is out of range", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        if (tok.NextToken() != "-")
        {
            return BadDate("Wrong delimiter after month", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadDate("Day must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadDate("Non-numeric day component", s);
        }
        var day = (int)value;
        if (day < 1 || day > 31)
        {
            return BadDate("Day is out of range", s);
        }
        var tzOffset = NoTimezone;
        if (tok.HasMoreTokens)
        {
            var delim = tok.NextToken();
            if (delim == "T")
            {
                return BadDate("Value includes time", s);
            }
            else if (delim == "Z")
            {
                tzOffset = 0;
                if (tok.HasMoreTokens)
                {
                    return BadDate("Continues after 'Z'", s);
                }
            }
            else if (delim == "+" || delim == "-")
            {
                if (!tok.HasMoreTokens)
                {
                    return BadDate("Missing timezone", s);
                }
                part = tok.NextToken();
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadDate("Non-numeric timezone hour component", s);
                }
                if (value > 14)
                {
                    return BadDate("Timezone hour is out of range", s);
                }
                var tzhour = (int)value;
                if (part.Length != 2)
                {
                    return BadDate("Timezone hour must be two digits", s);
                }
                if (!tok.HasMoreTokens)
                {
                    return BadDate("No minutes in timezone", s);
                }
                if (tok.NextToken() != ":")
                {
                    return BadDate("Wrong delimiter after timezone hour", s);
                }
                if (!tok.HasMoreTokens)
                {
                    return BadDate("No minutes in timezone", s);
                }
                part = tok.NextToken();
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadDate("Non-numeric timezone minute component", s);
                }
                if (value > 59)
                {
                    return BadDate("Timezone minute is out of range", s);
                }
                var tzminute = (int)value;
                if (part.Length != 2)
                {
                    return BadDate("Timezone minute must be two digits", s);
                }
                if (tok.HasMoreTokens)
                {
                    return BadDate("Continues after timezone", s);
                }
                tzOffset = (tzhour * 60) + tzminute;
                if (delim == "-")
                {
                    tzOffset = -tzOffset;
                }
            }
            else
            {
                return BadDate("Timezone format is incorrect", s);
            }
        }
        if (!IsValidDate(year, month, day))
        {
            return BadDate("Non-existent date", s);
        }
        return new DateValue(year, month, day, tzOffset);
    }

    /// <summary>A date from its lexical form, allowing year zero.</summary>
    /// <exception cref="ValidationException">The string isn't a valid date.</exception>
    public static DateValue ParseDate(string value) => (DateValue)TryParseDate(value, true).AsAtomic();

    private static ValidationFailure BadDate(string msg, string value) => BadDate(msg, value, "FORG0001");

    private static ValidationFailure BadDate(string msg, string value, string errorCode) =>
        new("Invalid date " + Err.Wrap(value, Err.Value) + " (" + msg + ")", errorCode);

    /// <summary>
    /// The date of a <see cref="DateTime"/>, without a timezone. (Java's
    /// <c>DateValue(LocalDate)</c>.)
    /// </summary>
    public static DateValue FromSystemDate(DateTime date) => new(date.Year, date.Month, date.Day);

    /// <summary>A date from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeDateValue(int year, int month, int day, int timezoneInMinutes)
    {
        if (!IsValidDate(year, month, day))
        {
            return new ValidationFailure("Invalid date value " + year + "-" + month + "-" + day);
        }
        if (!IsValidTimezone(timezoneInMinutes))
        {
            return new ValidationFailure("Invalid timezone offset " + timezoneInMinutes + " minutes", "FODT0003");
        }
        return new DateValue(year, month, day, timezoneInMinutes);
    }

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Date;

    /// <summary>The day after the given date.</summary>
    public static DateValue Tomorrow(int year, int month, int day)
    {
        if (IsValidDate(year, month, day + 1))
        {
            return new DateValue(year, month, day + 1);
        }
        else if (month < 12)
        {
            return new DateValue(year, month + 1, 1);
        }
        return new DateValue(year + 1, 1, 1);
    }

    /// <summary>The day before the given date.</summary>
    public static DateValue Yesterday(int year, int month, int day)
    {
        if (day > 1)
        {
            return new DateValue(year, month, day - 1);
        }
        else if (month > 1)
        {
            return month == 3 && IsLeapYear(year)
                ? new DateValue(year, 2, 29)
                : new DateValue(year, month - 1, DaysInMonth(month - 1));
        }
        return new DateValue(year - 1, 12, 31);
    }

    /// <summary>The lexical form, such as <c>2026-12-05</c> or <c>-0044-03-15Z</c>.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = AppendYear(tb, Year).Append('-');
            tb = AppendTwoDigits(tb, Month).Append('-');
            tb = AppendTwoDigits(tb, Day);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>
    /// The canonical form: a timezone over +12:00 or at or under -12:00 is moved by a day into
    /// range, as XML Schema says.
    /// </summary>
    public override UnicodeString CanonicalLexicalRepresentation
    {
        get
        {
            var target = this;
            if (HasTimezone)
            {
                if (TimezoneInMinutes > 12 * 60)
                {
                    target = AdjustTimezone(TimezoneInMinutes - (24 * 60));
                }
                else if (TimezoneInMinutes <= -12 * 60)
                {
                    target = AdjustTimezone(TimezoneInMinutes + (24 * 60));
                }
            }
            return target.UnicodeStringValue;
        }
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        new DateValue(Year, Month, Day, TimezoneInMinutes, metadata);

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz) => AdjustTimezone(tz);

    /// <summary>
    /// The date in another timezone: the date of midnight at its start, moved to that timezone.
    /// </summary>
    public new DateValue AdjustTimezone(int timezone)
    {
        var dt = ToDateTime().AdjustTimezone(timezone);
        return new DateValue(dt.Year, dt.Month, dt.Day, dt.TimezoneInMinutes);
    }

    /// <inheritdoc/>
    protected override CalendarValue AddCore(DurationValue duration) => Add(duration);

    /// <summary>
    /// Adds a dayTimeDuration (whole days; a part day moves a negative duration back a day) or a
    /// yearMonthDuration (keeping the day, moved back to the end of the month if needed).
    /// </summary>
    /// <exception cref="XPathException">The duration is a plain xs:duration (XPTY0004), or more than 2^31 days.</exception>
    public new DateValue Add(DurationValue duration)
    {
        if (duration is DayTimeDurationValue)
        {
            var (wholeDays, partDays) = duration.TotalSeconds.DivideAndRemainder(BigDecimalValue.SecondsPerDay);
            var partDay = partDays.Signum != 0;
            var days = wholeDays.ToLong();
            if (JavaNumbers.Abs(days) >= int.MaxValue)
            {
                throw new XPathException("Saxon limit: cannot add/subtract more than 2^31 days to a date");
            }
            var negative = duration.Signum < 0;
            var julian = GetJulianDayNumber();
            var d = DateFromJulianDayNumber(unchecked(julian + (int)days));
            if (partDay && negative)
            {
                d = Yesterday(d.Year, d.Month, d.Day);
            }
            return new DateValue(d.Year, d.Month, d.Day, TimezoneInMinutes);
        }
        else if (duration is YearMonthDurationValue ym)
        {
            var months = ym.LengthInMonths;
            var m = Month - 1 + months;
            var y = Year + (m / 12);
            m %= 12;
            if (m < 0)
            {
                m += 12;
                y -= 1;
            }
            m++;
            var d = Day;
            while (!IsValidDate(y, m, d))
            {
                d -= 1;
            }
            return new DateValue(y, m, d, TimezoneInMinutes);
        }
        throw new XPathException("Date arithmetic is not available for xs:duration, only for its subtypes")
            .AsTypeError().WithErrorCode("XPTY0004");
    }

    /// <inheritdoc/>
    /// <exception cref="XPathException">The other value isn't a date (XPTY0004).</exception>
    public override DayTimeDurationValue Subtract(CalendarValue other, int implicitTimezone)
    {
        if (other is not DateValue)
        {
            throw new XPathException("First operand of '-' is a date, but the second is not")
                .AsTypeError().WithErrorCode("XPTY0004");
        }
        return base.Subtract(other, implicitTimezone);
    }

    /// <summary>The value itself if it has a timezone; otherwise the value in the implicit timezone.</summary>
    /// <exception cref="NoDynamicContextException">The value has no timezone and the implicit timezone isn't known.</exception>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion)
    {
        if (HasTimezone)
        {
            return this;
        }
        if (implicitTimezone == MissingTimezone)
        {
            throw new NoDynamicContextException("Unknown implicit timezone");
        }
        return AdjustTimezone(implicitTimezone);
    }

    /// <summary>Compares with another date when no implicit timezone is needed.</summary>
    /// <exception cref="InvalidCastException">
    /// The other value isn't a date, or one has a timezone and the other hasn't.
    /// </exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is DateValue v2)
        {
            try
            {
                return CompareTo(v2, MissingTimezone);
            }
            catch (Exception err) when (err is NoDynamicContextException or XPathException or InvalidCastException)
            {
                throw new InvalidCastException("Date comparison requires access to implicit timezone");
            }
        }
        throw new InvalidCastException("Cannot compare xs:date to " + other);
    }

    /// <summary>
    /// The Julian day number of a date (proleptic Gregorian, with year zero), as used for date
    /// arithmetic. Day 0 is 24 November 4714 BCE.
    /// </summary>
    public static int GetJulianDayNumber(int year, int month, int day)
    {
        var z = year - (month < 3 ? 1 : 0);
        var f = MonthData[month - 1];
        if (z >= 0)
        {
            return unchecked(day + f + (365 * z) + (z / 4) - (z / 100) + (z / 400) + 1721118);
        }
        z += 12000;
        var j = unchecked(day + f + (365 * z) + (z / 4) - (z / 100) + (z / 400) + 1721118);
        return unchecked(j - DaysIn12000Years);
    }

    /// <summary>The Julian day number of this date.</summary>
    public int GetJulianDayNumber() => GetJulianDayNumber(Year, Month, Day);

    /// <summary>The date of a Julian day number, without a timezone.</summary>
    public static DateValue DateFromJulianDayNumber(long julianDayNumber)
    {
        if (julianDayNumber >= 0)
        {
            var l = julianDayNumber + 68569 + 1; // +1 because Julian days start at noon
            var n = 4 * l / 146097;
            l -= ((146097 * n) + 3) / 4;
            var i = 4000 * (l + 1) / 1461001;
            l = l - (1461 * i / 4) + 31;
            var j = 80 * l / 2447;
            var d = l - (2447 * j / 80);
            l = j / 11;
            var m = j + 2 - (12 * l);
            var y = (100 * (n - 49)) + i + l;
            return new DateValue((int)y, (int)m, (int)d, NoTimezone, BuiltInAtomicType.Date);
        }
        var dt = DateFromJulianDayNumber(julianDayNumber + DaysIn12000Years);
        return new DateValue(dt.Year - 12000, dt.Month, dt.Day, dt.TimezoneInMinutes);
    }

    /// <summary>The day of the year, 1 to 366.</summary>
    public static int GetDayWithinYear(int year, int month, int day) =>
        GetJulianDayNumber(year, month, day) - GetJulianDayNumber(year, 1, 1) + 1;

    /// <summary>The day of the week, 1 (Monday) to 7 (Sunday).</summary>
    public static int GetDayOfWeek(int year, int month, int day)
    {
        var d = GetJulianDayNumber(year, month, day);
        d -= 2378500; // 1800-01-05; any Monday would do
        while (d <= 0)
        {
            d += 70000000; // any big enough multiple of 7 would do
        }
        return ((d - 1) % 7) + 1;
    }

    /// <summary>
    /// The ISO 8601 week number, 1 to 53: weeks start on Monday, and week 1 holds the year's
    /// first Thursday.
    /// </summary>
    /// <remarks>
    /// The Java asks <c>java.time.LocalDate</c>; the port computes it from the Julian day number
    /// (.NET Framework has no <c>ISOWeek</c>), which also works outside .NET's years 1 to 9999.
    /// </remarks>
    public static int GetWeekNumber(int year, int month, int day)
    {
        var jd = GetJulianDayNumber(year, month, day);
        var thursday = jd - GetDayOfWeek(year, month, day) + 4;
        var thursdayYear = DateFromJulianDayNumber(thursday).Year;
        return ((thursday - GetJulianDayNumber(thursdayYear, 1, 1)) / 7) + 1;
    }

    /// <summary>
    /// The week of the month, by the same First Thursday rule as ISO 8601 weeks of the year (a
    /// day in a first week without a Thursday belongs to the previous month's last week).
    /// </summary>
    public static int GetWeekNumberWithinMonth(int year, int month, int day)
    {
        var firstDay = GetDayOfWeek(year, month, 1);
        if (firstDay > 4 && (firstDay + day) <= 8)
        {
            var lastDayPrevMonth = Yesterday(year, month, 1);
            return GetWeekNumberWithinMonth(lastDayPrevMonth.Year, lastDayPrevMonth.Month, lastDayPrevMonth.Day);
        }
        var inc = firstDay < 5 ? 1 : 0;
        return ((day + firstDay - 2) / 7) + inc;
    }

    /// <summary>The date as a <see cref="DateTime"/> at midnight, of unspecified kind. (Java <c>toLocalDate()</c>.)</summary>
    /// <exception cref="ArgumentOutOfRangeException">The year is outside 1 to 9999.</exception>
    public DateTime ToSystemDate() => new(Year, Month, Day);
}
