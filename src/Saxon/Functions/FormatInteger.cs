// Ported from net/sf/saxon/functions/FormatInteger.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using System.Text;
using Saxon.Expr;
using Saxon.Expr.Number;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Regex;
using Saxon.Regex.CharClass;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;
using Saxon.Z;
using DotNetRegex = System.Text.RegularExpressions.Regex;

namespace Saxon.Functions;

/// <summary>The function <c>fn:format-integer()</c>, with two or three arguments.</summary>
internal class FormatInteger : SystemFunction, IStatefulSystemFunction
{
    private static readonly ARegularExpression BadDecimalHashPattern =
        ARegularExpression.Compile("(([\\dXx]+|\\w+)#+.*)|(#+[^\\dXx]+)", "");

    private static readonly ARegularExpression ModifierPattern =
        ARegularExpression.Compile("([co](\\(.*\\))?)?[at]?", "");

    private static readonly ARegularExpression DecimalDigitPattern =
        ARegularExpression.Compile("^((\\p{Nd}|#|[^\\p{N}\\p{L}])+?)$", "");

    private static readonly ARegularExpression NonDecimalDigitPattern =
        ARegularExpression.Compile("^(([Xx#]|[^\\p{N}\\p{L}])+?)$", "");

    // Java's String.matches("^([2-9]|[12][0-9]|3[0-6])\\^.*[xX].*$"), where "." is any character
    // but a line terminator.
    private static readonly DotNetRegex RadixPattern = new(
        "\\A(?:[2-9]|[12][0-9]|3[0-6])\\^[^\\n\\r\\u0085\\u2028\\u2029]*[xX][^\\n\\r\\u0085\\u2028\\u2029]*\\z",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly Categories.Category DecimalDigit = Categories.GetCategory("Nd")!;
    private static readonly Categories.Category UpperCaseLetter = Categories.GetCategory("Lu")!;
    private static readonly Categories.Category LowerCaseLetter = Categories.GetCategory("Ll")!;
    private static readonly Categories.Category[] OtherLetterOrNumberParts =
    [
        Categories.GetCategory("Nl")!, Categories.GetCategory("No")!,
        Categories.GetCategory("Lm")!, Categories.GetCategory("Lo")!,
    ];
    private static readonly Categories.Category OtherLetterOrNumber =
        new("NlNoLmLo", IntPredicateLambda.Of(c => Array.Exists(OtherLetterOrNumberParts, p => p.Test(c))));

    /// <summary>The start of format-integer's error messages about pictures.</summary>
    public const string Preface = "In the picture string for format-integer, ";

    private Func<IntegerValue, string>? _formatter;

    /// <inheritdoc/>
    /// <remarks>Makes the formatter now if the picture and language are literals.</remarks>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
        params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var opt = arguments[1] is Literal && (arguments.Length != 3 || arguments[2] is Literal);
        if (!opt)
        {
            return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
        }
        var config = visitor.Configuration;
        // SAXON-BUGS.md 50: the Java casts the language to a StringLiteral, which fails with
        // ClassCastException when it's the empty sequence; that means the default language.
        var language = arguments.Length == 3 && arguments[2] is StringLiteral lang
            ? lang.StringValue.StringValue
            : config.DefaultLanguage;
        var numb = config.MakeNumberer(language, null);
        var allow40 = visitor.StaticContext.PackageData.HostLanguageVersion >= 40;
        _formatter = MakeFormatter(numb, ((StringLiteral)arguments[1]).StringValue.StringValue, allow40);
        return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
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
        return DoFormatInteger(
            (IntegerValue?)arguments[0].Head(),
            (StringValue)arguments[1].Head()!,
            arguments.Length == 2 ? null : (StringValue?)arguments[2].Head(),
            context);
    }

