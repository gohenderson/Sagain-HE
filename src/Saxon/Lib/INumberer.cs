// Ported from net/sf/saxon/lib/Numberer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Number;
using Sagain.Str;

namespace Sagain.Lib;

/// <summary>
/// Formats numbers, and names months and days, for one language: used by
/// <c>format-integer()</c>, <c>xsl:number</c> and the date formatting functions.
/// </summary>
internal interface INumberer
{
    /// <summary>The country, or null.</summary>
    string? Country { get; set; }

    /// <summary>The locale actually used, or null if the numberer has no locale (Java <c>defaultedLocale()</c>).</summary>
    CultureInfo? DefaultedLocale { get; }

    /// <summary>Formats a number with regular grouping.</summary>
    /// <param name="number">The number, which must not be negative.</param>
    /// <param name="picture">The format token.</param>
    /// <param name="groupSize">The number of digits in a group, or 0.</param>
    /// <param name="groupSeparator">The grouping separator.</param>
    /// <param name="letterValue"><c>alphabetic</c>, <c>traditional</c>, or xN or XN for radix N.</param>
    /// <param name="cardinal">The cardinal modifier's parameter, or an empty string.</param>
    /// <param name="ordinal">The ordinal modifier's parameter, or an empty string.</param>
    string Format(long number, UnicodeString? picture, int groupSize, string groupSeparator,
        string? letterValue, string? cardinal, string? ordinal);

    /// <summary>Formats a number with a grouping formatter.</summary>
    /// <param name="number">The number, which must not be negative.</param>
    /// <param name="picture">The format token.</param>
    /// <param name="numGroupFormatter">The grouping, or null.</param>
    /// <param name="letterValue"><c>alphabetic</c>, <c>traditional</c>, or xN or XN for radix N.</param>
    /// <param name="cardinal">The cardinal modifier's parameter, or an empty string.</param>
    /// <param name="ordinal">The ordinal modifier's parameter, or an empty string.</param>
    string Format(long number, UnicodeString? picture, NumericGroupFormatter? numGroupFormatter,
        string? letterValue, string? cardinal, string? ordinal);

    /// <summary>A month's name.</summary>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="minWidth">The minimum width.</param>
    /// <param name="maxWidth">The maximum width.</param>
    string MonthName(int month, int minWidth, int maxWidth);

    /// <summary>A day's name.</summary>
    /// <param name="day">The day of the week, 1 (Monday) to 7.</param>
    /// <param name="minWidth">The minimum width.</param>
    /// <param name="maxWidth">The maximum width.</param>
    string DayName(int day, int minWidth, int maxWidth);

    /// <summary>The name of the half of the day, such as "A.M.".</summary>
    /// <param name="minutes">Minutes since midnight.</param>
    /// <param name="minWidth">The minimum width.</param>
    /// <param name="maxWidth">The maximum width.</param>
    string HalfDayName(int minutes, int minWidth, int maxWidth);

    /// <summary>The ordinal suffix parameter to use for a date or time component.</summary>
    /// <param name="component">The component's name.</param>
    string GetOrdinalSuffixForDateTime(string component);

    /// <summary>The era's name for a year, such as "AD".</summary>
    /// <param name="year">The year.</param>
    string GetEraName(int year);

    /// <summary>A calendar's name.</summary>
    /// <param name="code">The calendar's code.</param>
    string GetCalendarName(string code);
}
