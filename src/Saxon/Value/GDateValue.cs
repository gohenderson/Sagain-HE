// Ported from net/sf/saxon/value/GDateValue.java (Saxon-HE 13.1).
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
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// A value with a year, month and day: xs:date and the g* types (gYear, gYearMonth, gMonth,
/// gMonthDay, gDay). The parts a type doesn't have take default values.
/// </summary>
/// <remarks>
/// Not ported: the nested <c>MutableGDateValue</c>, which nothing in Saxon-HE uses, and
/// <c>getCalendar()</c> (see <see cref="CalendarValue"/>).
/// </remarks>
#pragma warning disable CA1034 // Nested type keeps Java's structure: GDateValue.GDateComparable.
internal abstract class GDateValue : CalendarValue
{
    /// <summary>The year used where a type has none (a leap year, so that --02-29 is valid).</summary>
    protected const int DefaultYear = 1972;

    /// <summary>The month used where a type has none.</summary>
    protected const int DefaultMonth = 1;

    /// <summary>The day used where a type has none.</summary>
    protected const int DefaultDay = 1;

    private static readonly int[] DaysPerMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    /// <summary>Days from 1 March to the first of each month (for Julian day numbers).</summary>
    private protected static readonly short[] MonthData = { 306, 337, 0, 31, 61, 92, 122, 153, 184, 214, 245, 275 };

    /// <summary>A value with a year (including year zero), month, day and timezone.</summary>
    protected GDateValue(int year, int month, int day, int tzMinutes, IAtomicMetadata typeLabel)
        : base(typeLabel, tzMinutes)
    {
        Year = year;
        Month = month;
        Day = day;
    }

    /// <summary>The year; 0 is 1 BCE, as in XSD 1.1.</summary>
    public int Year { get; }

    /// <summary>The month, 1 to 12.</summary>
    public int Month { get; }

    /// <summary>The day of the month, 1 to 31.</summary>
    public int Day { get; }

    /// <summary>Which of year, month and day the type has.</summary>
    private protected virtual AccessorComponent[] DefinedComponents { get; } =
        { AccessorComponent.Year, AccessorComponent.Month, AccessorComponent.Day };

    /// <summary>The number of days in a month of a non-leap year, by month (1 to 12).</summary>
    private protected static int DaysInMonth(int month) => DaysPerMonth[month - 1];

    /// <summary>Whether a year, month and day make a real date (with year zero a leap year).</summary>
    public static bool IsValidDate(int year, int month, int day) =>
        (month > 0 && month <= 12 && day > 0 && day <= DaysPerMonth[month - 1])
        || (month == 2 && day == 29 && IsLeapYear(year));

    /// <summary>Whether a timezone in minutes is in range (-14:00 to +14:00), or is <see cref="CalendarValue.NoTimezone"/>.</summary>
    public static bool IsValidTimezone(int timezoneInMinutes) =>
        timezoneInMinutes == NoTimezone || JavaNumbers.Abs(timezoneInMinutes) <= 14 * 60;

    /// <summary>Whether a year is a leap year in the proleptic Gregorian calendar (year zero is).</summary>
    public static bool IsLeapYear(int year) =>
        (year % 4 == 0) && !(year % 100 == 0 && !(year % 400 == 0));

    /// <summary>Equal: of the same primitive type, and the same instant.</summary>
    /// <exception cref="InvalidCastException">One value has a timezone and the other hasn't (as in the Java).</exception>
    public override bool Equals(object? obj) =>
        obj is GDateValue gdv
        && ReferenceEquals(PrimitiveType, gdv.PrimitiveType)
        && ToDateTime().Equals(gdv.ToDateTime());

    /// <inheritdoc/>
    public override int GetHashCode() =>
        DateTimeValue.ComputeHashCode(Year, Month, Day, 12, 0, BigDecimal.Zero, TimezoneInMinutes);