    private StringValue DoFormatInteger(IntegerValue? num, StringValue picture, StringValue? language, IXPathContext context)
    {
        var config = context.Configuration;
        var allow40 = RetainedStaticContext.PackageData.HostLanguageVersion >= 40;
        if (num is null)
        {
            return StringValue.EmptyString;
        }
        var localFormatter = _formatter;
        if (localFormatter is null)
        {
            var languageVal = language is not null ? language.StringValue : config.DefaultLanguage;
            var numb = config.MakeNumberer(languageVal, null);
            localFormatter = MakeFormatter(numb, picture.StringValue, allow40);
        }
        return new StringValue(localFormatter(num));
    }

    private static Func<IntegerValue, string> MakeFormatter(INumberer numb, string pic, bool allow40)
    {
        if (pic.Length == 0)
        {
            throw new XPathException(Preface + "the picture cannot be empty", "FODF1310");
        }
        var hasExplicitRadix = false;
        var radix = 10;
        if (allow40 && RadixPattern.IsMatch(pic))
        {
            var hat = pic.IndexOf('^');
            radix = int.Parse(pic.Substring(0, hat), CultureInfo.InvariantCulture);
            hasExplicitRadix = true;
            pic = pic.Substring(hat + 1);
        }
        string primaryToken;
        string modifier;
        var lastSemicolon = pic.LastIndexOf(';');
        if (lastSemicolon >= 0)
        {
            primaryToken = pic.Substring(0, lastSemicolon);
            if (primaryToken.Length == 0)
            {
                throw new XPathException(Preface + "the primary format token cannot be empty", "FODF1310");
            }
            modifier = lastSemicolon < pic.Length - 1 ? pic.Substring(lastSemicolon + 1) : "";
            if (!ModifierPattern.Matches(StringView.Tidy(modifier)))
            {
                throw new XPathException(Preface + "the modifier is invalid", "FODF1310");
            }
        }
        else
        {
            primaryToken = pic;
            modifier = "";
        }

        var cardinal = modifier.StartsWith("c", StringComparison.Ordinal);
        var ordinal = modifier.StartsWith("o", StringComparison.Ordinal);
        var alphabetic = modifier.EndsWith("a", StringComparison.Ordinal);

        var leftParen = modifier.IndexOf('(');
        var rightParen = modifier.LastIndexOf(')');

        var parenthetical = leftParen < 0 ? "" : modifier.Substring(leftParen + 1, rightParen - leftParen - 1);

        var letterValue = alphabetic ? "alphabetic" : "traditional";
        var ordinalValue = ordinal ? parenthetical.Length == 0 ? "yes" : parenthetical : "";
        var cardinalValue = cardinal ? parenthetical.Length == 0 ? "yes" : parenthetical : "";

        var primary = StringView.Tidy(primaryToken);
        var isDecimalDigitPattern = false;
        if (hasExplicitRadix)
        {
            if (!NonDecimalDigitPattern.Matches(primary))
            {
                throw new XPathException(
                    Preface + "the primary format token with radix " + radix + " does not " +
                    "meet the rules for a non-decimal digit pattern", "FODF1310");
            }
            letterValue = (primary.IndexOf('X') >= 0 ? "X" : "x") + radix.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            foreach (var c in primary.CodePoints())
            {
                if (DecimalDigit.Test(c))
                {
                    isDecimalDigitPattern = true;
                    break;
                }
            }
            if (isDecimalDigitPattern && !DecimalDigitPattern.Matches(primary))
            {
                throw new XPathException(
                    Preface + "the primary format token contains a decimal digit but does not " +
                    "meet the rules for a decimal digit pattern", "FODF1310");
            }
        }
        var finalLetterValue = letterValue;
        if (isDecimalDigitPattern || hasExplicitRadix)
        {
            var picGroupFormat = GetPicSeparators(primary, hasExplicitRadix);
            var adjustedPicture = picGroupFormat.AdjustedPicture;
            return num => Sign(num) + FormatAbs(numb, num, adjustedPicture, picGroupFormat, finalLetterValue, "", ordinalValue);
        }
        var token = StringView.Tidy(primaryToken);
        return num => Sign(num) + FormatAbs(numb, num, token, null, finalLetterValue, cardinalValue, ordinalValue);
    }

