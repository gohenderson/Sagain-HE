// Ported from net/sf/saxon/value/DateTimeValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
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
/// An xs:dateTime value (or xs:dateTimeStamp): a year, month, day, hour, minute and decimal
/// seconds as written, and an optional timezone.
/// </summary>
/// <remarks>
/// <para>The Java converts to and from <c>java.time</c> and <c>java.util</c> types, and
/// implements <c>TemporalAccessor</c>. The port converts to and from .NET's types instead:
/// <see cref="FromDateTimeOffset"/> (Java <c>fromOffsetDateTime</c> and
/// <c>fromZonedDateTime</c>), <see cref="FromSystemDateTime"/> (<c>fromLocalDateTime</c>),
/// <see cref="FromEpochMilliseconds"/> (<c>fromJavaTime</c> and <c>fromJavaDate</c>),
/// <see cref="FromEpochSeconds"/> (<c>fromJavaInstant</c>), <see cref="ToDateTimeOffset"/>
/// (<c>toOffsetDateTime</c>, <c>toZonedDateTime</c> and <c>toJavaInstant</c>) and
/// <see cref="ToSystemDateTime"/> (<c>toLocalDateTime</c>). Left out: <c>fromCalendar</c>,
/// <c>getCalendar</c>, <c>isSupported</c> and <c>getLong</c>.</para>
/// <para>Not ported: <c>checkValidInJavascript</c> (Saxon-JS).</para>
/// </remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
#pragma warning disable CA1034 // Nested type keeps Java's structure: DateTimeValue.DateTimeComparable.
internal sealed class DateTimeValue : CalendarValue, IXPathComparable
{
    /// <summary>The start of 1970 in UTC, the epoch of Unix time.</summary>
    public static readonly DateTimeValue Epoch = new(1970, 1, 1, 0, 0, BigDecimal.Zero, 0);

    private readonly int _year;
    private readonly int _month;
    private readonly int _day;
    private readonly int _hour;
    private readonly int _minute;
    private readonly BigDecimal _seconds;

    /// <summary>A dateTime of the given type, from its parts as written.</summary>
    /// <param name="year">The year; 0 is 1 BCE.</param>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="day">The day, 1 to 31.</param>
    /// <param name="hour">The hour, 0 to 23.</param>
    /// <param name="minute">The minute, 0 to 59.</param>
    /// <param name="seconds">The seconds, at least 0 and under 60.</param>
    /// <param name="tzMinutes">The timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</param>
    /// <param name="typeLabel">xs:dateTime or a type derived from it.</param>
    public DateTimeValue(int year, int month, int day, int hour, int minute, BigDecimal seconds, int tzMinutes, IAtomicMetadata typeLabel)
        : base(typeLabel, tzMinutes)
    {
        _year = year;
        _month = month;
        _day = day;
        _hour = hour;
        _minute = minute;
        _seconds = seconds ?? throw new ArgumentNullException(nameof(seconds));
    }

    /// <summary>
    /// A dateTime from its parts as written: of type xs:dateTimeStamp if it has a timezone, or
    /// xs:dateTime if not.
    /// </summary>
    public DateTimeValue(int year, int month, int day, int hour, int minute, BigDecimal seconds, int tzMinutes)
        : this(year, month, day, hour, minute, seconds, tzMinutes,
               tzMinutes == NoTimezone ? BuiltInAtomicType.DateTime : BuiltInAtomicType.DateTimeStamp)
    {
    }

    /// <summary>The current date and time in the local timezone.</summary>
    public static DateTimeValue Now() => FromDateTimeOffset(DateTimeOffset.Now);

    /// <summary>
    /// The current date and time of a query or transformation: the controller's, which stays the
    /// same while it runs, or <see cref="Now"/> where there is no controller, as when an
    /// expression is evaluated at compile time.
    /// </summary>
    /// <param name="context">The dynamic context, or null.</param>
    public static DateTimeValue GetCurrentDateTime(Sagain.Expr.IXPathContext? context) =>
        context?.Controller is { } c ? c.CurrentDateTime : Now();

