// Ported from net/sf/saxon/functions/ParseIetfDate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Expr;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:parse-ietf-date()</c>.</summary>
/// <remarks>
/// The input is tokenized as the Java does it, on UTF-16 characters: Java's
/// <c>String.trim</c> (which drops every character up to U+0020) and
/// <c>Character.isLetter</c> and <c>isDigit</c>, for which .NET's <see cref="char.IsLetter(char)"/>
/// and <see cref="char.IsDigit(char)"/> are the same tests.
/// </remarks>
internal class ParseIetfDate : SystemFunction
{
    private const string Eof = "";

    private static readonly string[] DayNames =
    [
        "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday",
    ];

    private static readonly string[] MonthNames = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private static readonly string[] TimezoneNames = ["UT", "UTC", "GMT", "EST", "EDT", "CST", "CDT", "MST", "MDT", "PST", "PDT"];

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Head() is not StringValue stringValue)
        {
            return EmptySequence.Instance;
        }
        return SequenceTool.ItemOrEmpty(Parse(stringValue.StringValue, context));
    }

    private static bool EqualsIgnoreCase(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool IsDayName(string str)
    {
        foreach (var s in DayNames)
        {
            if (EqualsIgnoreCase(s, str))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsMonthName(string str)
    {
        foreach (var s in MonthNames)
        {
            if (EqualsIgnoreCase(s, str))
            {
                return true;
            }
        }
        return false;
    }

    private static int GetMonthNumber(string str)
    {
        var i = Array.FindIndex(MonthNames, s => EqualsIgnoreCase(s, str));
        return i + 1; // 0 when it isn't a month name
    }

    private static int ParseInt(string s) => int.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);

    private static int RequireDSep(List<string> tokens, int i, string input)
    {
        var found = false;
        if (tokens[i] == " ")
        {
            i++;
            found = true;
        }
        if (tokens[i] == "-")
        {
            i++;
            found = true;
        }
        if (tokens[i] == " ")
        {
            i++;
            found = true;
        }
        if (!found)
        {
            BadDate("Date separator missing", input);
        }
        return i;
    }

    private static void BadDate(string msg, string value) =>
        throw new XPathException("Invalid IETF date value " + value + " (" + msg + ")", "FORG0010");

    private static bool IsTimezoneName(string str)
    {
        foreach (var s in TimezoneNames)
        {
            if (EqualsIgnoreCase(s, str))
            {
                return true;
            }
        }
        return false;
    }

    private static int GetTimezoneOffsetFromName(string str)
    {
        if (EqualsIgnoreCase("UT", str) || EqualsIgnoreCase("UTC", str) || EqualsIgnoreCase("GMT", str))
        {
            return 0;
        }
        return str.ToUpperInvariant() switch
        {
            "EST" => -5 * 60,
            "EDT" => -4 * 60,
            "CST" => -6 * 60,
            "CDT" => -5 * 60,
            "MST" => -7 * 60,
            "MDT" => -6 * 60,
            "PST" => -8 * 60,
            "PDT" => -7 * 60,
            _ => 0,
        };
    }

    /// <summary>Parses a date and time in the IETF format.</summary>
    /// <param name="input">The string.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The date and time.</returns>
    /// <exception cref="XPathException">The string isn't a valid IETF date (FORG0010).</exception>
    public static DateTimeValue Parse(string input, IXPathContext? context)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var tokens = Tokenize(input);
        var year = 0;
        var month = 0;
        var day = 0;
        var timeValue = new List<TimeValue>();
        var i = 0;
        var currentToken = tokens[i];
        if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[A-Za-z]+\z") && IsDayName(currentToken))
        {
            currentToken = tokens[++i];
            if (currentToken == ",")
            {
                currentToken = tokens[++i];
            }
            if (currentToken != " ")
            {
                BadDate("Space missing after day name", input);
            }
            currentToken = tokens[++i];
            // now a day number or a month name
        }
        if (IsMonthName(currentToken))
        {
            month = GetMonthNumber(currentToken);
            i = RequireDSep(tokens, i + 1, input);
            currentToken = tokens[i];
            if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
            {
                BadDate("Day number expected after month name", input);
            }
            if (currentToken.Length > 2)
            {
                BadDate("Day number exceeds two digits", input);
            }
            day = ParseInt(currentToken);
            currentToken = tokens[++i];
            if (currentToken != " ")
            {
                BadDate("Space missing after day number", input);
            }
            // now the time
            i = ParseTime(tokens, ++i, timeValue, input);
            currentToken = tokens[++i];
            if (currentToken != " ")
            {
                BadDate("Space missing after time string", input);
            }
            currentToken = tokens[++i];
            if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
            {
                year = CheckTwoOrFourDigits(input, currentToken);
            }
            else
            {
                BadDate("Year number expected after time", input);
            }
        }
        else if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
        {
            if (currentToken.Length > 2)
            {
                BadDate("First number in string expected to be day in two digits", input);
            }
            day = ParseInt(currentToken);
            i = RequireDSep(tokens, ++i, input);
            currentToken = tokens[i];
            if (!IsMonthName(currentToken))
            {
                BadDate("Abbreviated month name expected after day number", input);
            }
            month = GetMonthNumber(currentToken);
            i = RequireDSep(tokens, ++i, input);
            currentToken = tokens[i];
            if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
            {
                year = CheckTwoOrFourDigits(input, currentToken);
            }
            else
            {
                BadDate("Year number expected after month name", input);
            }
            currentToken = tokens[++i];
            if (currentToken != " ")
            {
                BadDate("Space missing after year number", input);
            }
            // now the time
            i = ParseTime(tokens, ++i, timeValue, input);
        }
        else
        {
            BadDate("String expected to begin with month name or day name (or day number)", input);
        }
        if (!GDateValue.IsValidDate(year, month, day))
        {
            BadDate("Date is not valid", input);
        }
        currentToken = tokens[++i];
        if (currentToken != Eof)
        {
            BadDate("Extra content found in string after date", input);
        }
        var date = new DateValue(year, month, day);
        var time = timeValue[0];
        if (time.Hour == 24)
        {
            date = DateValue.Tomorrow(date.Year, date.Month, date.Day);
            time = new TimeValue(0, 0, BigDecimal.Zero, time.TimezoneInMinutes);
        }
        return DateTimeValue.MakeDateTimeValue(date, time)!;
    }

    private static int CheckTwoOrFourDigits(string input, string currentToken)
    {
        switch (currentToken.Length)
        {
            case 4:
                return ParseInt(currentToken);
            case 2:
                return ParseInt(currentToken) + 1900;
            default:
                BadDate("Year number must be two or four digits", input);
                return 0;
        }
    }

    /// <summary>Parses the time, from tokens.</summary>
    /// <param name="tokens">The tokens of the whole string.</param>
    /// <param name="currentPosition">The index of the time's first token.</param>
    /// <param name="result">Where the time is added.</param>
    /// <param name="input">The whole string, for messages.</param>
    /// <returns>The index of the time's last token.</returns>
    /// <exception cref="XPathException">The time isn't valid (FORG0010).</exception>
    public static int ParseTime(List<string> tokens, int currentPosition, List<TimeValue> result, string input)
    {
        if (tokens is null)
        {
            throw new ArgumentNullException(nameof(tokens));
        }
        if (result is null)
        {
            throw new ArgumentNullException(nameof(result));
        }
        var second = 0;
        var microsecond = 0; // 0-999999
        var tz = 0; // minutes from UTC
        var i = currentPosition;
        var n = currentPosition; // the time's last token, returned
        var currentToken = tokens[i];
        if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
        {
            BadDate("Hour number expected", input);
        }
        if (currentToken.Length > 2)
        {
            BadDate("Hour number exceeds two digits", input);
        }
        var hour = ParseInt(currentToken);
        currentToken = tokens[++i];
        if (currentToken != ":")
        {
            BadDate("Separator ':' missing after hour", input);
        }
        currentToken = tokens[++i];
        if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
        {
            BadDate("Minutes expected after hour", input);
        }
        if (currentToken.Length != 2)
        {
            BadDate("Minutes must be exactly two digits", input);
        }
        var minute = ParseInt(currentToken);
        currentToken = tokens[++i];
        var finished = false;
        if (currentToken == Eof)
        {
            // no seconds, fraction or timezone
            n = i - 1;
            finished = true;
        }
        else if (currentToken == ":")
        {
            currentToken = tokens[++i];
            if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
            {
                BadDate("Seconds expected after ':' separator after minutes", input);
            }
            if (currentToken.Length != 2)
            {
                BadDate("Seconds number must have exactly two digits (before decimal point)", input);
            }
            second = ParseInt(currentToken);
            currentToken = tokens[++i];
            if (currentToken == Eof)
            {
                // no fraction or timezone
                n = i - 1;
                finished = true;
            }
            else if (currentToken == ".")
            {
                currentToken = tokens[++i];
                if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
                {
                    BadDate("Fractional part of seconds expected after decimal point", input);
                }
                var fraction = new StringBuilder(currentToken.Substring(0, Math.Min(6, currentToken.Length)));
                while (fraction.Length < 6)
                {
                    fraction.Append('0');
                }
                microsecond = ParseInt(fraction.ToString());
                if (i < tokens.Count - 1)
                {
                    currentToken = tokens[++i];
                }
            }
        }
        if (!finished)
        {
            if (currentToken == " ")
            {
                currentToken = tokens[++i];
                if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
                {
                    // no timezone: this is the year
                    n = i - 2;
                    finished = true;
                }
            }
            if (!finished)
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[A-Za-z]+\z"))
                {
                    if (!IsTimezoneName(currentToken))
                    {
                        BadDate("Timezone name not recognised", input);
                    }
                    tz = GetTimezoneOffsetFromName(currentToken);
                    n = i;
                    finished = true;
                }
                else if (currentToken is "+" or "-")
                {
                    var sign = currentToken;
                    var tzOffsetHours = 0;
                    var tzOffsetMinutes = 0;
                    currentToken = tokens[++i];
                    if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
                    {
                        BadDate("Parsing timezone offset, number expected after '" + sign + "'", input);
                    }
                    var tLength = currentToken.Length;
                    if (tLength > 4)
                    {
                        BadDate("Timezone offset does not have the correct number of digits", input);
                    }
                    else if (tLength >= 3)
                    {
                        tzOffsetHours = ParseInt(currentToken.Substring(0, tLength - 2));
                        tzOffsetMinutes = ParseInt(currentToken.Substring(tLength - 2));
                        currentToken = tokens[++i];
                    }
                    else
                    {
                        tzOffsetHours = ParseInt(currentToken);
                        currentToken = tokens[++i];
                        if (currentToken == ":")
                        {
                            currentToken = tokens[++i];
                            if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
                            {
                                if (currentToken.Length != 2)
                                {
                                    BadDate("Parsing timezone offset, minutes must be two digits", input);
                                }
                                else
                                {
                                    tzOffsetMinutes = ParseInt(currentToken);
                                }
                                currentToken = tokens[++i];
                            }
                        }
                    }
                    if (tzOffsetMinutes > 59)
                    {
                        BadDate("Timezone offset minutes out of range", input);
                    }
                    tz = tzOffsetHours * 60 + tzOffsetMinutes;
                    if (sign == "-")
                    {
                        tz = -tz;
                    }
                    if (currentToken == Eof)
                    {
                        n = i - 1;
                        finished = true;
                    }
                    else if (currentToken == " ")
                    {
                        currentToken = tokens[++i];
                        if (System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[0-9]+\z"))
                        {
                            // this is the year
                            n = i - 2;
                            finished = true;
                        }
                    }
                    if (!finished && currentToken == "(")
                    {
                        currentToken = tokens[++i];
                        if (currentToken == " ")
                        {
                            currentToken = tokens[++i];
                        }
                        if (!System.Text.RegularExpressions.Regex.IsMatch(currentToken, @"\A[A-Za-z]+\z"))
                        {
                            BadDate("Timezone name expected after '('", input);
                        }
                        else
                        {
                            if (!IsTimezoneName(currentToken))
                            {
                                BadDate("Timezone name not recognised", input);
                            }
                            currentToken = tokens[++i];
                        }
                        if (currentToken == " ")
                        {
                            currentToken = tokens[++i];
                        }
                        if (currentToken != ")")
                        {
                            BadDate("Expected ')' after timezone name", input);
                        }
                        n = i;
                        finished = true;
                    }
                    else if (!finished)
                    {
                        BadDate("Unexpected content after timezone offset", input);
                    }
                }
                else
                {
                    BadDate("Unexpected content in time (after minutes)", input);
                }
            }
        }
        if (!finished)
        {
            throw new InvalidOperationException("Should have finished");
        }
        if (!IsValidTime(hour, minute, second, microsecond, tz))
        {
            BadDate("Time/timezone is not valid", input);
        }
        result.Add(new TimeValue(hour, minute, DateTimeValue.MakeSeconds(second, microsecond * 1000), tz));
        return n;
    }

    /// <summary>Whether a time is valid.</summary>
    /// <param name="hour">The hour (0-24).</param>
    /// <param name="minute">The minute (0-59).</param>
    /// <param name="second">The second (0-59).</param>
    /// <param name="microsecond">The microsecond (0-999999).</param>
    /// <param name="tz">The timezone, in minutes from UTC.</param>
    /// <returns>Whether it is valid.</returns>
    public static bool IsValidTime(int hour, int minute, int second, int microsecond, int tz) =>
        ((hour >= 0 && hour <= 23 && minute >= 0 && minute < 60 && second >= 0 && second < 60
          && microsecond >= 0 && microsecond < 1000000)
         || (hour == 24 && minute == 0 && second == 0 && microsecond == 0))
        && tz >= -14 * 60 && tz <= 14 * 60;

    // Java's String.trim: drops every character up to U+0020 from both ends.
    private static string JavaTrim(string s)
    {
        var start = 0;
        var end = s.Length;
        while (start < end && s[start] <= ' ')
        {
            start++;
        }
        while (end > start && s[end - 1] <= ' ')
        {
            end--;
        }
        return s.Substring(start, end - start);
    }

    private static List<string> Tokenize(string input)
    {
        var tokens = new List<string>();
        input = JavaTrim(input);
        if (input.Length == 0)
        {
            BadDate("Input is empty", input);
            return tokens;
        }
        var i = 0;
        input += (char)0;
        while (true)
        {
            var c = input[i];
            if (c == 0)
            {
                tokens.Add(Eof);
                return tokens;
            }
            if (Whitespace.IsWhite(c))
            {
                var j = i;
                while (Whitespace.IsWhite(input[j++]))
                {
                }
                tokens.Add(" ");
                i = j - 1;
            }
            else if (char.IsLetter(c))
            {
                var j = i;
                while (char.IsLetter(input[j++]))
                {
                }
                tokens.Add(input.Substring(i, j - 1 - i));
                i = j - 1;
            }
            else if (char.IsDigit(c))
            {
                var j = i;
                while (char.IsDigit(input[j++]))
                {
                }
                tokens.Add(input.Substring(i, j - 1 - i));
                i = j - 1;
            }
            else
            {
                tokens.Add(input.Substring(i, 1));
                i++;
            }
        }
    }
}
