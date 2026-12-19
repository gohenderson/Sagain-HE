// Ported from net/sf/saxon/value/CalendarValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// A date, time or dateTime value, or one of the g* types: anything with a calendar and an
/// optional timezone.
/// </summary>
/// <remarks>
/// <para>The timezone is held in minutes, or <see cref="NoTimezone"/> if there is none.</para>
/// <para><c>subtract</c> takes the implicit timezone (or <see cref="MissingTimezone"/>) where
/// the Java takes an <c>XPathContext</c>, from which it reads only the implicit timezone.</para>
/// <para>Left out: <c>getCalendar()</c> and <c>getXMLGregorianCalendar()</c>, which give Java's
/// <c>GregorianCalendar</c> and <c>javax.xml.datatype.XMLGregorianCalendar</c>; .NET has neither.
/// <see cref="DateTimeValue"/> converts to and from <see cref="DateTimeOffset"/> and
/// <see cref="DateTime"/> instead.</para>
/// </remarks>
internal abstract class CalendarValue : AtomicValue, IAtomicMatchKey
{
    /// <summary>The timezone of a value that has none. (Java <c>NO_TIMEZONE</c>.)</summary>
    public const int NoTimezone = int.MinValue;

    /// <summary>
    /// The implicit timezone when it isn't known, such as at compile time. (Java
    /// <c>MISSING_TIMEZONE</c>.)
    /// </summary>
    public const int MissingTimezone = int.MaxValue;

    /// <summary>Sixty, as a decimal.</summary>
    public static readonly BigDecimal Sixty = BigDecimal.ValueOf(60);

    private readonly int _tzMinutes;

    /// <summary>A value of the given type with no timezone.</summary>
    protected CalendarValue(IAtomicType typeLabel)
        : base(typeLabel)
    {
        _tzMinutes = NoTimezone;
    }

    /// <summary>A value of the given type with a timezone in minutes, or <see cref="NoTimezone"/>.</summary>
    protected CalendarValue(IAtomicMetadata typeLabel, int tzMinutes)
        : base(typeLabel)
    {
        _tzMinutes = tzMinutes;
    }