    /// <summary>
    /// Compares with a value of the same type, using the implicit timezone if the timezones
    /// differ.
    /// </summary>
    /// <exception cref="InvalidCastException">The other value is of another type.</exception>
    /// <exception cref="NoDynamicContextException">The implicit timezone is needed but not known.</exception>
    public override int CompareTo(CalendarValue other, int implicitTimezone)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (!ReferenceEquals(PrimitiveType, other.PrimitiveType))
        {
            throw new InvalidCastException("Cannot compare dates of different types");
        }
        var v2 = (GDateValue)other;
        if (TimezoneInMinutes == other.TimezoneInMinutes)
        {
            if (Year != v2.Year)
            {
                return Math.Sign(unchecked(Year - v2.Year));
            }
            if (Month != v2.Month)
            {
                return Math.Sign(Month - v2.Month);
            }
            if (Day != v2.Day)
            {
                return Math.Sign(Day - v2.Day);
            }
            return 0;
        }
        return ToDateTime().CompareTo(other.ToDateTime(), implicitTimezone);
    }

    /// <summary>Midnight at the start of the first day the value covers.</summary>
    public override DateTimeValue ToDateTime() =>
        new(Year, Month, Day, 0, 0, BigDecimal.Zero, TimezoneInMinutes);

    /// <summary>A key that orders values by XML Schema's rules (a partial order).</summary>
    public GDateComparable GetSchemaComparable() => new(this);

    /// <summary>
    /// Null: the g* types aren't ordered before XPath 4.0. xs:date and (under 4.0) the g* types
    /// override this.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) => null;

    /// <summary>
    /// The year, month, day or timezone, or null if the type doesn't have it (a gYear has no
    /// month, and no type here has hours).
    /// </summary>
    public override AtomicValue? GetComponent(AccessorComponent component)
    {
        switch (component)
        {
            case AccessorComponent.Year:
                return Array.IndexOf(DefinedComponents, component) < 0 ? null : Int64Value.MakeIntegerValue(Year);
            case AccessorComponent.Month:
                return Array.IndexOf(DefinedComponents, component) < 0 ? null : Int64Value.MakeIntegerValue(Month);
            case AccessorComponent.Day:
                return Array.IndexOf(DefinedComponents, component) < 0 ? null : Int64Value.MakeIntegerValue(Day);
            case AccessorComponent.Timezone:
                return HasTimezone ? DayTimeDurationValue.FromMilliseconds(60000L * TimezoneInMinutes) : null;
            case AccessorComponent.Hours:
            case AccessorComponent.Minutes:
            case AccessorComponent.Seconds:
            case AccessorComponent.WholeSeconds:
                return null;
            default:
                throw new ArgumentException("Unknown component for date: " + component, nameof(component));
        }
    }

    /// <summary>
    /// Stands for a date or g* value under XML Schema's ordering, where a value without a
    /// timezone may have no order relative to one with.
    /// </summary>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "A partial order: CompareTo can answer SequenceTool.IndeterminateOrdering, which operators can't express.")]
    public class GDateComparable : IComparable<GDateComparable>
    {
        private readonly GDateValue _value;

        /// <summary>A key for the given value.</summary>
        public GDateComparable(GDateValue value)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>The value.</summary>
        public GDateValue AsGDateValue() => _value;

        /// <summary>
        /// Compares by XML Schema's rules: -1, 0 or +1, or
        /// <see cref="SequenceTool.IndeterminateOrdering"/> if there is no defined order (as
        /// between different types).
        /// </summary>
        public int CompareTo(GDateComparable? other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            if (!ReferenceEquals(_value.PrimitiveType, other._value.PrimitiveType))
            {
                return SequenceTool.IndeterminateOrdering;
            }
            var dt0 = _value.ToDateTime();
            var dt1 = other._value.ToDateTime();
            return dt0.GetSchemaComparable().CompareTo(dt1.GetSchemaComparable());
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is GDateComparable g && CompareTo(g) == 0;

        /// <inheritdoc/>
        public override int GetHashCode() => _value.ToDateTime().GetSchemaComparable().GetHashCode();
    }
}
#pragma warning restore CA1034
