// Ported from net/sf/saxon/value/GMonthDayValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text.RegularExpressions;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:gMonthDay value: a month and day, such as <c>--12-25</c>, and an optional timezone.</summary>
internal sealed class GMonthDayValue : GDateValue
{
    private static readonly System.Text.RegularExpressions.Regex Pattern = new(@"\A(?:--([0-9][0-9]-[0-9][0-9])(Z|[+-][0-9][0-9]:[0-9][0-9])?)\z", RegexOptions.CultureInvariant);

    /// <summary>A gMonthDay with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public GMonthDayValue(int month, int day, int tz)
        : base(DefaultYear, month, day, tz, BuiltInAtomicType.GMonthDay)
    {
    }

    /// <summary>A value of xs:gMonthDay or a type derived from it.</summary>
    public GMonthDayValue(int month, int day, int tz, IAtomicMetadata type)
        : base(DefaultYear, month, day, tz, type)
    {
    }

    /// <inheritdoc/>
    private protected override AccessorComponent[] DefinedComponents { get; } = { AccessorComponent.Month, AccessorComponent.Day };

    /// <summary>An xs:gMonthDay from its lexical form, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGMonthDayValue(UnicodeString value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var trimmed = Whitespace.Trim(value);
        var m = Pattern.Match(trimmed.ToString());
        if (!m.Success)
        {
            return new ValidationFailure("Cannot convert '" + value + "' to a gMonthDay");
        }
        var @base = m.Groups[1].Value;
        var tz = m.Groups[2].Success ? m.Groups[2].Value : "";
        var result = DateValue.TryParseDate("1972-" + @base + tz, true);
        if (result is ValidationFailure)
        {
            return result;
        }
        var dv = (DateValue)result;
        return new GMonthDayValue(dv.Month, dv.Day, dv.TimezoneInMinutes);
    }

    /// <summary>An xs:gMonthDay from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGMonthDayValue(int month, int day, int timezoneInMinutes)
    {
        if (!IsValidDate(1972, month, day))
        {
            return new ValidationFailure("Invalid gMonthDay value " + month + "-" + day);
        }
        if (!IsValidTimezone(timezoneInMinutes))
        {
            return new ValidationFailure("Invalid timezone offset " + timezoneInMinutes + " minutes");
        }
        return new GMonthDayValue(month, day, timezoneInMinutes);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new GMonthDayValue(Month, Day, TimezoneInMinutes, metadata);

    /// <summary>
    /// Under XPath 4.0, the first day it covers as an xs:date in its own timezone or else the
    /// implicit one; null before 4.0, where xs:gMonthDay isn't ordered.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DateValue(1972, Month, Day).AdjustTimezone(HasTimezone ? TimezoneInMinutes : implicitTimezone) : null;

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.GMonthDay;

    /// <summary>The lexical form.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = tb.Append('-').Append('-');
            tb = AppendTwoDigits(tb, Month).Append('-');
            tb = AppendTwoDigits(tb, Day);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>Always fails: durations can't be added to an xs:gMonthDay.</summary>
    /// <exception cref="XPathException">Always (XPTY0004).</exception>
    protected override CalendarValue AddCore(DurationValue duration) =>
        throw new XPathException("Cannot add a duration to an xs:gMonthDay", "XPTY0004").AsTypeError();

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz)
    {
        var dt = ToDateTime().AdjustTimezone(tz);
        return new GMonthDayValue(dt.Month, dt.Day, dt.TimezoneInMinutes);
    }
}