    private static string Sign(IntegerValue num) => num.Signum < 0 ? "-" : "";

    // SAXON-BUGS.md 49: the Java formats num.abs().longValue(), whose low 64 bits are wrong (and
    // can be negative) for an integer of more than 63 bits. The port formats such an integer's
    // digits from its BigInteger, in the picture's digit family and grouping; a picture that
    // isn't digits gives the integer in ASCII digits, as the numberer does for numbers out of
    // its range.
    private static string FormatAbs(INumberer numb, IntegerValue num, UnicodeString picture,
        NumericGroupFormatter? groupFormatter, string letterValue, string cardinal, string ordinal)
    {
        var abs = BigInteger.Abs(num.AsBigInteger());
        if (abs <= long.MaxValue)
        {
            return numb.Format((long)abs, picture, groupFormatter, letterValue, cardinal, ordinal);
        }
        if (groupFormatter is null)
        {
            return abs.ToString(CultureInfo.InvariantCulture);
        }
        var formchar = picture.Length == 0 ? '0' : picture.CodePointAt(0);
        int[] digits;
        if (letterValue.StartsWith("x", StringComparison.OrdinalIgnoreCase))
        {
            var radix = int.Parse(letterValue.Substring(1), CultureInfo.InvariantCulture);
            const string alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
            var chars = letterValue[0] == 'X' ? alphabet.ToUpperInvariant() : alphabet;
            digits = new int[Math.Min(Math.Max(radix, 0), chars.Length)];
            for (var i = 0; i < digits.Length; i++)
            {
                digits[i] = chars[i];
            }
        }
        else
        {
            var digitValue = Alphanumeric.GetDigitValue(formchar);
            var zero = digitValue >= 0 ? formchar - digitValue : '0';
            digits = new int[10];
            for (var i = 0; i < 10; i++)
            {
                digits[i] = zero + i;
            }
        }
        var sb = new StringBuilder();
        var n = abs;
        var count = 0;
        while (n > 0)
        {
            sb.Insert(0, char.ConvertFromUtf32(digits[(int)(n % digits.Length)]));
            n /= digits.Length;
            count++;
        }
        for (var i = count; i < picture.Length32; i++)
        {
            sb.Insert(0, char.ConvertFromUtf32(digits[0]));
        }
        var result = groupFormatter.Format(sb.ToString());
        if (ordinal.Length > 0)
        {
            // The ordinal suffix depends on the last two digits only, as in English.
            var suffix = numb.Format((long)(abs % 100) + 100, StringView.Tidy("1"), null, "", "", ordinal);
            result += suffix.Substring(3);
        }
        return result;
    }