    /// <summary>
    /// The dateTime <paramref name="time"/> milliseconds after (or before) the start of 1970 in
    /// UTC. (Java <c>fromJavaTime</c>.)
    /// </summary>
    public static DateTimeValue FromEpochMilliseconds(long time) =>
        Epoch.Add(DayTimeDurationValue.FromMilliseconds(time));

    /// <summary>
    /// The dateTime the given seconds and nanoseconds after (or before) the start of 1970 in
    /// UTC. (Java <c>fromJavaInstant</c>.)
    /// </summary>
    public static DateTimeValue FromEpochSeconds(long seconds, int nano)
    {
        var totalNanoseconds = (new BigInteger(seconds) * 1_000_000_000L) + nano;
        return Epoch.Add(new DayTimeDurationValue(new BigDecimal(totalNanoseconds, 9)));
    }

    /// <summary>
    /// The dateTime with the same date, time and offset as a <see cref="DateTimeOffset"/>.
    /// (Java <c>fromOffsetDateTime</c>.)
    /// </summary>
    public static DateTimeValue FromDateTimeOffset(DateTimeOffset value)
    {
        var tz = (int)(value.Offset.Ticks / TimeSpan.TicksPerMinute);
        var nanos = (int)(value.Ticks % TimeSpan.TicksPerSecond) * 100;
        return new DateTimeValue(value.Year, value.Month, value.Day, value.Hour, value.Minute,
                                 MakeSeconds(value.Second, nanos), tz);
    }

    /// <summary>
    /// The dateTime with the same date and time as a <see cref="DateTime"/>, without a timezone
    /// whatever the <see cref="DateTime.Kind"/>. (Java <c>fromLocalDateTime</c>.)
    /// </summary>
    public static DateTimeValue FromSystemDateTime(DateTime value)
    {
        var nanos = (int)(value.Ticks % TimeSpan.TicksPerSecond) * 100;
        return new DateTimeValue(value.Year, value.Month, value.Day, value.Hour, value.Minute,
                                 MakeSeconds(value.Second, nanos), NoTimezone);
    }

    /// <summary>Seconds as a decimal from whole seconds and nanoseconds, without trailing zeros.</summary>
    public static BigDecimal MakeSeconds(int wholeSeconds, int nanoSeconds) =>
        BigDecimal.ValueOf(wholeSeconds).Add(BigDecimal.ValueOf(nanoSeconds).ScaleByPowerOfTen(-9)).StripTrailingZeros();

    /// <summary>Decimal seconds as whole seconds and nanoseconds (truncated).</summary>
    public static int[] SplitSeconds(BigDecimal seconds)
    {
        if (seconds is null)
        {
            throw new ArgumentNullException(nameof(seconds));
        }
        var (whole, fraction) = seconds.DivideAndRemainder(BigDecimal.One);
        return new[] { (int)whole.ToLong(), (int)fraction.ScaleByPowerOfTen(9).ToLong() };
    }

    /// <summary>Appends seconds as two digits and any fraction (to nanoseconds, without trailing zeros).</summary>
    public static TwineBuilder FormatSeconds(BigDecimal seconds, TwineBuilder tb)
    {
        var split = SplitSeconds(seconds);
        tb = AppendTwoDigits(tb, split[0]);
        if (split[1] != 0)
        {
            tb = tb.Append('.');
            var ms = split[1];
            var div = 100_000_000;
            while (ms > 0)
            {
                var d = ms / div;
                tb = tb.Append((char)(d + '0'));
                ms %= div;
                div /= 10;
            }
        }
        return tb;
    }

    /// <summary>
    /// A dateTime from a date and a time (<c>fn:dateTime</c>), or null if either is null.
    /// </summary>
    /// <exception cref="XPathException">The two have different timezones (FORG0008).</exception>
    public static DateTimeValue? MakeDateTimeValue(DateValue? date, TimeValue? time)
    {
        if (date is null || time is null)
        {
            return null;
        }
        var tz1 = date.TimezoneInMinutes;
        var tz2 = time.TimezoneInMinutes;
        if (tz1 != NoTimezone && tz2 != NoTimezone && tz1 != tz2)
        {
            throw new XPathException("Supplied date and time are in different timezones", "FORG0008");
        }
        return new DateTimeValue(date.Year, date.Month, date.Day, time.Hour, time.Minute, time.Second, Math.Max(tz1, tz2));
    }

