// Ported from net/sf/saxon/value/GYearMonthValue.java (Saxon-HE 13.1).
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

/// <summary>An xs:gYearMonth value: a year and month, such as <c>2026-12</c>, and an optional timezone.</summary>
internal sealed class GYearMonthValue : GDateValue
{
    private static readonly System.Text.RegularExpressions.Regex Pattern = new(@"\A(?:(-?[0-9]+-[0-9][0-9])(Z|[+-][0-9][0-9]:[0-9][0-9])?)\z", RegexOptions.CultureInvariant);

    /// <summary>A gYearMonth with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public GYearMonthValue(int year, int month, int tzMinutes)
        : base(year, month, DefaultDay, tzMinutes, BuiltInAtomicType.GYearMonth)
    {
    }

    /// <summary>A value of xs:gYearMonth or a type derived from it.</summary>
    public GYearMonthValue(int year, int month, int tzMinutes, IAtomicMetadata type)
        : base(year, month, DefaultDay, tzMinutes, type)
    {
    }

    /// <inheritdoc/>
    private protected override AccessorComponent[] DefinedComponents { get; } = { AccessorComponent.Year, AccessorComponent.Month };

    /// <summary>An xs:gYearMonth from its lexical form, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGYearMonthValue(UnicodeString value, ConversionRules rules)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        var trimmed = Whitespace.Trim(value);
        var m = Pattern.Match(trimmed.ToString());
        if (!m.Success)
        {
            return new ValidationFailure("Cannot convert '" + value + "' to a gYearMonth");
        }
        var @base = m.Groups[1].Value;
        var tz = m.Groups[2].Success ? m.Groups[2].Value : "";
        var result = DateValue.TryParseDate(@base + "-01" + tz, rules.AllowYearZero);
        if (result is ValidationFailure)
        {
            return result;
        }
        var dv = (DateValue)result;
        return new GYearMonthValue(dv.Year, dv.Month, dv.TimezoneInMinutes);
    }

    /// <summary>An xs:gYearMonth from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGYearMonthValue(int year, int month, int timezoneInMinutes)
    {
        if (!IsValidDate(year, month, 1))
        {
            return new ValidationFailure("Invalid gYearMonth value " + year + "-" + month);
        }
        if (!IsValidTimezone(timezoneInMinutes))
        {
            return new ValidationFailure("Invalid timezone offset " + timezoneInMinutes + " minutes");
        }
        return new GYearMonthValue(year, month, timezoneInMinutes);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new GYearMonthValue(Year, Month, TimezoneInMinutes, metadata);

    /// <summary>
    /// Under XPath 4.0, the first day it covers as an xs:date in its own timezone or else the
    /// implicit one; null before 4.0, where xs:gYearMonth isn't ordered.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DateValue(Year, Month, 1).AdjustTimezone(HasTimezone ? TimezoneInMinutes : implicitTimezone) : null;

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.GYearMonth;

    /// <summary>The lexical form.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = AppendYear(tb, Year).Append('-');
            tb = AppendTwoDigits(tb, Month);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>Always fails: durations can't be added to an xs:gYearMonth.</summary>
    /// <exception cref="XPathException">Always (XPTY0004).</exception>
    protected override CalendarValue AddCore(DurationValue duration) =>
        throw new XPathException("Cannot add a duration to an xs:gYearMonth", "XPTY0004").AsTypeError();

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz)
    {
        var dt = ToDateTime().AdjustTimezone(tz);
        return new GYearMonthValue(dt.Year, dt.Month, dt.TimezoneInMinutes);
    }
}
