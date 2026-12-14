// Ported from net/sf/saxon/expr/number/AbstractNumberer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Lib;
using Saxon.Regex.CharClass;
using Saxon.Str;

namespace Saxon.Expr.Number;

/// <summary>
/// The base of the numberers: formats numbers as digits, letters, Roman numerals and the other
/// numbering sequences that don't depend on the language; a subclass gives the words.
/// </summary>
/// <remarks>
/// Java's <c>String.toUpperCase()</c> and <c>toLowerCase()</c> use the JVM's default locale;
/// the port uses the invariant culture, so the result doesn't depend on the machine.
/// </remarks>
internal abstract class AbstractNumberer : INumberer
{
    private static readonly Categories.Category Letters = Categories.GetCategory("L")!;
    private static readonly Categories.Category DecimalDigits = Categories.GetCategory("Nd")!;

    /// <summary>Words in upper case.</summary>
    public const int UpperCase = 0;

    /// <summary>Words in lower case.</summary>
    public const int LowerCase = 1;

    /// <summary>Words in title case.</summary>
    public const int TitleCase = 2;

    // The first radix digits (the Java's Arrays.copyOf; the radix is from 2 to 36).
    private static int[] CopyOf(int[] alphabet, int radix)
    {
        var digits = new int[Math.Min(Math.Max(radix, 0), alphabet.Length)];
        Array.Copy(alphabet, digits, digits.Length);
        return digits;
    }

    private static readonly int[] LowerCaseAlphabet = StringTool.Expand(new Twine8("0123456789abcdefghijklmnopqrstuvwxyz"));
    private static readonly int[] UpperCaseAlphabet = StringTool.Expand(new Twine8("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"));

    /// <summary>The digits 0 to 9.</summary>
    protected static readonly int[] WesternDigits = ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9'];

    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string LatinUpper =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string LatinLower =
        "abcdefghijklmnopqrstuvwxyz";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string GreekUpper =
        "\u0391\u0392\u0393\u0394\u0395\u0396\u0397\u0398\u0399\u039a\u039b\u039c\u039d\u039e\u039f\u03a0\u03a1\u03a2\u03a3\u03a4\u03a5\u03a6\u03a7\u03a8\u03a9";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string GreekLower =
        "\u03b1\u03b2\u03b3\u03b4\u03b5\u03b6\u03b7\u03b8\u03b9\u03ba\u03bb\u03bc\u03bd\u03be\u03bf\u03c0\u03c1\u03c2\u03c3\u03c4\u03c5\u03c6\u03c7\u03c8\u03c9";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string CyrillicUpper =
        "\u0410\u0411\u0412\u0413\u0414\u0415\u0416\u0417\u0418\u041a\u041b\u041c\u041d\u041e\u041f\u0420\u0421\u0421\u0423\u0424\u0425\u0426\u0427\u0428\u0429\u042b\u042d\u042e\u042f";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string CyrillicLower =
        "\u0430\u0431\u0432\u0433\u0434\u0435\u0436\u0437\u0438\u043a\u043b\u043c\u043d\u043e\u043f\u0440\u0441\u0441\u0443\u0444\u0445\u0446\u0447\u0448\u0449\u044b\u044d\u044e\u044f";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string Hebrew =
        "\u05d0\u05d1\u05d2\u05d3\u05d4\u05d5\u05d6\u05d7\u05d8\u05d9\u05db\u05dc\u05de\u05e0\u05e1\u05e2\u05e4\u05e6\u05e7\u05e8\u05e9\u05ea";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string HiraganaA =
        "\u3042\u3044\u3046\u3048\u304a\u304b\u304d\u304f\u3051\u3053\u3055\u3057\u3059\u305b\u305d\u305f\u3061\u3064\u3066\u3068\u306a\u306b\u306c\u306d\u306e\u306f\u3072\u3075\u3078\u307b\u307e\u307f\u3080\u3081\u3082\u3084\u3086\u3088\u3089\u308a\u308b\u308c\u308d\u308f\u3092\u3093";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string KatakanaA =
        "\u30a2\u30a4\u30a6\u30a8\u30aa\u30ab\u30ad\u30af\u30b1\u30b3\u30b5\u30b7\u30b9\u30bb\u30bd\u30bf\u30c1\u30c4\u30c6\u30c8\u30ca\u30cb\u30cc\u30cd\u30ce\u30cf\u30d2\u30d5\u30d8\u30db\u30de\u30df\u30e0\u30e1\u30e2\u30e4\u30e6\u30e8\u30e9\u30ea\u30eb\u30ec\u30ed\u30ef\u30f2\u30f3";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string HiraganaI =
        "\u3044\u308d\u306f\u306b\u307b\u3078\u3068\u3061\u308a\u306c\u308b\u3092\u308f\u304b\u3088\u305f\u308c\u305d\u3064\u306d\u306a\u3089\u3080\u3046\u3090\u306e\u304a\u304f\u3084\u307e\u3051\u3075\u3053\u3048\u3066\u3042\u3055\u304d\u3086\u3081\u307f\u3057\u3091\u3072\u3082\u305b\u3059";
    /// <summary>An alphabet for numbering.</summary>
    protected static readonly string KatakanaI =
        "\u30a4\u30ed\u30cf\u30cb\u30db\u30d8\u30c8\u30c1\u30ea\u30cc\u30eb\u30f2\u30ef\u30ab\u30e8\u30bf\u30ec\u30bd\u30c4\u30cd\u30ca\u30e9\u30e0\u30a6\u30f0\u30ce\u30aa\u30af\u30e4\u30de\u30b1\u30d5\u30b3\u30a8\u30c6\u30a2\u30b5\u30ad\u30e6\u30e1\u30df\u30b7\u30f1\u30d2\u30e2\u30bb\u30b9";

