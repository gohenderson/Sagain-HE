// Ported from net/sf/saxon/expr/number/Numberer_en.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Saxon.Expr.Number;

/// <summary>The English numberer (Java <c>Numberer_en</c>), Saxon-HE's only one.</summary>
public class NumbererEn : AbstractNumberer
{
    // Separator between tens and units. Allows customisation: "twenty five", "twenty-five", "twentyfive",
    // or "thirty second", "thirty-second", "thirtysecond".
    private string _tensUnitsSeparatorCardinal = "-";
    private string _tensUnitsSeparatorOrdinal = "-";

    /// <summary>Sets the separator between tens and units in cardinal words.</summary>
    /// <param name="separator">The separator.</param>
    public void SetTensUnitsSeparatorCardinal(string separator) => _tensUnitsSeparatorCardinal = separator;

    /// <summary>Sets the separator between tens and units in ordinal words.</summary>
    /// <param name="separator">The separator.</param>
    public void SetTensUnitsSeparatorOrdinal(string separator) => _tensUnitsSeparatorOrdinal = separator;

    /// <inheritdoc/>
    public override CultureInfo? DefaultedLocale => null;

    /// <inheritdoc/>
    /// <remarks>A language ending <c>-x-hyphen</c> or <c>-x-nohyphen</c> chooses the separator between tens and units.</remarks>
    public override string? Language
    {
        get => base.Language;
        set
        {
            base.Language = value;
            if (value is null)
            {
                return;
            }
            if (value.EndsWith("-x-hyphen", StringComparison.Ordinal))
            {
                SetTensUnitsSeparatorOrdinal("-");
                SetTensUnitsSeparatorCardinal("-");
            }
            else if (value.EndsWith("-x-nohyphen", StringComparison.Ordinal))
            {
                SetTensUnitsSeparatorOrdinal(" ");
                SetTensUnitsSeparatorCardinal(" ");
            }
        }
    }

