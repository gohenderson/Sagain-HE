// Ported from net/sf/saxon/value/GYearValue.java (Saxon-HE 13.1).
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

/// <summary>An xs:gYear value: a year, such as <c>2026</c>, and an optional timezone.</summary>
internal sealed class GYearValue : GDateValue
{
    private static readonly System.Text.RegularExpressions.Regex Pattern = new(@"\A(?:(-?[0-9]+)(Z|[+-][0-9][0-9]:[0-9][0-9])?)\z", RegexOptions.CultureInvariant);

    /// <summary>A gYear with a timezone in minutes, or <see cref="CalendarValue.NoTimezone"/>.</summary>
    public GYearValue(int year, int tzMinutes)
        : base(year, DefaultMonth, DefaultDay, tzMinutes, BuiltInAtomicType.GYear)
    {
    }

    /// <summary>A value of xs:gYear or a type derived from it.</summary>
    public GYearValue(int year, int tzMinutes, IAtomicMetadata type)
        : base(year, DefaultMonth, DefaultDay, tzMinutes, type)
    {
    }

    /// <inheritdoc/>
    private protected override AccessorComponent[] DefinedComponents { get; } = { AccessorComponent.Year };

    /// <summary>An xs:gYear from its lexical form, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGYearValue(UnicodeString value, ConversionRules rules)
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
            return new ValidationFailure("Cannot convert '" + value + "' to a gYear");
        }
        var @base = m.Groups[1].Value;
        var tz = m.Groups[2].Success ? m.Groups[2].Value : "";
        var result = DateValue.TryParseDate(@base + "-01-01" + tz, rules.AllowYearZero);
        if (result is ValidationFailure)
        {
            return result;
        }
        var dv = (DateValue)result;
        return new GYearValue(dv.Year, dv.TimezoneInMinutes);
    }

    /// <summary>An xs:gYear from its parts, checking them, or a <see cref="ValidationFailure"/>.</summary>
    public static IConversionResult MakeGYearValue(int year, int timezoneInMinutes)
    {
        if (!IsValidTimezone(timezoneInMinutes))
        {
            return new ValidationFailure("Invalid timezone offset " + timezoneInMinutes + " minutes", "FODT0003");
        }
        return new GYearValue(year, timezoneInMinutes);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new GYearValue(Year, TimezoneInMinutes, metadata);

    /// <summary>
    /// Under XPath 4.0, the first day it covers as an xs:date in its own timezone or else the
    /// implicit one; null before 4.0, where xs:gYear isn't ordered.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DateValue(Year, 1, 1).AdjustTimezone(HasTimezone ? TimezoneInMinutes : implicitTimezone) : null;

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.GYear;

    /// <summary>The lexical form.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var tb = TwineBuilder.Make(16);
            tb = AppendYear(tb, Year);
            if (HasTimezone)
            {
                tb = AppendTimezone(tb);
            }
            return tb.ToUnicodeString();
        }
    }

    /// <summary>Always fails: durations can't be added to an xs:gYear.</summary>
    /// <exception cref="XPathException">Always (XPTY0004).</exception>
    protected override CalendarValue AddCore(DurationValue duration) =>
        throw new XPathException("Cannot add a duration to an xs:gYear", "XPTY0004").AsTypeError();

    /// <inheritdoc/>
    protected override CalendarValue AdjustTimezoneCore(int tz)
    {
        var dt = ToDateTime().AdjustTimezone(tz);
        return new GYearValue(dt.Year, dt.TimezoneInMinutes);
    }
}