    /// <inheritdoc/>
    public abstract CultureInfo? DefaultedLocale { get; }

    /// <inheritdoc/>
    public string? Country { get; set; }

    /// <summary>The language, or null.</summary>
    public virtual string? Language { get; set; }

    /// <inheritdoc/>
    public string Format(long number, UnicodeString? picture, int groupSize, string groupSeparator,
        string? letterValue, string? cardinal, string? ordinal) =>
        Format(number, picture,
            new RegularGroupFormatter(groupSize, groupSeparator, EmptyUnicodeString.Instance),
            letterValue, cardinal, ordinal);

    private static string Str(long n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Cp(int codePoint) => char.ConvertFromUtf32(codePoint);

    /// <inheritdoc/>
    public virtual string Format(long number, UnicodeString? picture, NumericGroupFormatter? numGroupFormatter,
        string? letterValue, string? cardinal, string? ordinal)
    {
        var digits = WesternDigits;
        if (letterValue is not null && letterValue.StartsWith("x", StringComparison.Ordinal))
        {
            var radix = int.Parse(letterValue.Substring(1), CultureInfo.InvariantCulture);
            digits = CopyOf(LowerCaseAlphabet, radix);
        }
        else if (letterValue is not null && letterValue.StartsWith("X", StringComparison.Ordinal))
        {
            var radix = int.Parse(letterValue.Substring(1), CultureInfo.InvariantCulture);
            digits = CopyOf(UpperCaseAlphabet, radix);
        }

        if (number < 0)
        {
            return Str(number);
        }
        if (picture is null || picture.Length == 0)
        {
            return Str(number);
        }
        var pictureLength = picture.Length32;
        var sb = new StringBuilder(16);
        var formchar = picture.CodePointAt(0);
        if (formchar is 'X' or 'x')
        {
            formchar = '0';
        }

        switch (formchar)
        {
            case '0':
            case '1':
                sb.Append(ToRadical(number, digits, pictureLength, numGroupFormatter));
                if (!string.IsNullOrEmpty(ordinal))
                {
                    sb.Append(OrdinalSuffix(ordinal!, number));
                }
                break;

            case 'A':
                return number == 0 ? "0" : ToAlphaSequence(number, LatinUpper);

            case 'a':
                return number == 0 ? "0" : ToAlphaSequence(number, LatinLower);

            case 'w':
            case 'W':
                int wordCase;
                if (pictureLength == 1)
                {
                    wordCase = formchar == 'W' ? UpperCase : LowerCase;
                }
                else
                {
                    // includes cases like "ww" or "Wz". The action here is conformant, but it's not clear what's best
                    wordCase = TitleCase;
                }
                return !string.IsNullOrEmpty(ordinal)
                    ? ToOrdinalWords(ordinal!, number, wordCase)
                    : ToWords(cardinal, number, wordCase);

            case 'i':
                if (number == 0)
                {
                    return "0";
                }
                if (string.IsNullOrEmpty(letterValue) || letterValue == "traditional")
                {
                    return ToRoman(number);
                }
                AlphaDefault(number, 'i', sb);
                break;

            case 'I':
                if (number == 0)
                {
                    return "0";
                }
                if (string.IsNullOrEmpty(letterValue) || letterValue == "traditional")
                {
                    return ToRoman(number).ToUpperInvariant();
                }
                AlphaDefault(number, 'I', sb);
                break;

            case '\u2460':
                // circled digits
                if (number == 0)
                {
                    return Cp(0x24EA);
                }
                if (number is > 20 and <= 35)
                {
                    return Cp((int)(0x3251 + number - 21));
                }
                if (number is > 35 and <= 50)
                {
                    return Cp((int)(0x32B1 + number - 36));
                }
                if (number > 50)
                {
                    return Str(number);
                }
                return Cp((int)(0x2460 + number - 1));

            case '\u2474':
                // parenthesized digits
                if (number == 0 || number > 20)
                {
                    return Str(number);
                }
                return Cp((int)(0x2474 + number - 1));

            case '\u2488':
                // digit full stop
                if (number == 0)
                {
                    return "\uD83C\uDD00";
                }
                if (number > 20)
                {
                    return Str(number);
                }
                return Cp((int)(0x2488 + number - 1));

            case '\u2776':
                // dingbat negative circled digits
                if (number == 0)
                {
                    return Cp(0x24FF);
                }
                if (number is > 10 and <= 20)
                {
                    return Cp((int)(0x24EB + number - 11));
                }
                if (number > 20)
                {
                    return Str(number);
                }
                return Cp((int)(0x2776 + number - 1));

            case '\u2780':
                // double circled sans-serif digits
                if (number == 0)
                {
                    return "\uD83C\uDD0B";
                }
                if (number > 10)
                {
                    return Str(number);
                }
                return Cp((int)(0x2780 + number - 1));

            case '\u24F5':
                // double circled digits
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp((int)(0x24F5 + number - 1));

            case '\u278A':
                // dingbat negative circled sans-serif digits
                if (number == 0)
                {
                    return "\uD83C\uDD0C";
                }
                if (number > 10)
                {
                    return Str(number);
                }
                return Cp((int)(0x278A + number - 1));

            case '\u3220':
                // parenthesized ideograph
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp((int)(0x3220 + number - 1));

            case '\u3280':
                // circled ideograph
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp((int)(0x3280 + number - 1));

            case 65799:
                // aegean number
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp(65799 + (int)number - 1);

            case 69216:
                // rumi digit
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp(69216 + (int)number - 1);

            case 69714:
                // brahmi digit
                if (number == 0 || number > 10)
                {
                    return Str(number);
                }
                return Cp(69714 + (int)number - 1);

            case 119648:
                // counting rod unit digit
                if (number == 0 || number >= 10)
                {
                    return Str(number);
                }
                return Cp(119648 + (int)number - 1);

            case 127234:
                // digit one comma
                if (number == 0)
                {
                    return Cp(127233);
                }
                if (number >= 10)
                {
                    return Str(number);
                }
                return Cp(127234 + (int)number - 1);

            case '\u0391':
                return number == 0 ? "0" : ToAlphaSequence(number, GreekUpper);

            case '\u03b1':
                return number == 0 ? "0" : ToAlphaSequence(number, GreekLower);

            case '\u0410':
                return number == 0 ? "0" : ToAlphaSequence(number, CyrillicUpper);

            case '\u0430':
                return number == 0 ? "0" : ToAlphaSequence(number, CyrillicLower);

            case '\u05d0':
                return number == 0 ? "0" : ToAlphaSequence(number, Hebrew);

            case '\u3042':
                return number == 0 ? "0" : ToAlphaSequence(number, HiraganaA);

            case '\u30a2':
                return number == 0 ? "0" : ToAlphaSequence(number, KatakanaA);

            case '\u3044':
                return number == 0 ? "0" : ToAlphaSequence(number, HiraganaI);

            case '\u30a4':
                return number == 0 ? "0" : ToAlphaSequence(number, KatakanaI);

            case '\u4e00':
                return ToJapanese(number);

            default:
                var digitValue = Alphanumeric.GetDigitValue(formchar);
                if (digitValue >= 0)
                {
                    var zero = formchar - digitValue;
                    digits = new int[10];
                    for (var z = 0; z <= 9; z++)
                    {
                        digits[z] = zero + z;
                    }
                    return ToRadical(number, digits, pictureLength, numGroupFormatter);
                }
                if (formchar < '\u1100' && Letters.Test(formchar) && number > 0)
                {
                    AlphaDefault(number, (char)formchar, sb);
                }
                else
                {
                    // fallback to western numbering
                    sb.Append(ToRadical(number, WesternDigits, pictureLength, numGroupFormatter));
                    if (!string.IsNullOrEmpty(ordinal))
                    {
                        sb.Append(OrdinalSuffix(ordinal!, number));
                    }
                }
                break;
        }
        return sb.ToString();
    }

    /// <summary>The suffix for an ordinal number, such as "th" (none by default).</summary>
    /// <param name="ordinalParam">The ordinal modifier's parameter.</param>
    /// <param name="number">The number.</param>
    protected virtual string OrdinalSuffix(string ordinalParam, long number) => "";

    /// <summary>Appends a number in the letters from a given one up to the last of its contiguous run.</summary>
    /// <param name="number">The number.</param>
    /// <param name="formchar">The first letter.</param>
    /// <param name="sb">The result.</param>
    protected virtual void AlphaDefault(long number, char formchar, StringBuilder sb)
    {
        if (sb is null)
        {
            throw new ArgumentNullException(nameof(sb));
        }
        int min = formchar;
        int max = formchar;
        // use the contiguous range of letters starting with the specified one
        while (IsLetterOrDigit((char)(max + 1)))
        {
            max++;
        }
        sb.Append(ToAlpha(number, min, max));
    }

    // Java's Character.isLetterOrDigit(char): a letter or a decimal digit.
    private static bool IsLetterOrDigit(char c) => Letters.Test(c) || DecimalDigits.Test(c);

    /// <summary>A number in the letters from min to max, as a, b, …, z, aa, ab, ….</summary>
    /// <param name="number">The number.</param>
    /// <param name="min">The first letter.</param>
    /// <param name="max">The last letter.</param>
    protected virtual string ToAlpha(long number, int min, int max)
    {
        if (number <= 0)
        {
            return Str(number);
        }
        var range = max - min + 1;
        var last = (char)(((number - 1) % range) + min);
        if (number > range)
        {
            return ToAlpha((number - 1) / range, min, max) + last;
        }
        return last.ToString();
    }

    /// <summary>A number in the letters of an alphabet, as a, b, …, z, aa, ab, ….</summary>
    /// <param name="number">The number.</param>
    /// <param name="alphabet">The alphabet.</param>
    protected virtual string ToAlphaSequence(long number, string alphabet)
    {
        if (alphabet is null)
        {
            throw new ArgumentNullException(nameof(alphabet));
        }
        if (number <= 0)
        {
            return Str(number);
        }
        var range = alphabet.Length;
        var last = alphabet[(int)((number - 1) % range)];
        if (number > range)
        {
            return ToAlphaSequence((number - 1) / range, alphabet) + last;
        }
        return last.ToString();
    }

    private static string ToRadical(long number, int[] digits, int pictureLength, NumericGroupFormatter? numGroupFormatter)
    {
        var temp = ConvertDigitSystem(number, digits, pictureLength);
        return numGroupFormatter is null ? temp : numGroupFormatter.Format(temp);
    }

    /// <summary>A number in a digit system, padded with its zero to a length.</summary>
    /// <param name="number">The number.</param>
    /// <param name="digits">The digits, from zero; their count is the radix.</param>
    /// <param name="requiredLength">The minimum number of digits.</param>
    public static string ConvertDigitSystem(long number, int[] digits, int requiredLength)
    {
        if (digits is null)
        {
            throw new ArgumentNullException(nameof(digits));
        }
        var temp = new StringBuilder(16);
        var @base = digits.Length;
        var s = new StringBuilder(16);
        var n = number;
        var count = 0;
        while (n > 0)
        {
            var digit = digits[(int)(n % @base)];
            StringTool.PrependWideChar(s, digit);
            count++;
            n /= @base;
        }
        for (var i = 0; i < requiredLength - count; i++)
        {
            temp.Append(Cp(digits[0]));
        }
        temp.Append(s);
        return temp.ToString();
    }

    /// <summary>A number in lower-case Roman numerals, or in digits if it isn't 1 to 9999.</summary>
    /// <param name="n">The number.</param>
    public static string ToRoman(long n)
    {
        if (n is <= 0 or > 9999)
        {
            return Str(n);
        }
        return RomanThousands[(int)n / 1000] +
               RomanHundreds[(int)n / 100 % 10] +
               RomanTens[(int)n / 10 % 10] +
               RomanUnits[(int)n % 10];
    }

    // Roman numbers beyond 4000 use overlining and other conventions which we won't
    // attempt to reproduce. We'll go high enough to handle present-day Gregorian years.
    private static readonly string[] RomanThousands =
        ["", "m", "mm", "mmm", "mmmm", "mmmmm", "mmmmmm", "mmmmmmm", "mmmmmmmm", "mmmmmmmmm"];

    private static readonly string[] RomanHundreds =
        ["", "c", "cc", "ccc", "cd", "d", "dc", "dcc", "dccc", "cm"];

    private static readonly string[] RomanTens =
        ["", "x", "xx", "xxx", "xl", "l", "lx", "lxx", "lxxx", "xc"];

    private static readonly string[] RomanUnits =
        ["", "i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix"];

    /// <summary>A number in Japanese numerals, or in digits above 9999.</summary>
    /// <param name="number">The number.</param>
    public virtual string ToJapanese(long number)
    {
        var fsb = new StringBuilder(16);
        if (number == 0)
        {
            fsb.Append(Cp(0x3007));
        }
        else if (number <= 9999)
        {
            ToJapanese((int)number, fsb, false);
        }
        else
        {
            fsb.Append(Str(number));
        }
        return fsb.ToString();
    }

    private static void ToJapanese(int nr, StringBuilder fsb, bool isInitial)
    {
        if (nr == 0)
        {
            // no action (not used at top level)
        }
        else if (nr <= 9)
        {
            if (!(nr == 1 && isInitial))
            {
                fsb.Append(Cp(KanjiDigits[nr]));
            }
        }
        else if (nr == 10)
        {
            fsb.Append(Cp(0x5341));
        }
        else if (nr <= 99)
        {
            ToJapanese(nr / 10, fsb, true);
            fsb.Append(Cp(0x5341));
            ToJapanese(nr % 10, fsb, false);
        }
        else if (nr <= 999)
        {
            ToJapanese(nr / 100, fsb, true);
            fsb.Append(Cp(0x767e));
            ToJapanese(nr % 100, fsb, false);
        }
        else if (nr <= 9999)
        {
            ToJapanese(nr / 1000, fsb, true);
            fsb.Append(Cp(0x5343));
            ToJapanese(nr % 1000, fsb, false);
        }
    }

    private static readonly int[] KanjiDigits =
        [0x3007, 0x4e00, 0x4e8c, 0x4e09, 0x56db, 0x4e94, 0x516d, 0x4e03, 0x516b, 0x4e5d];

    /// <summary>A number in words, in title case.</summary>
    /// <param name="cardinal">The cardinal modifier's parameter, or null.</param>
    /// <param name="number">The number.</param>
    public abstract string ToWords(string? cardinal, long number);

    /// <summary>A number in words, in a given case.</summary>
    /// <param name="cardinal">The cardinal modifier's parameter, or null.</param>
    /// <param name="number">The number.</param>
    /// <param name="wordCase"><see cref="UpperCase"/>, <see cref="LowerCase"/> or <see cref="TitleCase"/>.</param>
    public virtual string ToWords(string? cardinal, long number, int wordCase)
    {
        var s = number == 0 ? Zero() : ToWords(cardinal, number);
        return wordCase switch
        {
            UpperCase => s.ToUpperInvariant(),
            LowerCase => s.ToLowerInvariant(),
            _ => ToTitleCase(s),
        };
    }

    /// <summary>Words in title case (as they are, by default).</summary>
    /// <param name="s">The words.</param>
    public virtual string ToTitleCase(string s) => s;

    /// <summary>The word for zero.</summary>
    public virtual string Zero() => "Zero";

    /// <summary>A number in ordinal words, such as "Twenty-First".</summary>
    /// <param name="ordinalParam">The ordinal modifier's parameter.</param>
    /// <param name="number">The number.</param>
    /// <param name="wordCase"><see cref="UpperCase"/>, <see cref="LowerCase"/> or <see cref="TitleCase"/>.</param>
    public abstract string ToOrdinalWords(string ordinalParam, long number, int wordCase);

    /// <inheritdoc/>
    public abstract string MonthName(int month, int minWidth, int maxWidth);

    /// <inheritdoc/>
    public abstract string DayName(int day, int minWidth, int maxWidth);

    /// <inheritdoc/>
    public virtual string HalfDayName(int minutes, int minWidth, int maxWidth)
    {
        string s;
        if (minutes == 0 && maxWidth >= 8 && Country == "gb")
        {
            s = "Midnight";
        }
        else if (minutes < 12 * 60)
        {
            s = maxWidth switch
            {
                1 => "A",
                2 or 3 => "Am",
                _ => "A.M.",
            };
        }
        else if (minutes == 12 * 60 && maxWidth >= 8 && Country == "gb")
        {
            s = "Noon";
        }
        else
        {
            s = maxWidth switch
            {
                1 => "P",
                2 or 3 => "Pm",
                _ => "P.M.",
            };
        }
        return s;
    }

    /// <inheritdoc/>
    public virtual string GetOrdinalSuffixForDateTime(string component) => "yes";

    /// <inheritdoc/>
    public virtual string GetEraName(int year) => year > 0 ? "AD" : "BC";

    /// <inheritdoc/>
    public virtual string GetCalendarName(string code) => code == "AD" ? "Gregorian" : code;
}
