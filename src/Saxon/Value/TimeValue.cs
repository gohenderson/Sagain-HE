// Ported from net/sf/saxon/value/TimeValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:time value: an hour, minute and decimal seconds, and an optional timezone.</summary>
/// <remarks>Left out: <c>TimeValue(GregorianCalendar, int)</c> and <c>getCalendar()</c>.</remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
#pragma warning disable CA1034 // Nested type keeps Java's structure: TimeValue.TimeComparable.
internal sealed class TimeValue : CalendarValue, IXPathComparable
{
    private readonly int _hour;
    private readonly int _minute;
    private readonly BigDecimal _second;

    /// <summary>A time with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public TimeValue(int hour, int minute, BigDecimal second, int tzMinutes)
        : this(hour, minute, second, tzMinutes, BuiltInAtomicType.Time)
    {
    }

    /// <summary>A value of xs:time or a type derived from it.</summary>
    public TimeValue(int hour, int minute, BigDecimal second, int tzMinutes, IAtomicType typeLabel)
        : base(typeLabel, tzMinutes)
    {
        _hour = hour;
        _minute = minute;
        _second = second ?? throw new ArgumentNullException(nameof(second));
    }

    /// <summary>
    /// A time from its lexical form, such as <c>18:30:00</c> or <c>24:00:00Z</c> (which is
    /// midnight), or a <see cref="ValidationFailure"/>.
    /// </summary>
    public static IConversionResult MakeTimeValue(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var tok = new JavaStringTokenizer(Whitespace.Trim(s).ToString(), "-:.+Z");
        if (!tok.HasMoreTokens)
        {
            return BadTime("too short", s);
        }
        var part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadTime("hour must be two digits", s);
        }
        var value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadTime("Non-numeric hour component", s);
        }
        if (value > 24)
        {
            return BadTime("hour is out of range", s);
        }
        var hour = (int)value;
        if (!tok.HasMoreTokens)
        {
            return BadTime("too short", s);
        }
        if (tok.NextToken() != ":")
        {
            return BadTime("wrong delimiter after hour", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadTime("too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadTime("minute must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadTime("Non-numeric minute component", s);
        }
        if (value > 59)
        {
            return BadTime("minute is out of range", s);
        }
        var minute = (int)value;
        if (hour == 24 && minute != 0)
        {
            return BadTime("If hour is 24, minute must be 00", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadTime("too short", s);
        }
        if (tok.NextToken() != ":")
        {
            return BadTime("wrong delimiter after minute", s);
        }
        if (!tok.HasMoreTokens)
        {
            return BadTime("too short", s);
        }
        part = tok.NextToken();
        if (part.Length != 2)
        {
            return BadTime("second must be two digits", s);
        }
        value = JavaStringTokenizer.SimpleInteger(part);
        if (value < 0)
        {
            return BadTime("Non-numeric second component", s);
        }
        if (value > 59)
        {
            return BadTime("second is out of range", s);
        }
        var second = BigDecimal.ValueOf(value);
        if (hour == 24 && second.Signum != 0)
        {
            return BadTime("If hour is 24, second must be 00", s);
        }
        var tz = NoTimezone;
        var negativeTz = false;
        var state = 0;
        while (tok.HasMoreTokens)
        {
            if (state == 9)
            {
                return BadTime("characters after the end", s);
            }
            var delim = tok.NextToken();
            if (delim == ".")
            {
                if (state != 0)
                {
                    return BadTime("decimal separator occurs twice", s);
                }
                if (!tok.HasMoreTokens)
                {
                    return BadTime("decimal point must be followed by digits", s);
                }
                part = tok.NextToken();
                if (!JavaStringTokenizer.IsDigits(part))
                {
                    return BadTime("Non-numeric fractional seconds component", s);
                }
                var fractionalSeconds = BigDecimal.Parse("0." + part).StripTrailingZeros();
                if (hour == 24 && fractionalSeconds.Signum != 0)
                {
                    return BadTime("If hours is 24, fractional seconds must be 0", s);
                }
                second = second.Add(fractionalSeconds);
                state = 1;
            }
            else if (delim == "Z")
            {
                if (state > 1)
                {
                    return BadTime("Z cannot occur here", s);
                }
                tz = 0;
                state = 9;
            }
            else if (delim == "+" || delim == "-")
            {
                if (state > 1)
                {
                    return BadTime(delim + " cannot occur here", s);
                }
                state = 2;
                if (!tok.HasMoreTokens)
                {
                    return BadTime("missing timezone", s);
                }
                part = tok.NextToken();
                if (part.Length != 2)
                {
                    return BadTime("timezone hour must be two digits", s);
                }
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadTime("Non-numeric timezone hour component", s);
                }
                if (value > 14)
                {
                    return BadTime("timezone hour is out of range", s);
                }
                tz = (int)value * 60;
                if (delim == "-")
                {
                    negativeTz = true;
                }
            }
            else if (delim == ":")
            {
                if (state != 2)
                {
                    return BadTime("colon cannot occur here", s);
                }
                state = 9;
                part = tok.NextToken();
                value = JavaStringTokenizer.SimpleInteger(part);
                if (value < 0)
                {
                    return BadTime("Non-numeric timezone minute component", s);
                }
                if (part.Length != 2)
                {
                    return BadTime("timezone minute must be two digits", s);
                }
                if (value > 59)
                {
                    return BadTime("timezone minute is out of range", s);
                }
                tz += (int)value;
                if (negativeTz)
                {
                    tz = -tz;
                }
            }
            else
            {
                return BadTime("timezone format is incorrect", s);
            }
        }
        if (state == 2)
        {
            return BadTime("timezone incomplete", s);
        }
        if (hour == 24)
        {
            hour = 0;
        }
        return new TimeValue(hour, minute, second, tz, BuiltInAtomicType.Time);
    }

    /// <summary>A time from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeTimeValue(int hour, int minute, BigDecimal seconds, int timezoneInMinutes)
    {
        if (IsValidTime(hour, minute, seconds))
        {
            return new TimeValue(hour, minute, seconds, timezoneInMinutes, BuiltInAtomicType.Time);
        }
        return new ValidationFailure("Invalid time " + hour + ":" + minute + ":" + seconds);
    }

    /// <summary>Whether hours (0 to 23), minutes (0 to 59) and seconds (at least 0, under 60) are in range.</summary>
    public static bool IsValidTime(int hours, int minutes, BigDecimal seconds)
    {
        if (seconds is null)
        {
            throw new ArgumentNullException(nameof(seconds));
        }
        return hours >= 0 && hours < 24
            && minutes >= 0 && minutes <= 59
            && seconds.Signum >= 0 && seconds.CompareTo(Sixty) < 0;
    }

    private static ValidationFailure BadTime(string msg, UnicodeString value) =>
        new("Invalid time " + Err.Wrap(value, Err.Value) + " (" + msg + ")", "FORG0001");

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Time;

    /// <summary>The hour, 0 to 23.</summary>
    public int Hour => _hour;

    /// <summary>The minute, 0 to 59.</summary>
    public int Minute => _minute;

    /// <summary>The seconds, with any fraction, under 60.</summary>
    public BigDecimal Second => _second;

    /// <summary>The lexical form, such as <c>18:30:00.5+01:00</c>.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = AppendTwoDigits(tb, _hour).Append(':');
            tb = AppendTwoDigits(tb, _minute).Append(':');
            tb = DateTimeValue.FormatSeconds(_second, tb);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>The canonical form: in UTC if the value has a timezone.</summary>
    public override UnicodeString CanonicalLexicalRepresentation =>
        HasTimezone && TimezoneInMinutes != 0 ? AdjustTimezone(0).UnicodeStringValue : UnicodeStringValue;

    /// <summary>The time on 1972-12-31.</summary>
    public override DateTimeValue ToDateTime() =>
        new(1972, 12, 31, _hour, _minute, _second, TimezoneInMinutes);

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        new TimeValue(_hour, _minute, _second, TimezoneInMinutes, (metadata ?? throw new ArgumentNullException(nameof(metadata))).Type);

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz) => AdjustTimezone(tz);

    /// <summary>The same time of day in another timezone (wrapping round midnight).</summary>
    public new TimeValue AdjustTimezone(int timezone)
    {
        var dt = ToDateTime().AdjustTimezone(timezone);
        return new TimeValue(dt.Hour, dt.Minute, dt.Second, dt.TimezoneInMinutes, BuiltInAtomicType.Time);
    }

    /// <summary>The hours, minutes, seconds or timezone (null if none); null for the date parts.</summary>
    public override AtomicValue? GetComponent(AccessorComponent component) => component switch
    {
        AccessorComponent.Hours => Int64Value.MakeIntegerValue(_hour),
        AccessorComponent.Minutes => Int64Value.MakeIntegerValue(_minute),
        AccessorComponent.Seconds => new BigDecimalValue(_second),
        AccessorComponent.WholeSeconds => Int64Value.MakeIntegerValue(SplitSecond(_second)[0]),
        AccessorComponent.Timezone => HasTimezone ? DayTimeDurationValue.FromMilliseconds(60000L * TimezoneInMinutes) : null,
        AccessorComponent.Year or AccessorComponent.Month or AccessorComponent.Day => null,
        _ => throw new ArgumentException("Unknown component for time: " + component, nameof(component)),
    };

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

    /// <summary>Compares with another time when no implicit timezone is needed.</summary>
    /// <exception cref="InvalidCastException">
    /// The other value isn't a time, or one has a timezone and the other hasn't.
    /// </exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is TimeValue otherTime)
        {
            if (TimezoneInMinutes == otherTime.TimezoneInMinutes)
            {
                if (_hour != otherTime._hour)
                {
                    return Math.Sign(_hour - otherTime._hour);
                }
                else if (_minute != otherTime._minute)
                {
                    return Math.Sign(_minute - otherTime._minute);
                }
                else if (!_second.Equals(otherTime._second))
                {
                    return _second.Subtract(otherTime._second).Signum;
                }
                return 0;
            }
            return ToDateTime().CompareTo((IXPathComparable)otherTime.ToDateTime());
        }
        throw new InvalidCastException("Cannot compare xs:time to " + other);
    }

    /// <summary>
    /// Compares with another time, using the implicit timezone for a value without one if the
    /// timezones differ.
    /// </summary>
    /// <exception cref="InvalidCastException">The other value isn't a time.</exception>
    /// <exception cref="NoDynamicContextException">The implicit timezone is needed but not known.</exception>
    public override int CompareTo(CalendarValue other, int implicitTimezone)
    {
        if (other is not TimeValue otherTime)
        {
            throw new InvalidCastException("Time values are not comparable to " + other?.GetType());
        }
        if (TimezoneInMinutes == otherTime.TimezoneInMinutes)
        {
            return CompareTo((IXPathComparable)otherTime);
        }
        return ToDateTime().CompareTo(otherTime.ToDateTime(), implicitTimezone);
    }

    /// <summary>A key that orders times by XML Schema's rules (a partial order).</summary>
    public TimeComparable GetSchemaComparable() => new(this);

    /// <summary>Stands for a time under XML Schema's ordering (a partial order).</summary>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "A partial order: CompareTo can answer SequenceTool.IndeterminateOrdering, which operators can't express.")]
    public class TimeComparable : IComparable<TimeComparable>
    {
        private readonly TimeValue _value;

        /// <summary>A key for the given time.</summary>
        public TimeComparable(TimeValue value)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>The time.</summary>
        public TimeValue AsTimeValue() => _value;

        /// <summary>Compares the two times as dateTimes on the same day, by XML Schema's rules.</summary>
        public int CompareTo(TimeComparable? other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            var dt0 = _value.ToDateTime();
            var dt1 = other._value.ToDateTime();
            return dt0.GetSchemaComparable().CompareTo(dt1.GetSchemaComparable());
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is TimeComparable t && CompareTo(t) == 0;

        /// <inheritdoc/>
        public override int GetHashCode() => _value.ToDateTime().GetSchemaComparable().GetHashCode();
    }

    /// <summary>Equal: the same time of day.</summary>
    /// <exception cref="InvalidCastException">One value has a timezone and the other hasn't (as in the Java).</exception>
    public override bool Equals(object? obj) => obj is TimeValue t && CompareTo((IXPathComparable)t) == 0;

    /// <inheritdoc/>
    public override int GetHashCode() =>
        DateTimeValue.ComputeHashCode(1951, 10, 11, _hour, _minute, _second, TimezoneInMinutes);

    /// <inheritdoc/>
    protected override CalendarValue AddCore(DurationValue duration) => Add(duration);

    /// <summary>Adds a dayTimeDuration, wrapping round midnight.</summary>
    /// <exception cref="XPathException">The duration isn't a dayTimeDuration (XPTY0004).</exception>
    public new TimeValue Add(DurationValue duration)
    {
        if (duration is DayTimeDurationValue)
        {
            var dt = ToDateTime().Add(duration);
            return new TimeValue(dt.Hour, dt.Minute, dt.Second, TimezoneInMinutes, BuiltInAtomicType.Time);
        }
        throw new XPathException("Time+Duration arithmetic is supported only for xs:dayTimeDuration", "XPTY0004")
            .AsTypeError();
    }

    /// <inheritdoc/>
    /// <exception cref="XPathException">The other value isn't a time (a type error).</exception>
    public override DayTimeDurationValue Subtract(CalendarValue other, int implicitTimezone)
    {
        if (other is not TimeValue)
        {
            throw new XPathException("First operand of '-' is a time, but the second is not").AsTypeError();
        }
        return base.Subtract(other, implicitTimezone);
    }

    /// <summary>Decimal seconds as whole seconds and nanoseconds (truncated).</summary>
    public static int[] SplitSecond(BigDecimal second)
    {
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        return new[] { (int)second.ToLong(), NanosecondFromSecond(second) };
    }

    /// <summary>The nanoseconds of the fraction of a second (truncated).</summary>
    public static int NanosecondFromSecond(BigDecimal second)
    {
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        var fractionalSecond = second.Remainder(BigDecimal.One);
        return (int)fractionalSecond.Multiply(BigDecimal.ValueOf(1_000_000_000)).ToLong();
    }
}
#pragma warning restore CA1034