    /// <summary>
    /// A date, time, dateTime or g* value from a string, trying each type in turn: dateTime,
    /// date, time, gYear, gYearMonth, gMonth, gMonthDay, gDay. If none fits, the failure is the
    /// dateTime one.
    /// </summary>
    public static IConversionResult MakeCalendarValue(UnicodeString s, ConversionRules rules)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        var cr = DateTimeValue.MakeDateTimeValue(s, rules);
        var firstError = cr;
        if (cr is ValidationFailure)
        {
            cr = DateValue.TryParseDate(s.ToString(), rules.AllowYearZero);
        }
        if (cr is ValidationFailure)
        {
            cr = TimeValue.MakeTimeValue(s);
        }
        if (cr is ValidationFailure)
        {
            cr = GYearValue.MakeGYearValue(s, rules);
        }
        if (cr is ValidationFailure)
        {
            cr = GYearMonthValue.MakeGYearMonthValue(s, rules);
        }
        if (cr is ValidationFailure)
        {
            cr = GMonthValue.MakeGMonthValue(s);
        }
        if (cr is ValidationFailure)
        {
            cr = GMonthDayValue.MakeGMonthDayValue(s);
        }
        if (cr is ValidationFailure)
        {
            cr = GDayValue.MakeGDayValue(s);
        }
        return cr is ValidationFailure ? firstError : cr;
    }

    /// <summary>Whether the value has a timezone.</summary>
    public bool HasTimezone => _tzMinutes != NoTimezone;

    /// <summary>The timezone in minutes from UTC, or <see cref="NoTimezone"/>.</summary>
    public int TimezoneInMinutes => _tzMinutes;

    /// <summary>
    /// The value as a dateTime: for a date, midnight at its start; for a time, that time on
    /// 1972-12-31; for a g* type, midnight at the start of the first day it covers.
    /// </summary>
    public abstract DateTimeValue ToDateTime();

    /// <summary>Adds a duration.</summary>
    /// <remarks>
    /// xs:date, xs:time and xs:dateTime hide this with a method that returns their own type (the
    /// Java uses covariant returns, which .NET Framework doesn't have).
    /// </remarks>
    /// <exception cref="XPathException">The type can't take that kind of duration (XPTY0004), or the result is out of range.</exception>
    public CalendarValue Add(DurationValue duration) => AddCore(duration);

    /// <summary>Adds a duration: the implementation of <see cref="Add"/> (Java <c>add</c>, which its overrides narrow).</summary>
    protected abstract CalendarValue AddCore(DurationValue duration);

    /// <summary>
    /// The time from <paramref name="other"/> to this value. If the two have different
    /// timezones, values without one take the implicit timezone.
    /// </summary>
    /// <param name="other">The value to subtract, of the same type.</param>
    /// <param name="implicitTimezone">
    /// The implicit timezone in minutes, or <see cref="MissingTimezone"/> if it isn't known.
    /// (The Java takes the <c>XPathContext</c>, for its implicit timezone.)
    /// </param>
    /// <exception cref="NoDynamicContextException">The implicit timezone is needed but not known.</exception>
    /// <exception cref="XPathException">The other value is of another type (XPTY0004), or the result is out of range.</exception>
    public virtual DayTimeDurationValue Subtract(CalendarValue other, int implicitTimezone)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var dt1 = ToDateTime();
        var dt2 = other.ToDateTime();
        if (dt1.TimezoneInMinutes != dt2.TimezoneInMinutes)
        {
            if (implicitTimezone == MissingTimezone)
            {
                throw new NoDynamicContextException("Implicit timezone required");
            }
            dt1 = dt1.AdjustToUtc(implicitTimezone);
            dt2 = dt2.AdjustToUtc(implicitTimezone);
        }
        var difference = dt1.ToJulianInstant().Subtract(dt2.ToJulianInstant());
        return new DayTimeDurationValue(difference, BuiltInAtomicType.DayTimeDuration);
    }

    /// <summary>The same value without its timezone (the date and time as written stay the same).</summary>
    public CalendarValue RemoveTimezone() => AdjustTimezone(NoTimezone);

    /// <summary>
    /// The same instant in another timezone, in minutes. A value without a timezone just takes
    /// the new one; <see cref="NoTimezone"/> removes it.
    /// </summary>
    /// <remarks>
    /// xs:date, xs:time and xs:dateTime hide this with a method that returns their own type (the
    /// Java uses covariant returns, which .NET Framework doesn't have).
    /// </remarks>
    public CalendarValue AdjustTimezone(int tz) => AdjustTimezoneCore(tz);

    /// <summary>Moves to another timezone: the implementation of <see cref="AdjustTimezone(int)"/> (Java <c>adjustTimezone</c>, which its overrides narrow).</summary>
    protected abstract CalendarValue AdjustTimezoneCore(int tz);

    /// <summary>The same instant in a timezone given as a duration.</summary>
    /// <exception cref="XPathException">
    /// The duration isn't a whole number of minutes, or is outside -14:00 to +14:00 (FODT0003).
    /// </exception>
    public CalendarValue AdjustTimezone(DayTimeDurationValue tz)
    {
        if (tz is null)
        {
            throw new ArgumentNullException(nameof(tz));
        }
        var (minutes, remainder) = tz.TotalSeconds.DivideAndRemainder(Sixty);
        if (remainder.Signum != 0)
        {
            throw new XPathException("Timezone is not an integral number of minutes", "FODT0003");
        }
        long tzMinutes;
        try
        {
            tzMinutes = minutes.ToLongExact();
        }
        catch (ArithmeticException)
        {
            tzMinutes = int.MaxValue;
        }
        if (JavaNumbers.Abs(tzMinutes) > 14 * 60)
        {
            throw new XPathException("Timezone out of range (-14:00 to +14:00)", "FODT0003");
        }
        return AdjustTimezone((int)tzMinutes);
    }

    /// <summary>
    /// The value itself if it has a timezone; otherwise the value in the implicit timezone.
    /// </summary>
    /// <exception cref="NoDynamicContextException">The value has no timezone and the implicit timezone isn't known.</exception>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion)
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

    /// <summary>
    /// A key for maps: values with timezones are the same key if they are the same instant
    /// with the same timezone, and values without are the same key if identical.
    /// </summary>
    public override IAtomicMatchKey? AsMapKey(int specVersion) => new CalendarValueMapKey(this);

    /// <summary>
    /// Compares with another value of the same type, using the implicit timezone for a value
    /// without one if the timezones differ.
    /// </summary>
    /// <exception cref="InvalidCastException">The values are of different types.</exception>
    /// <exception cref="NoDynamicContextException">The implicit timezone is needed but not known.</exception>
    public abstract int CompareTo(CalendarValue other, int implicitTimezone);

    /// <summary>Identical: equal by XML Schema's rules, and with the same timezone.</summary>
    public override bool IsIdentical(AtomicValue v) =>
        base.IsIdentical(v) && _tzMinutes == ((CalendarValue)v)._tzMinutes;

    /// <inheritdoc/>
    public override int IdentityHashCode() => GetHashCode() ^ _tzMinutes;

    /// <summary>Appends the timezone, if there is one, as <c>Z</c> or <c>±hh:mm</c>.</summary>
    public TwineBuilder AppendTimezone(TwineBuilder tb) =>
        HasTimezone ? AppendTimezone(TimezoneInMinutes, tb) : tb;

    /// <summary>Appends a timezone in minutes as <c>Z</c> or <c>±hh:mm</c>.</summary>
    public static TwineBuilder AppendTimezone(int tz, TwineBuilder tb)
    {
        if (tb is null)
        {
            throw new ArgumentNullException(nameof(tb));
        }
        if (tz == 0)
        {
            return tb.Append('Z');
        }
        tb = tb.Append(tz > 0 ? "+" : "-");
        tz = JavaNumbers.Abs(tz);
        tb = AppendTwoDigits(tb, tz / 60);
        tb = tb.Append(':');
        return AppendTwoDigits(tb, tz % 60);
    }

    /// <summary>Appends a number with leading zeros to the given width (at most 9 zeros are added).</summary>
    protected static TwineBuilder AppendString(TwineBuilder tb, int value, int size)
    {
        if (tb is null)
        {
            throw new ArgumentNullException(nameof(tb));
        }
        var s = "000000000" + value.ToString(CultureInfo.InvariantCulture);
        return tb.Append(s.Substring(s.Length - size));
    }

    /// <summary>Appends a number from 0 to 99 as two digits.</summary>
    protected static TwineBuilder AppendTwoDigits(TwineBuilder tb, int value)
    {
        if (tb is null)
        {
            throw new ArgumentNullException(nameof(tb));
        }
        return tb.Append((char)((value / 10) + '0')).Append((char)((value % 10) + '0'));
    }

    /// <summary>Appends a year as written: at least four digits, with a minus sign if negative.</summary>
    private protected static TwineBuilder AppendYear(TwineBuilder tb, int year)
    {
        var yr = year;
        if (year <= 0)
        {
            yr = -yr;
            if (yr != 0)
            {
                tb = tb.Append('-');
            }
        }
        return AppendString(tb, yr, yr > 9999 ? yr.ToString(CultureInfo.InvariantCulture).Length : 4);
    }

    private sealed class CalendarValueMapKey : IAtomicMatchKey
    {
        private readonly CalendarValue _value;

        public CalendarValueMapKey(CalendarValue value)
        {
            _value = value;
        }

        public AtomicValue AsAtomic() => _value;

        public override bool Equals(object? obj)
        {
            if (obj is CalendarValueMapKey other)
            {
                var a = _value;
                var b = other._value;
                if (a.HasTimezone == b.HasTimezone)
                {
                    return a.HasTimezone ? a.AdjustTimezone(b._tzMinutes).IsIdentical(b) : a.IsIdentical(b);
                }
            }
            return false;
        }

        public override int GetHashCode() => AsAtomic().GetHashCode();
    }
}
