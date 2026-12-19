// Ported from net/sf/saxon/functions/FormatDate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Expr;
using Sagain.Expr.Number;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Regex.CharClass;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The functions <c>fn:format-date()</c>, <c>fn:format-time()</c> and
/// <c>fn:format-dateTime()</c>, with two or five arguments.
/// </summary>
internal class FormatDate : SystemFunction
{
    private static readonly string[] KnownCalendars =
    [
        "AD", "AH", "AME", "AM", "AP", "AS", "BE", "CB", "CE", "CL", "CS", "EE", "FE", "ISO", "JE",
        "KE", "KY", "ME", "MS", "NS", "OS", "RS", "SE", "SH", "SS", "TE", "VE", "VS",
    ];

    private string AdjustCalendar(string calendarVal, string result, IXPathContext context)
    {
        StructuredQName cal;
        try
        {
            cal = StructuredQName.FromLexicalQName(calendarVal, false, StructuredQName.Qupl, RetainedStaticContext);
        }
        catch (XPathException e)
        {
            throw new XPathException("Invalid calendar name. " + e.Message)
                .WithErrorCode("FOFD1340")
                .WithXPathContext(context);
        }

        if (cal.HasUri(NamespaceUri.Null))
        {
            var calLocal = cal.LocalPart;
            if (calLocal is "AD" or "ISO")
            {
                // no action
            }
            else if (Array.BinarySearch(KnownCalendars, calLocal, StringComparer.Ordinal) >= 0)
            {
                result = "[Calendar: AD]" + result;
            }
            else
            {
                throw new XPathException("Unknown no-namespace calendar: " + calLocal)
                    .WithErrorCode("FOFD1340")
                    .WithXPathContext(context);
            }
        }
        else
        {
            result = "[Calendar: AD]" + result;
        }
        return result;
    }

    // Analyzes the picture and formats each component.
    private static string DoFormatDate(CalendarValue value, string format, string? language, string? place, IXPathContext context)
    {
        var config = context.Configuration;

        var languageDefaulted = language is null;
        language ??= config.DefaultLanguage;
        place ??= config.DefaultCountry;

        // if the value has a timezone and the place is a timezone name, the value is adjusted to that timezone
        if (value.HasTimezone && place.IndexOf('/') >= 0)
        {
            // Java's TimeZone.getTimeZone(place), which gives GMT for a name it doesn't know.
            var tz = NamedTimeZone.GetNamedTimeZone(place) ?? TimeZoneInfo.Utc;
            var seconds = value.ToDateTime().SecondsSinceEpoch();
            var offsetSeconds = NamedTimeZone.GetOffsetInSeconds(tz, seconds.ToLong());
            value = value.AdjustTimezone(offsetSeconds / 60);
        }

        var numberer = config.MakeNumberer(language, place);
        var sb = new StringBuilder(64);
        if (!languageDefaulted && numberer.GetType() == typeof(NumbererEn) && !language.StartsWith("en", StringComparison.Ordinal))
        {
            // See bug #4582. We're not outputting the prefix in cases where ICU is used for numbering.
            // But the test on numberer.defaultedLocale() below may catch it...
            sb.Append("[Language: en]");
        }
        if (numberer.DefaultedLocale is not null)
        {
            sb.Append("[Language: ").Append(numberer.DefaultedLocale.TwoLetterISOLanguageName).Append(']');
        }

        var i = 0;
        while (true)
        {
            while (i < format.Length && format[i] != '[')
            {
                sb.Append(format[i]);
                if (format[i] == ']')
                {
                    i++;
                    if (i == format.Length || format[i] != ']')
                    {
                        throw new XPathException("Closing ']' in date picture must be written as ']]'")
                            .WithErrorCode("FOFD1340")
                            .WithXPathContext(context);
                    }
                }
                i++;
            }
            if (i == format.Length)
            {
                break;
            }
            // look for '[['
            i++;
            if (i < format.Length && format[i] == '[')
            {
                sb.Append('[');
                i++;
            }
            else
            {
                var close = i < format.Length ? format.IndexOf(']', i) : -1;
                if (close == -1)
                {
                    throw new XPathException("Date format contains a '[' with no matching ']'")
                        .WithErrorCode("FOFD1340")
                        .WithXPathContext(context);
                }
                var componentFormat = format.Substring(i, close - i);
                sb.Append(FormatComponent(value, Whitespace.RemoveAllWhitespace(componentFormat),
                    numberer, place, context).ToString());
                i = close + 1;
            }
        }
        return sb.ToString();
    }