    /// <summary>A dateTime from its lexical form, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeDateTimeValue(UnicodeString s, ConversionRules rules)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        var tok = new JavaStringTokenizer(Whitespace.Trim(s).ToString(), "-:.+TZ");
        if (!tok.HasMoreTokens)
        {
            return BadDate("too short", s);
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
        var value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0 || value > int.MaxValue)
        {
            return value == -1
                ? BadDate("Non-numeric year component", s)
                : BadDate("Year is outside the range that Saxon can handle", s, "FODT0001");
        }
        var year = (int)value * era;
        if (part.Length < 4)
        {
            return BadDate("Year is less than four digits", s);
        }
        if (part.Length > 4 && part[0] == '0')
        {
            return BadDate("When year exceeds 4 digits, leading zeroes are not allowed", s);
        }
        if (year == 0 && !rules.AllowYearZero)
        {
            return BadDate("Year zero is not allowed under XSD 1.0", s);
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
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        if (tok.NextToken() != "T")
        {
            return BadDate("Wrong delimiter after day, expected 'T'", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadDate("Hours must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadDate("Non-numeric hours component", s);
        }
        var hours = (int)value;
        if (hours > 24)
        {
            return BadDate("Hours is out of range", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        if (tok.NextToken() != ":")
        {
            return BadDate("Wrong delimiter after hours, expected ':'", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadDate("Minutes must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadDate("Non-numeric minutes component", s);
        }
        var minutes = (int)value;
        if (minutes > 59)
        {
            return BadDate("Minutes is out of range", s);
        }
        if (hours == 24 && minutes != 0)
        {
            return BadDate("If hours is 24, minutes must be 00", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        if (tok.NextToken() != ":")
        {
            return BadDate("Wrong delimiter after minutes", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadDate("Too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadDate("Seconds must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadDate("Non-numeric seconds component", s);
        }
        var wholeSeconds = (int)value;
        var seconds = BigDecimal.ValueOf(wholeSeconds);
        if (wholeSeconds > 59)
        {
            return BadDate("Seconds is out of range", s);
        }
        if (hours == 24 && wholeSeconds != 0)
        {
            return BadDate("If hours is 24, seconds must be 00", s);
        }
        var tz = NoTimezone;
        var tzHours = 0;
        var negativeTz = false;
        var state = 0;
        while (tok.HasMoreTokens)
        {
            if (state == 9)
            {
                return BadDate("Characters after the end", s);
            }
            var delim = tok.NextToken();
            if (delim == ".")
            {
                if (state != 0)
                {
                    return BadDate("Decimal separator occurs twice", s);
                }
                if (!tok.HasMoreTokens)
                {
                    return BadDate("Decimal point must be followed by digits", s);
                }
                part = tok.NextToken();
                if (!JavaStringTokenizer.IsDigits(part))
                {
                    return BadDate("Non-numeric fractional seconds component", s);
                }
                var fractionalSeconds = BigDecimal.Parse("0." + part).StripTrailingZeros();
                if (hours == 24 && fractionalSeconds.Signum != 0)
                {
                    return BadDate("If hours is 24, fractional seconds must be 0", s);
                }
                seconds = seconds.Add(fractionalSeconds);
                state = 1;
            }
            else if (delim == "Z")
            {
                if (state > 1)
                {
                    return BadDate("Z cannot occur here", s);
                }
                tz = 0;
                state = 9;
            }
            else if (delim == "+" || delim == "-")
            {
                if (state > 1)
                {
                    return BadDate(delim + " cannot occur here", s);
                }
                state = 2;
                if (!tok.HasMoreTokens)
                {
                    return BadDate("Missing timezone", s);
                }
                part = tok.NextToken();
                if (part.Length != 2)
                {
                    return BadDate("Timezone hour must be two digits", s);
                }
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadDate("Non-numeric timezone hour component", s);
                }
                if (value > 14)
                {
                    return BadDate("Timezone is out of range (-14:00 to +14:00)", s);
                }
                tzHours = (int)value;
                if (delim == "-")
                {
                    negativeTz = true;
                }
            }
            else if (delim == ":")
            {
                if (state != 2)
                {
                    return BadDate("Misplaced ':'", s);
                }
                state = 9;
                part = tok.NextToken();
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadDate("Non-numeric timezone minute component", s);
                }
                if (part.Length != 2)
                {
                    return BadDate("Timezone minute must be two digits", s);
                }
                if (value > 59)
                {
                    return BadDate("Timezone minute is out of range", s);
                }
                tz = (tzHours * 60) + (int)value;
                if (tz > 14 * 60)
                {
                    return BadDate("Timezone is out of range (-14:00 to +14:00)", s);
                }
                if (negativeTz)
                {
                    tz = -tz;
                }
            }
            else
            {
                return BadDate("Timezone format is incorrect", s);
            }
        }
        if (state == 2 || state == 3)
        {
            return BadDate("Timezone incomplete", s);
        }
        if (!GDateValue.IsValidDate(year, month, day))
        {
            return BadDate("Non-existent date", s);
        }
        if (hours == 24)
        {
            var t = DateValue.Tomorrow(year, month, day);
            year = t.Year;
            month = t.Month;
            day = t.Day;
            hours = 0;
        }
        return new DateTimeValue(year, month, day, hours, minutes, seconds, tz);
    }

    /// <summary>A dateTime from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeDateTimeValue(int year, int month, int day, int hour, int minute, BigDecimal seconds, int tzMinutes)
    {
        if (seconds is null)
        {
            throw new ArgumentNullException(nameof(seconds));
        }
        if (!GDateValue.IsValidDate(year, month, day))
        {
            return new ValidationFailure("Invalid date " + year + "-" + month + "-" + day);
        }
        if (!TimeValue.IsValidTime(hour, minute, seconds))
        {
            return new ValidationFailure("Invalid time " + hour + ":" + minute + ":" + seconds);
        }
        if (!GDateValue.IsValidTimezone(tzMinutes))
        {
            return new ValidationFailure("Invalid time zone " + tzMinutes, "FODT0003");
        }
        return new DateTimeValue(year, month, day, hour, minute, seconds, tzMinutes);
    }

    /// <summary>A dateTime without a timezone from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeDateTimeValue(int year, int month, int day, int hour, int minute, BigDecimal seconds) =>
        MakeDateTimeValue(year, month, day, hour, minute, seconds, NoTimezone);

    /// <summary>A dateTime from its lexical form.</summary>
    /// <exception cref="FormatException">The string isn't a valid dateTime. (Java throws <c>DateTimeParseException</c>.)</exception>
    public static DateTimeValue Parse(UnicodeString s)
    {
        var result = MakeDateTimeValue(s, ConversionRules.Default);
        if (result is ValidationFailure vf)
        {
            throw new FormatException(vf.Message);
        }
        return (DateTimeValue)result;
    }

    private static ValidationFailure BadDate(string msg, UnicodeString value) => BadDate(msg, value, "FORG0001");

    private static ValidationFailure BadDate(string msg, UnicodeString value, string errorCode) =>
        new("Invalid dateTime value " + Err.Wrap(value, Err.Value) + " (" + msg + ")", errorCode);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.DateTime;

    /// <summary>The year as written; 0 is 1 BCE.</summary>
    public int Year => _year;

    /// <summary>The month, 1 to 12.</summary>
    public int Month => _month;

    /// <summary>The day of the month, 1 to 31.</summary>
    public int Day => _day;

    /// <summary>The hour, 0 to 23.</summary>
    public int Hour => _hour;

    /// <summary>The minute, 0 to 59.</summary>
    public int Minute => _minute;

    /// <summary>The seconds, with any fraction, under 60.</summary>
    public BigDecimal Second => _seconds;

    /// <summary>The value itself.</summary>
    public override DateTimeValue ToDateTime() => this;

    /// <summary>
    /// The same instant in UTC. A value without a timezone is first given the implicit timezone.
    /// </summary>
    /// <exception cref="NoDynamicContextException">The value has no timezone and the implicit timezone isn't known.</exception>
    public DateTimeValue AdjustToUtc(int implicitTimezone)
    {
        if (HasTimezone)
        {
            return AdjustTimezone(0);
        }
        if (implicitTimezone == MissingTimezone || implicitTimezone == NoTimezone)
        {
            throw new NoDynamicContextException("DateTime operation needs access to implicit timezone");
        }
        return new DateTimeValue(_year, _month, _day, _hour, _minute, _seconds, implicitTimezone).AdjustTimezone(0);
    }

    /// <summary>
    /// The seconds since the start of the Julian day number epoch (ignoring the timezone), as
    /// used for arithmetic.
    /// </summary>
    public BigDecimal ToJulianInstant()
    {
        var julianDay = DateValue.GetJulianDayNumber(_year, _month, _day);
        var julianSecond = julianDay * 24L * 60L * 60L;
        julianSecond += ((_hour * 60L) + _minute) * 60L;
        return BigDecimal.ValueOf(julianSecond).Add(_seconds);
    }

    /// <summary>The dateTime from a Julian instant (see <see cref="ToJulianInstant"/>) and a timezone.</summary>
    /// <exception cref="XPathException">The instant is out of range (FODT0001).</exception>
    public static DateTimeValue FromJulianInstant(BigDecimal instant, int tzMinutes)
    {
        if (instant is null)
        {
            throw new ArgumentNullException(nameof(instant));
        }
        var julianSecond = instant.ToBigInteger();
        if (BigInteger.Abs(julianSecond) > new BigInteger((long)int.MaxValue * 24 * 60 * 60))
        {
            throw new XPathException("xs:dateTime value out of range", "FODT0001");
        }
        var nanoseconds = instant.Subtract(new BigDecimal(julianSecond)).Multiply(BigDecimalValue.OneBillion);
        var js = (long)julianSecond;
        var jd = js / (24L * 60L * 60L);
        var date = DateValue.DateFromJulianDayNumber((int)jd);
        js %= 24L * 60L * 60L;
        var hour = unchecked((sbyte)(js / (60L * 60L)));
        js %= 60L * 60L;
        var minute = unchecked((sbyte)(js / 60L));
        js %= 60L;
        return new DateTimeValue(date.Year, date.Month, date.Day, hour, minute,
                                 MakeSeconds((int)js, (int)nanoseconds.ToLong()), tzMinutes, BuiltInAtomicType.DateTime);
    }

    /// <summary>
    /// A seed for random numbers: the milliseconds since the start of 1970 in UTC, taking a value
    /// without a timezone as UTC.
    /// </summary>
    /// <remarks>
    /// The Java uses <c>GregorianCalendar.getTimeInMillis()</c>, which agrees for years after 0;
    /// the port counts years 0 and before by XSD 1.1's numbering.
    /// </remarks>
    public long RandomSeed()
    {
        var utc = HasTimezone ? AdjustTimezone(0) : new DateTimeValue(_year, _month, _day, _hour, _minute, _seconds, 0);
        var seconds = utc.ToJulianInstant().Subtract(Epoch.ToJulianInstant());
        return seconds.Multiply(BigDecimal.ValueOf(1000)).SetScale(0, RoundingMode.Floor).ToLong();
    }

    /// <summary>
    /// The value as a <see cref="DateTimeOffset"/>, taking a value without a timezone as UTC.
    /// Fractions of a second beyond 100 nanoseconds are truncated (Java <c>toZonedDateTime</c>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The year is outside 1 to 9999.</exception>
    public DateTimeOffset ToDateTimeOffset()
    {
        var dt = HasTimezone ? this : AdjustToUtc(0);
        var split = SplitSeconds(dt._seconds);
        return new DateTimeOffset(dt._year, dt._month, dt._day, dt._hour, dt._minute, split[0],
                                  TimeSpan.FromMinutes(dt.TimezoneInMinutes)).AddTicks(split[1] / 100);
    }

    /// <summary>
    /// The date and time as written, as a <see cref="DateTime"/> of
    /// <see cref="DateTimeKind.Unspecified"/> kind. Fractions of a second beyond 100 nanoseconds
    /// are truncated.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The year is outside 1 to 9999.</exception>
    public DateTime ToSystemDateTime(DateTimeKind kind)
    {
        var split = SplitSeconds(_seconds);
        return new DateTime(_year, _month, _day, _hour, _minute, split[0], kind).AddTicks(split[1] / 100);
    }

    /// <summary>The lexical form, such as <c>2026-12-05T18:30:00.5Z</c>.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(32);
            tb = AppendYear(tb, _year).Append('-');
            tb = AppendTwoDigits(tb, _month).Append('-');
            tb = AppendTwoDigits(tb, _day).Append('T');
            tb = AppendTwoDigits(tb, _hour).Append(':');
            tb = AppendTwoDigits(tb, _minute).Append(':');
            tb = FormatSeconds(_seconds, tb);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>The date part, with the same timezone.</summary>
    public DateValue ToDateValue() => new(_year, _month, _day, TimezoneInMinutes);

    /// <summary>The time part, with the same timezone.</summary>
    public TimeValue ToTimeValue() => new(_hour, _minute, _seconds, TimezoneInMinutes, BuiltInAtomicType.Time);

    /// <summary>The canonical form: in UTC if the value has a timezone.</summary>
    public override UnicodeString CanonicalLexicalRepresentation =>
        HasTimezone && TimezoneInMinutes != 0 ? AdjustTimezone(0).UnicodeStringValue : UnicodeStringValue;

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        new DateTimeValue(_year, _month, _day, _hour, _minute, _seconds, TimezoneInMinutes, metadata);

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz) => AdjustTimezone(tz);

    /// <summary>
    /// The same instant in another timezone, in minutes. A value without a timezone just takes
    /// the new one; <see cref="CalendarValue.NoTimezone"/> removes it.
    /// </summary>
    public new DateTimeValue AdjustTimezone(int timezone)
    {
        if (!HasTimezone || timezone == NoTimezone)
        {
            return new DateTimeValue(_year, _month, _day, _hour, _minute, _seconds, timezone);
        }
        var oldtz = TimezoneInMinutes;
        if (oldtz == timezone)
        {
            return this;
        }
        var tz = timezone - oldtz;
        var h = _hour;
        var mi = _minute;
        mi += tz;
        if (mi < 0 || mi > 59)
        {
            h += (int)Math.Floor(mi / 60.0);
            mi = (mi + (60 * 24)) % 60;
        }
        if (h >= 0 && h < 24)
        {
            return new DateTimeValue(_year, _month, _day, h, mi, _seconds, timezone);
        }
        var dt = this;
        while (h < 0)
        {
            h += 24;
            var t = DateValue.Yesterday(dt.Year, dt.Month, dt.Day);
            dt = new DateTimeValue(t.Year, t.Month, t.Day, h, mi, _seconds, timezone, BuiltInAtomicType.DateTime);
        }
        if (h > 23)
        {
            h -= 24;
            var t = DateValue.Tomorrow(_year, _month, _day);
            dt = new DateTimeValue(t.Year, t.Month, t.Day, h, mi, _seconds, timezone, BuiltInAtomicType.DateTime);
        }
        return dt;
    }

    /// <inheritdoc/>
    protected override CalendarValue AddCore(DurationValue duration) => Add(duration);

    /// <summary>
    /// Adds a dayTimeDuration or a yearMonthDuration. Adding months keeps the day, moved back to
    /// the end of the month if needed (2026-01-31 plus P1M is 2026-02-28).
    /// </summary>
    /// <exception cref="XPathException">The duration is a plain xs:duration (XPTY0004), or the result is out of range.</exception>
    public new DateTimeValue Add(DurationValue duration)
    {
        if (duration is DayTimeDurationValue)
        {
            var julian = ToJulianInstant().Add(duration.TotalSeconds);
            return FromJulianInstant(julian, TimezoneInMinutes);
        }
        else if (duration is YearMonthDurationValue ym)
        {
            var months = ym.LengthInMonths;
            var m = _month - 1 + months;
            var y = _year + (m / 12);
            m %= 12;
            if (m < 0)
            {
                m += 12;
                y -= 1;
            }
            m++;
            var d = _day;
            while (!GDateValue.IsValidDate(y, m, d))
            {
                d -= 1;
            }
            return new DateTimeValue(y, m, d, _hour, _minute, _seconds, TimezoneInMinutes, BuiltInAtomicType.DateTime);
        }
        throw new XPathException("DateTime arithmetic is not supported on xs:duration, only on its subtypes")
            .WithErrorCode("XPTY0004").AsTypeError();
    }

    /// <inheritdoc/>
    /// <exception cref="XPathException">The other value isn't a dateTime (XPTY0004).</exception>
    public override DayTimeDurationValue Subtract(CalendarValue other, int implicitTimezone)
    {
        if (other is not DateTimeValue)
        {
            throw new XPathException("First operand of '-' is a dateTime, but the second is not")
                .WithErrorCode("XPTY0004").AsTypeError();
        }
        return base.Subtract(other, implicitTimezone);
    }

    /// <summary>The seconds since the start of 1970 in UTC.</summary>
    /// <exception cref="NoDynamicContextException">The value has no timezone (it is taken as UTC only if it has one).</exception>
    public BigDecimal SecondsSinceEpoch() =>
        AdjustToUtc(0).ToJulianInstant().Subtract(Epoch.ToJulianInstant());

    /// <summary>A component: year, month, day, hours, minutes, seconds or the timezone (null if none).</summary>
    public override AtomicValue? GetComponent(AccessorComponent component) => component switch
    {
        AccessorComponent.Year => Int64Value.MakeIntegerValue(_year),
        AccessorComponent.Month => Int64Value.MakeIntegerValue(_month),
        AccessorComponent.Day => Int64Value.MakeIntegerValue(_day),
        AccessorComponent.Hours => Int64Value.MakeIntegerValue(_hour),
        AccessorComponent.Minutes => Int64Value.MakeIntegerValue(_minute),
        AccessorComponent.Seconds => new BigDecimalValue(_seconds),
        AccessorComponent.WholeSeconds => Int64Value.MakeIntegerValue(SplitSeconds(_seconds)[0]),
        AccessorComponent.Timezone => HasTimezone ? DayTimeDurationValue.FromMilliseconds(60000L * TimezoneInMinutes) : null,
        _ => throw new ArgumentException("Unknown component for dateTime: " + component, nameof(component)),
    };

    /// <summary>
    /// Compares with another dateTime, using the implicit timezone for a value without one if
    /// the timezones differ.
    /// </summary>
    /// <exception cref="InvalidCastException">The other value isn't a dateTime.</exception>
    /// <exception cref="NoDynamicContextException">The implicit timezone is needed but not known.</exception>
    public override int CompareTo(CalendarValue other, int implicitTimezone)
    {
        if (other is not DateTimeValue v2)
        {
            throw new InvalidCastException("DateTime values are not comparable to " + other?.GetType());
        }
        if (TimezoneInMinutes == v2.TimezoneInMinutes)
        {
            if (_year != v2._year)
            {
                return Math.Sign(unchecked(_year - v2._year));
            }
            if (_month != v2._month)
            {
                return Math.Sign(_month - v2._month);
            }
            if (_day != v2._day)
            {
                return Math.Sign(_day - v2._day);
            }
            if (_hour != v2._hour)
            {
                return Math.Sign(_hour - v2._hour);
            }
            if (_minute != v2._minute)
            {
                return Math.Sign(_minute - v2._minute);
            }
            if (!_seconds.Equals(v2._seconds))
            {
                return _seconds.Subtract(v2._seconds).Signum;
            }
            return 0;
        }
        return AdjustToUtc(implicitTimezone).CompareTo(v2.AdjustToUtc(implicitTimezone), implicitTimezone);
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

    /// <summary>Compares with another dateTime when no implicit timezone is needed.</summary>
    /// <exception cref="InvalidCastException">
    /// The other value isn't a dateTime, or one has a timezone and the other hasn't.
    /// </exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is DateTimeValue v2)
        {
            try
            {
                return CompareTo(v2, MissingTimezone);
            }
            catch (Exception err) when (err is NoDynamicContextException or XPathException)
            {
                throw new InvalidCastException("DateTime comparison requires access to implicit timezone");
            }
        }
        throw new InvalidCastException("Cannot compare xs:dateTime with " + other);
    }

    /// <summary>A key that orders dateTimes by XML Schema's rules (a partial order).</summary>
    public DateTimeComparable GetSchemaComparable() => new(this);

    /// <summary>
    /// Stands for a dateTime under XML Schema's ordering, where a value without a timezone has
    /// no order relative to one with a timezone within 14 hours of it.
    /// </summary>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "A partial order: CompareTo can answer SequenceTool.IndeterminateOrdering, which operators can't express.")]
    public class DateTimeComparable : IComparable<DateTimeComparable>
    {
        private readonly DateTimeValue _value;

        /// <summary>A key for the given dateTime.</summary>
        public DateTimeComparable(DateTimeValue value)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Compares by XML Schema's rules: -1, 0 or +1, or
        /// <see cref="SequenceTool.IndeterminateOrdering"/> if there is no defined order.
        /// </summary>
        public int CompareTo(DateTimeComparable? other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            var dt0 = _value;
            var dt1 = other._value;
            if (dt0.HasTimezone)
            {
                if (dt1.HasTimezone)
                {
                    return dt0.AdjustTimezone(0).CompareTo((IXPathComparable)dt1.AdjustTimezone(0));
                }
                var dt1Max = dt1.AdjustTimezone(14 * 60);
                if (dt0.CompareTo((IXPathComparable)dt1Max) < 0)
                {
                    return -1;
                }
                var dt1Min = dt1.AdjustTimezone(-14 * 60);
                if (dt0.CompareTo((IXPathComparable)dt1Min) > 0)
                {
                    return +1;
                }
                return SequenceTool.IndeterminateOrdering;
            }
            if (dt1.HasTimezone)
            {
                var dt0Min = dt0.AdjustTimezone(-14 * 60);
                if (dt0Min.CompareTo((IXPathComparable)dt1) < 0)
                {
                    return -1;
                }
                var dt0Max = dt0.AdjustTimezone(14 * 60);
                if (dt0Max.CompareTo((IXPathComparable)dt1) > 0)
                {
                    return +1;
                }
                return SequenceTool.IndeterminateOrdering;
            }
            return dt0.AdjustTimezone(0).CompareTo((IXPathComparable)dt1.AdjustTimezone(0));
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) =>
            obj is DateTimeComparable o && _value.HasTimezone == o._value.HasTimezone && CompareTo(o) == 0;

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            var dt0 = _value.AdjustTimezone(0);
            return (dt0._year << 20) ^ (dt0._month << 16) ^ (dt0._day << 11)
                   ^ (dt0._hour << 7) ^ (dt0._minute << 2) ^ dt0._seconds.GetHashCode();
        }
    }

    /// <summary>Equal: the same instant.</summary>
    /// <exception cref="InvalidCastException">One value has a timezone and the other hasn't (as in the Java).</exception>
    public override bool Equals(object? obj) => obj is DateTimeValue o && CompareTo((IXPathComparable)o) == 0;

    /// <inheritdoc/>
    public override int GetHashCode() =>
        ComputeHashCode(_year, _month, _day, _hour, _minute, _seconds, TimezoneInMinutes);

    /// <summary>
    /// A hash code for a dateTime given by its parts, the same for equal instants in different
    /// timezones.
    /// </summary>
    public static int ComputeHashCode(int year, int month, int day, int hour, int minute, BigDecimal second, int tzMinutes)
    {
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        var tz = tzMinutes == NoTimezone ? 0 : -tzMinutes;
        var h = hour;
        var mi = minute;
        mi += tz;
        if (mi < 0 || mi > 59)
        {
            h += (int)Math.Floor(mi / 60.0);
            mi = (mi + (60 * 24)) % 60;
        }
        while (h < 0)
        {
            h += 24;
            var t = DateValue.Yesterday(year, month, day);
            year = t.Year;
            month = t.Month;
            day = t.Day;
        }
        while (h > 23)
        {
            h -= 24;
            var t = DateValue.Tomorrow(year, month, day);
            year = t.Year;
            month = t.Month;
            day = t.Day;
        }
        return (year << 4) ^ (month << 28) ^ (day << 23) ^ (h << 18) ^ (mi << 13) ^ second.GetHashCode();
    }
}
#pragma warning restore CA1034