    /// <inheritdoc/>
    protected override string OrdinalSuffix(string ordinalParam, long number)
    {
        var penult = (int)(number % 100) / 10;
        var ult = (int)(number % 10);
        if (penult == 1)
        {
            // e.g. 11th, 12th, 13th
            return "th";
        }
        return ult switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th",
        };
    }

    /// <inheritdoc/>
    public override string ToWords(string? cardinal, long number)
    {
        if (number >= 1000000000)
        {
            var rem = number % 1000000000;
            return ToWords(cardinal, number / 1000000000) + " Billion" +
                   (rem == 0 ? "" : (rem < 100 ? " and " : " ") + ToWords(cardinal, rem));
        }
        if (number >= 1000000)
        {
            var rem = number % 1000000;
            return ToWords(cardinal, number / 1000000) + " Million" +
                   (rem == 0 ? "" : (rem < 100 ? " and " : " ") + ToWords(cardinal, rem));
        }
        if (number >= 1000)
        {
            var rem = number % 1000;
            return ToWords(cardinal, number / 1000) + " Thousand" +
                   (rem == 0 ? "" : (rem < 100 ? " and " : " ") + ToWords(cardinal, rem));
        }
        if (number >= 100)
        {
            var rem = number % 100;
            return ToWords(cardinal, number / 100) + " Hundred" +
                   (rem == 0 ? "" : " and " + ToWords(cardinal, rem));
        }
        if (number < 20)
        {
            return EnglishUnits[(int)number];
        }
        var units = (int)(number % 10);
        return EnglishTens[(int)number / 10] +
               (units == 0 ? "" : _tensUnitsSeparatorCardinal + EnglishUnits[units]);
    }

    /// <inheritdoc/>
    public override string ToOrdinalWords(string ordinalParam, long number, int wordCase)
    {
        string s;
        if (number >= 1000000000)
        {
            var rem = number % 1000000000;
            s = ToWords(ordinalParam, number / 1000000000) + " Billion" +
                (rem == 0 ? "th" : (rem < 100 ? " and " : " ") + ToOrdinalWords(ordinalParam, rem, wordCase));
        }
        else if (number >= 1000000)
        {
            var rem = number % 1000000;
            s = ToWords(ordinalParam, number / 1000000) + " Million" +
                (rem == 0 ? "th" : (rem < 100 ? " and " : " ") + ToOrdinalWords(ordinalParam, rem, wordCase));
        }
        else if (number >= 1000)
        {
            var rem = number % 1000;
            s = ToWords(ordinalParam, number / 1000) + " Thousand" +
                (rem == 0 ? "th" : (rem < 100 ? " and " : " ") + ToOrdinalWords(ordinalParam, rem, wordCase));
        }
        else if (number >= 100)
        {
            var rem = number % 100;
            s = ToWords(ordinalParam, number / 100) + " Hundred" +
                (rem == 0 ? "th" : " and " + ToOrdinalWords(ordinalParam, rem, wordCase));
        }
        else if (number < 20)
        {
            s = EnglishOrdinalUnits[(int)number];
        }
        else
        {
            var units = (int)(number % 10);
            s = units == 0
                ? EnglishOrdinalTens[(int)number / 10]
                : EnglishTens[(int)number / 10] + _tensUnitsSeparatorOrdinal + EnglishOrdinalUnits[units];
        }
        return wordCase switch
        {
            UpperCase => s.ToUpperInvariant(),
            LowerCase => s.ToLowerInvariant(),
            _ => s,
        };
    }

    private static readonly string[] EnglishUnits =
    [
        "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
        "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
        "Seventeen", "Eighteen", "Nineteen",
    ];

    private static readonly string[] EnglishTens =
    [
        "", "Ten", "Twenty", "Thirty", "Forty", "Fifty",
        "Sixty", "Seventy", "Eighty", "Ninety",
    ];

    private static readonly string[] EnglishOrdinalUnits =
    [
        "Zeroth", "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth",
        "Tenth", "Eleventh", "Twelfth", "Thirteenth", "Fourteenth", "Fifteenth", "Sixteenth",
        "Seventeenth", "Eighteenth", "Nineteenth",
    ];

    private static readonly string[] EnglishOrdinalTens =
    [
        "", "Tenth", "Twentieth", "Thirtieth", "Fortieth", "Fiftieth",
        "Sixtieth", "Seventieth", "Eightieth", "Ninetieth",
    ];

    /// <inheritdoc/>
    public override string MonthName(int month, int minWidth, int maxWidth)
    {
        var name = EnglishMonths[month - 1];
        if (maxWidth < 3)
        {
            maxWidth = 3;
        }
        if (name.Length > maxWidth)
        {
            name = name.Substring(0, maxWidth);
        }
        var nameBuilder = new StringBuilder(name);
        while (nameBuilder.Length < minWidth)
        {
            nameBuilder.Append(' ');
        }
        return nameBuilder.ToString();
    }

    private static readonly string[] EnglishMonths =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    /// <inheritdoc/>
    public override string DayName(int day, int minWidth, int maxWidth)
    {
        var name = EnglishDays[day - 1];
        if (maxWidth < 2)
        {
            maxWidth = 2;
        }
        if (name.Length > maxWidth)
        {
            name = EnglishDayAbbreviations[day - 1];
            if (name.Length > maxWidth)
            {
                name = name.Substring(0, maxWidth);
            }
        }
        var nameBuilder = new StringBuilder(name);
        while (nameBuilder.Length < minWidth)
        {
            nameBuilder.Append(' ');
        }
        name = nameBuilder.ToString();
        if (minWidth == 1 && maxWidth == 2)
        {
            // special case
            name = name.Substring(0, MinUniqueDayLength[day - 1]);
        }
        return name;
    }

    private static readonly string[] EnglishDays =
    [
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday",
    ];

    private static readonly string[] EnglishDayAbbreviations =
    [
        "Mon", "Tues", "Weds", "Thurs", "Fri", "Sat", "Sun",
    ];

    private static readonly int[] MinUniqueDayLength = [1, 2, 1, 2, 1, 2, 2];
}
