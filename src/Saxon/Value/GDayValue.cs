// Ported from net/sf/saxon/value/GDayValue.java (Saxon-HE 13.1).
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

/// <summary>An xs:gDay value: a day of the month, such as <c>---25</c>, and an optional timezone.</summary>
internal sealed class GDayValue : GDateValue
{
    private static readonly System.Text.RegularExpressions.Regex Pattern = new(@"\A(?:---([0-9][0-9])(Z|[+-][0-9][0-9]:[0-9][0-9])?)\z", RegexOptions.CultureInvariant);

    /// <summary>A gDay with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public GDayValue(int day, int tz)
        : base(DefaultYear, DefaultMonth, day, tz, BuiltInAtomicType.GDay)
    {
    }

    /// <summary>A value of xs:gDay or a type derived from it.</summary>
    public GDayValue(int day, int tz, IAtomicMetadata type)
        : base(DefaultYear, DefaultMonth, day, tz, type)
    {
    }

    /// <inheritdoc/>
    private protected override AccessorComponent[] DefinedComponents { get; } = { AccessorComponent.Day };

    /// <summary>An xs:gDay from its lexical form, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGDayValue(UnicodeString value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var trimmed = Whitespace.Trim(value);
        var m = Pattern.Match(trimmed.ToString());
        if (!m.Success)
        {
            return new ValidationFailure("Cannot convert '" + value + "' to a gDay");
        }
        var @base = m.Groups[1].Value;
        var tz = m.Groups[2].Success ? m.Groups[2].Value : "";
        var result = DateValue.TryParseDate("1972-01-" + @base + tz, true);
        if (result is ValidationFailure)
        {
            return result;
        }
        var dv = (DateValue)result;
        return new GDayValue(dv.Day, dv.TimezoneInMinutes);
    }

    /// <summary>An xs:gDay from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGDayValue(int day, int timezoneInMinutes)
    {
        if (!IsValidDate(1972, 1, day))
        {
            return new ValidationFailure("Invalid gDay value " + day);
        }
        if (!IsValidTimezone(timezoneInMinutes))
        {
            return new ValidationFailure("Invalid timezone offset " + timezoneInMinutes + " minutes", "FODT003");
        }
        return new GDayValue(day, timezoneInMinutes);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new GDayValue(Day, TimezoneInMinutes, metadata);

    /// <summary>
    /// Under XPath 4.0, the first day it covers as an xs:date in its own timezone or else the
    /// implicit one; null before 4.0, where xs:gDay isn't ordered.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DateValue(DefaultYear, DefaultMonth, Day).AdjustTimezone(HasTimezone ? TimezoneInMinutes : implicitTimezone) : null;

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.GDay;

    /// <summary>The lexical form.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = tb.Append('-').Append('-').Append('-');
            tb = AppendTwoDigits(tb, Day);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>Always fails: durations can't be added to an xs:gDay.</summary>
    /// <exception cref="XPathException">Always (XPTY0004).</exception>
    protected override CalendarValue AddCore(DurationValue duration) =>
        throw new XPathException("Cannot add a duration to an xs:gDay", "XPTY0004").AsTypeError();

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz)
    {
        var dt = ToDateTime().AdjustTimezone(tz);
        return new GDayValue(dt.Day, dt.TimezoneInMinutes);
    }
}