    /// <summary>Finds the grouping separators of a decimal-digit picture.</summary>
    /// <param name="picExpanded">The primary format token.</param>
    /// <param name="hasExplicitRadix">Whether the picture gave a radix (XPath 4.0).</param>
    /// <exception cref="XPathException">The picture is wrong (FODF1310).</exception>
    public static NumericGroupFormatter GetPicSeparators(UnicodeString picExpanded, bool hasExplicitRadix)
    {
        if (picExpanded is null)
        {
            throw new ArgumentNullException(nameof(picExpanded));
        }
        IntSet groupingPositions = new IntHashSet(5);
        var separatorList = new List<int>();
        var groupingPosition = 0; // number of digits to the right of a grouping separator
        var firstGroupingPos = 0; // number of digits to the right of the first grouping separator
        var lastGroupingPos = 0;
        var regularCheck = true;
        var zeroDigit = -1;

        if (BadDecimalHashPattern.Matches(picExpanded))
        {
            throw new XPathException(Preface + "the picture is not valid (it uses '#' where disallowed)", "FODF1310");
        }

        for (var i = picExpanded.Length - 1; i >= 0; i--)
        {
            var codePoint = picExpanded.CodePointAt(i);
            if (DecimalDigit.Test(codePoint))
            {
                if (zeroDigit == -1)
                {
                    zeroDigit = Alphanumeric.GetDigitFamily(codePoint);
                }
                else if (zeroDigit != Alphanumeric.GetDigitFamily(codePoint))
                {
                    throw new XPathException(
                        Preface + "the picture mixes digits from different digit families", "FODF1310");
                }
                groupingPosition++;
            }
            else if (UpperCaseLetter.Test(codePoint) || LowerCaseLetter.Test(codePoint))
            {
                if (!hasExplicitRadix)
                {
                    continue;
                }
                if (codePoint is 'x' or 'X')
                {
                    if (zeroDigit == -1)
                    {
                        zeroDigit = codePoint;
                    }
                    else if (zeroDigit != codePoint)
                    {
                        throw new XPathException(
                            Preface + "the picture mixes upper-case and lower-case non-decimal digits", "FODF1310");
                    }
                }
                else
                {
                    throw new XPathException(
                        Preface + "non-decimal digits must be indicated by 'x' or 'X'", "FODF1310");
                }
                groupingPosition++;
            }
            else if (OtherLetterOrNumber.Test(codePoint))
            {
                // letter numbers, other numbers, modifier letters and other letters are ignored
            }
            else
            {
                if (i == picExpanded.Length - 1)
                {
                    throw new XPathException(Preface + "the picture cannot end with a separator", "FODF1310");
                }
                if (codePoint == '#')
                {
                    groupingPosition++;
                    if (i != 0)
                    {
                        var previous = picExpanded.CodePointAt(i - 1);
                        if (DecimalDigit.Test(previous) || UpperCaseLetter.Test(previous) ||
                            LowerCaseLetter.Test(previous) || OtherLetterOrNumber.Test(previous))
                        {
                            throw new XPathException(
                                Preface + "the picture cannot contain alphanumeric character(s) before character '#'", "FODF1310");
                        }
                    }
                }
                else
                {
                    var added = groupingPositions.Add(groupingPosition);
                    if (!added)
                    {
                        throw new XPathException(Preface + "the picture contains consecutive separators", "FODF1310");
                    }
                    separatorList.Add(codePoint);
                    if (groupingPositions.Size == 1)
                    {
                        firstGroupingPos = groupingPosition;
                    }
                    else
                    {
                        if (groupingPosition != firstGroupingPos * groupingPositions.Size)
                        {
                            regularCheck = false;
                        }
                        if (separatorList[0] != codePoint)
                        {
                            regularCheck = false;
                        }
                    }
                    if (i == 0)
                    {
                        throw new XPathException(Preface + "the picture cannot begin with a separator", "FODF1310");
                    }
                    lastGroupingPos = groupingPosition;
                }
            }
        }
        if (regularCheck && groupingPositions.Size >= 1 &&
            picExpanded.Length - lastGroupingPos - groupingPositions.Size > firstGroupingPos)
        {
            regularCheck = false;
        }
        var adjustedPic = ExtractSeparators(picExpanded);
        if (groupingPositions.IsEmpty)
        {
            return new RegularGroupFormatter(0, "", adjustedPic);
        }
        if (regularCheck)
        {
            return separatorList.Count == 0
                ? new RegularGroupFormatter(0, "", adjustedPic)
                : new RegularGroupFormatter(firstGroupingPos, char.ConvertFromUtf32(separatorList[0]), adjustedPic);
        }
        return new IrregularGroupFormatter(groupingPositions, separatorList, adjustedPic);
    }

    // The letters and digits of a picture (the Java also takes the grouping positions, which it ignores).
    private static UnicodeString ExtractSeparators(UnicodeString arr)
    {
        var tb = TwineBuilder.Make(arr.Length32);
        foreach (var c in arr.CodePoints())
        {
            if (NumberFormatter.IsLetterOrDigit(c))
            {
                tb = tb.Append(c);
            }
        }
        return tb.ToUnicodeString();
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        var fi2 = (FormatInteger)MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        fi2._formatter = _formatter;
        return fi2;
    }
}