    private static readonly ARegularExpression ComponentPattern =
        ARegularExpression.Compile("([YMDdWwFHhmsfZzPCE])\\s*(.*)", "");

    private static XPathException NoComponent(string message, IXPathContext context) =>
        new XPathException(message).WithErrorCode("FOFD1350").WithXPathContext(context);

    private static TimeValue TimeOf(CalendarValue value) =>
        value as TimeValue ?? ((DateTimeValue)value).ToTimeValue();

    private static UnicodeString FormatComponent(CalendarValue value, string specifier,
        INumberer numberer, string country, IXPathContext context)
    {
        var ignoreDate = value is TimeValue;
        var ignoreTime = value is DateValue;
        var dtvalue = value.ToDateTime();

        var uSpecifier = StringView.Of(specifier).Tidy();
        var matcher = (ARegexIterator)ComponentPattern.Analyze(uSpecifier);
        var firstMatch = matcher.Next();
        if (firstMatch is null || firstMatch.UnicodeStringValue.Length32 != uSpecifier.Length32 || !matcher.IsMatching)
        {
            throw new XPathException("Unrecognized date/time component [" + specifier + ']')
                .WithErrorCode("FOFD1340")
                .WithXPathContext(context);
        }
        var component = matcher.GetRegexGroup(1)!;
        var format = matcher.GetRegexGroup(2)!;
        var defaultFormat = false;
        if (format.IsEmpty || format.CodePointAt(0) == ',')
        {
            defaultFormat = true;
            switch (component.CodePointAt(0))
            {
                case 'F':
                    format = StringView.Tidy("Nn").Concat(format);
                    break;
                case 'P':
                    format = new UnicodeChar('n').Concat(format);
                    break;
                case 'C':
                case 'E':
                    format = new UnicodeChar('N').Concat(format);
                    break;
                case 'm':
                case 's':
                    format = StringView.Tidy("01").Concat(format);
                    break;
                case 'z':
                case 'Z':
                    break;
                default:
                    format = new UnicodeChar('1').Concat(format);
                    break;
            }
        }

        var c = (char)component.CodePointAt(0);
        switch (c)
        {
            case 'Y': // year
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain a year component", context);
                }
                else
                {
                    var year = dtvalue.Year;
                    if (year < 0)
                    {
                        year = -year;
                    }
                    return FormatNumber(c, year, format, defaultFormat, numberer, context);
                }
            case 'M': // month
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain a month component", context);
                }
                return FormatNumber(c, dtvalue.Month, format, defaultFormat, numberer, context);
            case 'D': // day in month
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain a day component", context);
                }
                return FormatNumber(c, dtvalue.Day, format, defaultFormat, numberer, context);
            case 'd': // day in year
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain a day component", context);
                }
                return FormatNumber(c, DateValue.GetDayWithinYear(dtvalue.Year, dtvalue.Month, dtvalue.Day),
                    format, defaultFormat, numberer, context);
            case 'W': // week of year
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): cannot obtain the week number from an xs:time value", context);
                }
                return FormatNumber(c, DateValue.GetWeekNumber(dtvalue.Year, dtvalue.Month, dtvalue.Day),
                    format, defaultFormat, numberer, context);
            case 'w': // week in month
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): cannot obtain the week number from an xs:time value", context);
                }
                return FormatNumber(c, DateValue.GetWeekNumberWithinMonth(dtvalue.Year, dtvalue.Month, dtvalue.Day),
                    format, defaultFormat, numberer, context);
            case 'H': // hour in day
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain an hour component", context);
                }
                return FormatNumber(c, TimeOf(value).Hour, format, defaultFormat, numberer, context);
            case 'h': // hour in half-day (12 hour clock)
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain an hour component", context);
                }
                else
                {
                    var hr = TimeOf(value).Hour;
                    if (hr > 12)
                    {
                        hr -= 12;
                    }
                    if (hr == 0)
                    {
                        hr = 12;
                    }
                    return FormatNumber(c, hr, format, defaultFormat, numberer, context);
                }
            case 'm': // minutes
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain a minutes component", context);
                }
                return FormatNumber(c, TimeOf(value).Minute, format, defaultFormat, numberer, context);
            case 's': // seconds
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain a seconds component", context);
                }
                return FormatNumber(c, (int)TimeOf(value).Second.ToLong(), format, defaultFormat, numberer, context);
            case 'f': // fractional seconds
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain a fractional seconds component", context);
                }
                else
                {
                    var subSeconds = TimeOf(value).Second.DivideAndRemainder(BigDecimal.One).Remainder;
                    var micros = (int)subSeconds.Multiply(BigDecimal.ValueOf(1_000_000)).ToLong();
                    return FormatNumber(c, micros, format, defaultFormat, numberer, context);
                }
            case 'z':
            case 'Z':
                DateTimeValue dtv;
                if (value is TimeValue time)
                {
                    // See bug 3761. We need to pad the time with a date. 1972-12-31 or 1970-01-01 won't do because
                    // timezones were different then (Alaska changed in 1983, for example). Today's date isn't ideal
                    // because it's better to choose a date that isn't in summer time. We'll choose the first of
                    // January in the current year, unless that's in summer time in the country in question, in which
                    // case we'll choose first of July.
                    var now = DateTimeValue.GetCurrentDateTime(context);
                    var year = now.Year;
                    var tzoffset = value.TimezoneInMinutes;
                    var baseDate = new DateTimeValue(year, 1, 1, 0, 0, BigDecimal.Zero, tzoffset);
                    if (NamedTimeZone.InSummerTime(baseDate, country) == true)
                    {
                        baseDate = new DateTimeValue(year, 7, 1, 0, 0, BigDecimal.Zero, tzoffset);
                    }
                    dtv = DateTimeValue.MakeDateTimeValue(baseDate.ToDateValue(), time)!;
                }
                else
                {
                    dtv = value.ToDateTime();
                }
                return FormatTimeZone(dtv, c, format, country);
            case 'F': // day of week
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain day-of-week component", context);
                }
                return FormatNumber(c, DateValue.GetDayOfWeek(dtvalue.Year, dtvalue.Month, dtvalue.Day),
                    format, defaultFormat, numberer, context);
            case 'P': // am/pm marker
                if (ignoreTime)
                {
                    throw NoComponent("In format-date(): an xs:date value does not contain an am/pm component", context);
                }
                return FormatNumber(c, (dtvalue.Hour * 60) + dtvalue.Minute, format, defaultFormat, numberer, context);
            case 'C': // calendar
                return StringView.Tidy(numberer.GetCalendarName("AD"));
            case 'E': // era
                if (ignoreDate)
                {
                    throw NoComponent("In format-time(): an xs:time value does not contain an AD/BC component", context);
                }
                return StringView.Tidy(numberer.GetEraName(dtvalue.Year));
            default:
                throw new XPathException("Unknown format-date/time component specifier '" + format.Substring(0, 1) + '\'')
                    .WithErrorCode("FOFD1340")
                    .WithXPathContext(context);
        }
    }

    private static readonly ARegularExpression WidthPattern =
        ARegularExpression.Compile(",(\\*|[0-9]+)(\\-(\\*|[0-9]+))?", "");

    private static readonly ARegularExpression DigitsPattern =
        ARegularExpression.Compile("\\p{Nd}+", "");

    private static readonly ARegularExpression DigitsOrOptionalDigitsPattern =
        ARegularExpression.Compile("[#\\p{Nd}]+", "");

    private static readonly ARegularExpression FractionalDigitsPattern =
        ARegularExpression.Compile("\\p{Nd}+#*", "");

    private static bool Is(UnicodeString s, string value) =>
        string.Equals(s.ToString(), value, StringComparison.Ordinal);

    private static UnicodeString FormatNumber(char component, int value,
        UnicodeString format, bool defaultFormat, INumberer numberer, IXPathContext context)
    {
        var comma = (int)StringTool.LastIndexOf(format, ',');
        UnicodeString widths = EmptyUnicodeString.Instance;
        if (comma >= 0)
        {
            widths = format.Substring(comma);
            format = format.Prefix(comma);
        }
        var primary = format;
        string? letterValue = null;
        string? ordinal = null;
        var lastCP = StringTool.LastCodePoint(primary);
        if (lastCP == 't')
        {
            primary = primary.Prefix(primary.Length - 1);
            letterValue = "traditional";
        }
        else if (lastCP == 'o')
        {
            primary = primary.Prefix(primary.Length - 1);
            ordinal = numberer.GetOrdinalSuffixForDateTime(component.ToString());
        }

        var min = 1;
        var max = int.MaxValue;

        if (DigitsPattern.Matches(primary))
        {
            var primaryLen = primary.Length32;
            if (primaryLen > 1)
            {
                // "A format token containing leading zeroes, such as 001, sets the minimum and maximum width..."
                // We interpret this literally: a format token of "1" does not set a maximum, because it would
                // cause the year 2006 to be formatted as "6".
                min = primaryLen;
                max = primaryLen;
            }
        }
        if (component == 'Y')
        {
            min = max = 0;
            if (!widths.IsEmpty)
            {
                max = GetWidths(widths)[1];
            }
            else if (DigitsPattern.ContainsMatch(primary))
            {
                foreach (var ch in StringTool.Expand(primary))
                {
                    if (ch == '#')
                    {
                        max++;
                    }
                    else if (ch is >= '0' and <= '9' || Categories.EscapeD.Test(ch))
                    {
                        min++;
                        max++;
                    }
                }
            }
            if (max <= 1)
            {
                max = int.MaxValue;
            }
            if (max < 4 || (max < int.MaxValue && value > 9999))
            {
                value %= PowerOfTen(max);
            }
        }
        if (Is(primary, "I") || Is(primary, "i"))
        {
            var range = GetWidths(widths);
            min = range[0];

            var roman = numberer.Format(value, primary, null, letterValue, "", ordinal);
            var tb = TwineBuilder.Make(32);
            tb = tb.Append(roman);
            var len = StringTool.GetStringLength(roman);
            while (len < min)
            {
                tb = tb.Append(' ');
                len++;
            }
            return tb.ToUnicodeString();
        }
        else if (!widths.IsEmpty)
        {
            var range = GetWidths(widths);
            min = Math.Max(min, range[0]);
            max = max == int.MaxValue ? range[1] : Math.Max(max, range[1]);
            if (defaultFormat)
            {
                // if format was defaulted, the explicit widths override the implicit format
                if (StringTool.LastCodePoint(primary) == '1' && min != primary.Length)
                {
                    var tb = TwineBuilder.Make(min + 1);
                    for (var i = 1; i < min; i++)
                    {
                        tb = tb.Append('0');
                    }
                    tb = tb.Append('1');
                    primary = tb.ToUnicodeString();
                }
            }
        }

        if (component == 'P')
        {
            // A.M./P.M. can only be formatted as a name
            if (!(Is(primary, "N") || Is(primary, "n") || Is(primary, "Nn")))
            {
                primary = new UnicodeChar('n');
            }
            if (max == int.MaxValue)
            {
                // if no max specified, use 4. An explicit greater value allows use of "noon" and "midnight"
                max = 4;
            }
        }
        else if (component == 'Y')
        {
            if (max < int.MaxValue)
            {
                value %= PowerOfTen(max);
            }
        }
        else if (component == 'f')
        {
            // value is supplied as integer number of microseconds
            // If there is no Unicode digit in the pattern, output is implementation defined, so do what comes easily
            if (!DigitsPattern.ContainsMatch(primary))
            {
                return FormatNumber(component, value, new UnicodeChar('1'), defaultFormat, numberer, context);
            }
            // if there are grouping separators, handle as a reverse integer as described in the 3.1 spec
            if (!DigitsOrOptionalDigitsPattern.Matches(primary))
            {
                var reverseFormat = Reverse(format);
                var reverseValue = Reverse(StringView.Tidy(value.ToString(CultureInfo.InvariantCulture)));
                var reverseResult = FormatNumber(
                    's', int.Parse(reverseValue.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture),
                    reverseFormat, false, numberer, context);
                var correctedResult = Reverse(reverseResult);
                if (correctedResult.Length > max)
                {
                    correctedResult = correctedResult.Prefix(max);
                }
                return correctedResult;
            }
            if (!FractionalDigitsPattern.Matches(primary))
            {
                throw new XPathException("Invalid picture for fractional seconds: " + primary, "FOFD1340");
            }
            UnicodeString str;
            if (value == 0)
            {
                str = new UnicodeChar('0');
            }
            else
            {
                str = StringView.Tidy((1000000 + value).ToString(CultureInfo.InvariantCulture).Substring(1));
                if (str.Length > max)
                {
                    // Spec bug 29749 says we should truncate rather than rounding
                    str = str.Prefix(max);
                }
            }
            while (str.Length < min)
            {
                str = str.Concat(new UnicodeChar('0'));
            }
            if (str.Length > min)
            {
                while (str.Length > min && str.CodePointAt(str.Length - 1) == '0')
                {
                    str = str.Prefix(str.Length - 1);
                }
            }
            // for non-standard decimal digit family
            var zeroDigit = Alphanumeric.GetDigitFamily(format.CodePointAt(0));
            if (zeroDigit >= 0 && zeroDigit != '0')
            {
                var digits = new int[10];
                for (var z = 0; z <= 9; z++)
                {
                    digits[z] = zeroDigit + z;
                }
                var n = long.Parse(str.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
                var requiredLength = str.Length32;
                str = StringView.Tidy(AbstractNumberer.ConvertDigitSystem(n, digits, requiredLength));
            }
            return str;
        }

        if (Is(primary, "N") || Is(primary, "n") || Is(primary, "Nn"))
        {
            var s = "";
            if (component == 'M')
            {
                s = numberer.MonthName(value, min, max);
            }
            else if (component == 'F')
            {
                s = numberer.DayName(value, min, max);
            }
            else if (component == 'P')
            {
                s = numberer.HalfDayName(value, min, max);
            }
            else
            {
                primary = new UnicodeChar('1');
            }
            if (Is(primary, "N"))
            {
                return StringView.Tidy(s.ToUpperInvariant());
            }
            else if (Is(primary, "n"))
            {
                return StringView.Tidy(s.ToLowerInvariant());
            }
            else if (!Is(primary, "1"))
            {
                return StringView.Tidy(s);
            }
            // SAXON-BUGS.md 53: the Java returns the empty name here.
        }

        // deal with grouping separators, decimal digit family, etc. for numeric values
        NumericGroupFormatter picGroupFormat;
        try
        {
            picGroupFormat = FormatInteger.GetPicSeparators(primary, false);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.ReplacingErrorCode("FODF1310", "FOFD1340")))
        {
            throw;
        }
        var adjustedPicture = picGroupFormat.AdjustedPicture;

        var formattedStr = numberer.Format(value, adjustedPicture, picGroupFormat, letterValue, "", ordinal);
        var formattedLen = StringTool.GetStringLength(formattedStr);
        if (formattedLen < min)
        {
            var digitZero = Alphanumeric.GetDigitFamily(adjustedPicture.CodePointAt(0));
            var fsb = new StringBuilder(formattedStr);
            while (formattedLen < min)
            {
                StringTool.PrependWideChar(fsb, digitZero);
                formattedLen++;
            }
            formattedStr = fsb.ToString();
        }
        return StringView.Tidy(formattedStr);
    }

    // Java's (int) Math.pow(10, max), which is int.MaxValue from 10 on.
    private static int PowerOfTen(int n)
    {
        var result = 1L;
        for (var i = 0; i < n; i++)
        {
            result *= 10;
            if (result >= int.MaxValue)
            {
                return int.MaxValue;
            }
        }
        return (int)result;
    }

    private static UnicodeString Reverse(UnicodeString input)
    {
        var tb = TwineBuilder.Make(input.Length32);
        for (var i = input.Length - 1; i >= 0; i--)
        {
            tb = tb.Append(input.CodePointAt(i));
        }
        return tb.ToUnicodeString();
    }

    private static int[] GetWidths(UnicodeString widths)
    {
        try
        {
            var min = -1;
            var max = -1;

            if (!widths.IsEmpty)
            {
                var widthIter = WidthPattern.Analyze(widths);
                var firstMatch = widthIter.Next();
                if (firstMatch is not null && firstMatch.UnicodeStringValue.Length == widths.Length && widthIter.IsMatching)
                {
                    var smin = widthIter.GetRegexGroup(1);
                    min = smin is null || smin.IsEmpty || Is(smin, "*")
                        ? 1
                        : int.Parse(smin.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
                    var smax = widthIter.GetRegexGroup(3);
                    max = smax is null || smax.IsEmpty || Is(smax, "*")
                        ? int.MaxValue
                        : int.Parse(smax.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
                    if (min < 1)
                    {
                        throw new XPathException("Invalid min value in format picture " + Err.Wrap(widths, Err.Value), "FOFD1340");
                    }
                    if (max < 1 || max < min)
                    {
                        throw new XPathException("Invalid max value in format picture " + Err.Wrap(widths, Err.Value), "FOFD1340");
                    }
                }
                else
                {
                    throw new XPathException("Unrecognized width specifier in format picture " + Err.Wrap(widths, Err.Value), "FOFD1340");
                }
            }
            return [min, max];
        }
        catch (OverflowException)
        {
            throw new XPathException("Invalid integer used as width in date/time picture", "FOFD1340");
        }
    }

    private static UnicodeString FormatTimeZone(DateTimeValue value, char component, UnicodeString format, string country)
    {
        var comma = (int)StringTool.LastIndexOf(format, ',');
        UnicodeString widthModifier = EmptyUnicodeString.Instance;
        if (comma >= 0)
        {
            widthModifier = format.Substring(comma);
            format = format.Prefix(comma);
        }
        if (!value.HasTimezone)
        {
            // military "local time"
            return Is(format, "Z") ? new UnicodeChar('J') : EmptyUnicodeString.Instance;
        }
        if (format.IsEmpty && !widthModifier.IsEmpty)
        {
            var widths = GetWidths(widthModifier);
            var min = widths[0];
            var max = widths[1];
            if (min <= 1)
            {
                format = StringView.Tidy(max >= 4 ? "0:00" : "0");
            }
            else if (min <= 4)
            {
                format = StringView.Tidy(max >= 5 ? "00:00" : "00");
            }
            else
            {
                format = StringView.Tidy("00:00");
            }
        }
        if (format.IsEmpty)
        {
            format = StringView.Tidy("00:00");
        }
        var tz = value.TimezoneInMinutes;
        var useZforZero = StringTool.LastCodePoint(format) == 't';
        if (useZforZero && tz == 0)
        {
            return new UnicodeChar('Z');
        }
        if (useZforZero)
        {
            format = format.Prefix(format.Length - 1);
            if (format.IsEmpty)
            {
                // SAXON-BUGS.md 54: the Java reads the first character of the empty picture.
                format = StringView.Tidy("00:00");
            }
        }
        var digits = 0;
        var separators = 0;
        var separatorChar = (int)':';
        var zeroDigit = -1;
        foreach (var ch in StringTool.Expand(format))
        {
            if (Categories.EscapeD.Test(ch))
            {
                digits++;
                if (zeroDigit < 0)
                {
                    zeroDigit = Alphanumeric.GetDigitFamily(ch);
                }
            }
            else
            {
                separators++;
                separatorChar = ch;
            }
        }
        var buffer = new int[10];
        var used = 0;
        if (digits > 0)
        {
            // Numeric timezone formatting
            if (component == 'z')
            {
                buffer[0] = 'G';
                buffer[1] = 'M';
                buffer[2] = 'T';
                used = 3;
            }
            var negative = tz < 0;
            tz = Math.Abs(tz);
            buffer[used++] = negative ? '-' : '+';

            var hour = tz / 60;
            var minute = tz % 60;

            var includeMinutes = minute != 0 || digits >= 3 || separators > 0;
            var includeSep = (minute != 0 && digits <= 2) || (separators > 0 && (minute != 0 || digits >= 3));

            var hourDigits = digits <= 2 ? digits : digits - 2;

            if (hour > 9 || hourDigits >= 2)
            {
                buffer[used++] = zeroDigit + (hour / 10);
            }
            buffer[used++] = (hour % 10) + zeroDigit;

            if (includeSep)
            {
                buffer[used++] = separatorChar;
            }
            if (includeMinutes)
            {
                buffer[used++] = (minute / 10) + zeroDigit;
                buffer[used++] = (minute % 10) + zeroDigit;
            }

            return StringTool.FromCodePoints(buffer, used);
        }
        else if (Is(format, "Z"))
        {
            // military timezone formatting
            var hour = tz / 60;
            var minute = tz % 60;
            if (hour < -12 || hour > 12 || minute != 0)
            {
                return FormatTimeZone(value, 'Z', StringView.Tidy("00:00"), country);
            }
            return new UnicodeChar("YXWVUTSRQPONZABCDEFGHIKLM"[hour + 12]);
        }
        else if (format.CodePointAt(0) is 'N' or 'n')
        {
            // SAXON-BUGS.md 51: the Java passes the picture without its width modifier, so the
            // IANA name for a minimum width over 5 is never given.
            return StringView.Tidy(GetNamedTimeZone(value, country, format.Concat(widthModifier)));
        }
        else
        {
            return FormatTimeZone(value, 'Z', StringView.Tidy("00:00"), country);
        }
    }

    private static string GetNamedTimeZone(DateTimeValue value, string country, UnicodeString format)
    {
        var min = 1;
        var comma = (int)format.IndexOf(',');
        if (comma > 0)
        {
            var widths = format.Substring(comma);
            var range = GetWidths(widths);
            min = range[0];
        }
        if (format.CodePointAt(0) is 'N' or 'n')
        {
            if (min <= 5)
            {
                var tzname = NamedTimeZone.GetTimeZoneNameForDate(value, country);
                if (format.CodePointAt(0) == 'n')
                {
                    tzname = tzname.ToLowerInvariant();
                }
                return tzname;
            }
            return NamedTimeZone.GetOlsonTimeZoneName(value, country);
        }
        var sbz = TwineBuilder.Make(16);
        return value.AppendTimezone(sbz).ToString();
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var value = (CalendarValue?)arguments[0].Head();
        if (value is null)
        {
            return EmptySequence.Instance;
        }
        var format = arguments[1].Head()!.StringValue;

        StringValue? calendarVal = null;
        StringValue? countryVal = null;
        StringValue? languageVal = null;
        if (Arity > 2)
        {
            languageVal = (StringValue?)arguments[2].Head();
            calendarVal = (StringValue?)arguments[3].Head();
            countryVal = (StringValue?)arguments[4].Head();
        }

        var language = languageVal?.StringValue;
        var place = countryVal?.StringValue;
        if (place is not null)
        {
            value = AdjustTimezoneToPlace(value, place);
        }
        var result = DoFormatDate(value, format, language, place, context);
        if (calendarVal is not null)
        {
            result = AdjustCalendar(calendarVal.StringValue, result, context);
        }
        return new StringValue(result);
    }

    private static CalendarValue AdjustTimezoneToPlace(CalendarValue value, string place)
    {
        if (place.IndexOf('/') >= 0 && value.HasTimezone && value is not TimeValue)
        {
            var zone = NamedTimeZone.GetNamedTimeZone(place);
            if (zone is not null)
            {
                var offsetSeconds = NamedTimeZone.GetOffsetInSecondsAtDateTime(zone, value.ToDateTime());
                return value.AdjustTimezone(offsetSeconds / 60);
            }
        }
        return value;
    }
}
