// Ported from net/sf/saxon/functions/FormatNumber.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Expr;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:format-number()</c>, with two or three arguments.</summary>
/// <remarks>
/// The Java's <c>@CSharpReplaceBody</c> annotations, which give Saxonica's .NET build its own
/// <c>adjustToDecimal</c> and sub-picture class, are hints, not code to port: the port keeps the
/// Java's code, so the results are the Java's.
/// </remarks>
internal class FormatNumber : SystemFunction, IStatefulSystemFunction
{
    private StructuredQName? _decimalFormatName; // null for the default format
    private UnicodeString? _picture;
    private DecimalSymbols? _decimalSymbols;
    private SubPicture?[]? _subPictures;

    /// <inheritdoc/>
    /// <remarks>Analyses the picture now if it and the decimal format's name are literals; gives null.</remarks>
    /// <exception cref="XPathException">The decimal format isn't known (FODF1280) or the picture is wrong (FODF1310).</exception>
    public override Expression? FixArguments(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[1] is Literal &&
            (arguments.Length == 2 || arguments[2] is StringLiteral || Literal.IsEmptySequence(arguments[2])))
        {
            var dfm = RetainedStaticContext.DecimalFormatManager!;
            // As in the Java, a picture that's a literal but not a string fails here.
            _picture = ((StringLiteral)arguments[1]).StringValue.Content;
            if (arguments.Length == 3)
            {
                if (arguments[2] is StringLiteral nameLiteral)
                {
                    try
                    {
                        var lexicalName = nameLiteral.StringValue.StringValue;
                        _decimalFormatName = StructuredQName.FromLexicalQName(lexicalName, false,
                            StructuredQName.Qupl, RetainedStaticContext);
                    }
                    catch (XPathException e)
                    {
                        throw new XPathException("Invalid decimal format name. " + e.Message, "FODF1280");
                    }
                }
                else
                {
                    _decimalFormatName = null;
                }
            }
            if (_decimalFormatName is null)
            {
                _decimalSymbols = dfm.DefaultDecimalFormat;
            }
            else
            {
                _decimalSymbols = dfm.GetNamedDecimalFormat(_decimalFormatName) ??
                                  throw new XPathException(
                                      "Decimal format " + _decimalFormatName.DisplayName + " has not been defined", "FODF1280");
            }
            _subPictures = GetSubPictures(_picture, _decimalSymbols);
        }
        return null;
    }

    private static SubPicture?[] GetSubPictures(UnicodeString picture, DecimalSymbols dfs)
    {
        var pics = new SubPicture?[2];
        if (picture.Length == 0)
        {
            throw new XPathException("format-number() picture is zero-length", "FODF1310");
        }
        var patternSeparator = dfs.GetMarker(DecimalProperty.PatternSeparator);
        var split = picture.IndexOf(patternSeparator);
        if (split < 0)
        {
            pics[0] = new SubPicture(picture, dfs);
            pics[1] = null;
        }
        else
        {
            var p0 = picture.Substring(0, split);
            if (p0.Length == 0)
            {
                Grumble("first sub-picture is zero-length");
            }
            pics[0] = new SubPicture(p0, dfs);
            var p1 = picture.Substring(split + 1);
            if (p1.Length == 0)
            {
                Grumble("second sub-picture is zero-length");
            }
            if (p1.IndexOf(patternSeparator) >= 0)
            {
                Grumble("more than one pattern separator");
            }
            pics[1] = new SubPicture(p1, dfs);
        }
        return pics;
    }

    private static UnicodeString DoFormatNumber(NumericValue number, SubPicture?[] subPictures, DecimalSymbols dfs)
    {
        var absN = number;
        SubPicture pic;
        UnicodeString minusSign = EmptyUnicodeString.Instance;
        var signum = number.Signum;
        if (signum == 0 && number.IsNegativeZero)
        {
            signum = -1;
        }
        if (signum < 0)
        {
            absN = number.Negate();
            if (subPictures[1] is null)
            {
                pic = subPictures[0]!;
                minusSign = dfs.GetProperty(DecimalProperty.MinusSign);
            }
            else
            {
                pic = subPictures[1]!;
            }
        }
        else
        {
            pic = subPictures[0]!;
        }
        return pic.Format(absN, dfs, minusSign);
    }

    private static void Grumble(string s) => throw new XPathException("format-number picture: " + s, "FODF1310");

    /// <summary>
    /// The decimal to format for a double or float: its shortest decimal form, or a nearby
    /// rounder decimal (with five zeros or nines replaced) that converts back to the same value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="precision">1 for a float, 2 for a double.</param>
    public static BigDecimal AdjustToDecimal(double value, int precision)
    {
        var zeros = precision == 1 ? "00000" : "000000000";
        var nines = precision == 1 ? "99999" : "999999999";
        var initial = BigDecimal.ValueOf(value);
        BigDecimal? trial = null;
        var fsb = new StringBuilder(16);
        BigDecimalValue.DecimalToString(initial, fsb);
        var s = fsb.ToString();
        var start = s[0] == '-' ? 1 : 0;
        var p = s.IndexOf('.');
        var i = s.LastIndexOf(zeros, StringComparison.Ordinal);
        if (i > 0)
        {
            if (p < 0 || i < p)
            {
                // we're in the integer part
                // try replacing all following digits with zeros and seeing if we get the same double back
                var sb = new StringBuilder(s.Length);
                sb.Append(s, 0, i);
                for (var n = i; n < s.Length; n++)
                {
                    sb.Append(s[n] == '.' ? '.' : '0');
                }
                trial = BigDecimal.Parse(sb.ToString());
            }
            else
            {
                // we're in the fractional part
                // try truncating the number before the zeros and seeing if we get the same double back
                trial = BigDecimal.Parse(s.Substring(0, i));
            }
        }
        else
        {
            i = s.IndexOf(nines, StringComparison.Ordinal);
            if (i >= 0)
            {
                if (i == start)
                {
                    // number starts with 99999... or -99999. Try rounding up to 100000.. or -100000...
                    var sb = new StringBuilder(s.Length + 1);
                    if (start == 1)
                    {
                        sb.Append('-');
                    }
                    sb.Append('1');
                    for (var n = start; n < s.Length; n++)
                    {
                        sb.Append(s[n] == '.' ? '.' : '0');
                    }
                    trial = BigDecimal.Parse(sb.ToString());
                }
                else
                {
                    // try rounding up
                    while (i >= 0 && (s[i] == '9' || s[i] == '.'))
                    {
                        i--;
                    }
                    if (i < 0 || s[i] == '-')
                    {
                        return initial; // can't happen: we've already handled numbers starting 99999..
                    }
                    if (p < 0 || i < p)
                    {
                        // we're in the integer part
                        var sb = new StringBuilder(s.Length);
                        sb.Append(s, 0, i);
                        sb.Append((char)(s[i] + 1));
                        for (var n = i; n < s.Length; n++)
                        {
                            sb.Append(s[n] == '.' ? '.' : '0');
                        }
                        trial = BigDecimal.Parse(sb.ToString());
                    }
                    else
                    {
                        // we're in the fractional part - can ignore following digits
                        var s2 = s.Substring(0, i) + (char)(s[i] + 1);
                        trial = BigDecimal.Parse(s2);
                    }
                }
            }
        }
        if (trial is not null &&
            (precision == 1
                ? JavaNumbers.ParseFloat(trial.ToString()) == (float)value
                : trial.ToDouble() == value))
        {
            return trial;
        }
        return initial;
    }

    private static bool IsInDigitFamily(int ch, int zeroDigit) => ch >= zeroDigit && ch < zeroDigit + 10;

    /// <summary>One sub-picture (for positive or negative numbers) of a <c>format-number</c> picture.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "As in the Java, where it's public.")]
    public class SubPicture
    {
        private readonly int _minWholePartSize;
        private readonly int _maxWholePartSize;
        private readonly int _minFractionPartSize;
        private readonly int _maxFractionPartSize;
        private readonly int _minExponentSize;
        private readonly int _scalingFactor;
        private readonly bool _isPercent;
        private readonly bool _isPerMille;
        private readonly UnicodeString _prefix;
        private readonly UnicodeString _suffix;
        private readonly int[]? _wholePartGroupingPositions;
        private readonly int[]? _fractionalPartGroupingPositions;
        private readonly bool _regular;

        /// <summary>Analyses a sub-picture.</summary>
        /// <param name="pic">The sub-picture.</param>
        /// <param name="dfs">The decimal format.</param>
        /// <exception cref="XPathException">The sub-picture is wrong (FODF1310).</exception>
        public SubPicture(UnicodeString pic, DecimalSymbols dfs)
        {
            if (pic is null)
            {
                throw new ArgumentNullException(nameof(pic));
            }
            if (dfs is null)
            {
                throw new ArgumentNullException(nameof(dfs));
            }
            var percentMarker = dfs.GetMarker(DecimalProperty.PercentMarker);
            var perMilleMarker = dfs.GetMarker(DecimalProperty.PerMilleMarker);
            var decimalMarker = dfs.GetMarker(DecimalProperty.DecimalSeparatorMarker);
            var groupingMarker = dfs.GetMarker(DecimalProperty.GroupingSeparatorMarker);
            var digitSign = dfs.GetMarker(DecimalProperty.Digit);
            var zeroDigit = dfs.GetMarker(DecimalProperty.ZeroDigit);
            var exponentSeparator = dfs.GetMarker(DecimalProperty.ExponentSeparatorMarker);

            var prefixBuilder = TwineBuilder.Make(8);
            var suffixBuilder = TwineBuilder.Make(8);
            List<int>? wholePartPositions = null;
            List<int>? fractionalPartPositions = null;
            var foundDigit = false;
            var foundDecimalMarker = false;
            var foundExponentMarker = false;
            var foundExponentMarker2 = false;
            foreach (var ch in pic.CodePoints())
            {
                if (ch == digitSign || ch == zeroDigit || IsInDigitFamily(ch, zeroDigit))
                {
                    foundDigit = true;
                    break;
                }
            }
            if (!foundDigit)
            {
                Grumble("subpicture contains no digit or zero-digit sign");
            }

            var phase = 0;
            // phase = 0: passive characters at start
            // phase = 1: digit signs in whole part
            // phase = 2: zero-digit signs in whole part
            // phase = 3: zero-digit signs in fractional part
            // phase = 4: digit signs in fractional part
            // phase = 5: zero-digit signs in exponent part
            // phase = 6: passive characters at end
            foreach (var c in pic.CodePoints())
            {
                if (c == percentMarker || c == perMilleMarker)
                {
                    if (_isPercent || _isPerMille)
                    {
                        Grumble("Cannot have more than one percent or per-mille character in a sub-picture");
                    }
                    _isPercent = c == percentMarker;
                    _isPerMille = c == perMilleMarker;
                    var rendition = _isPercent
                        ? dfs.GetProperty(DecimalProperty.PercentRendition)
                        : dfs.GetProperty(DecimalProperty.PerMilleRendition);
                    if (phase == 0)
                    {
                        prefixBuilder = prefixBuilder.Append(rendition);
                    }
                    else
                    {
                        if (phase != 6 && foundExponentMarker)
                        {
                            Grumble("Cannot have exponent-separator as well as percent or per-mille character in a sub-picture");
                        }
                        phase = 6;
                        suffixBuilder = suffixBuilder.Append(rendition);
                    }
                }
                else if (c == digitSign)
                {
                    switch (phase)
                    {
                        case 0:
                        case 1:
                            phase = 1;
                            _maxWholePartSize++;
                            break;
                        case 2:
                            Grumble("Digit sign must not appear after a zero-digit sign in the integer part of a sub-picture");
                            break;
                        case 3:
                        case 4:
                            phase = 4;
                            _maxFractionPartSize++;
                            break;
                        case 5:
                            Grumble("Digit sign must not appear in the exponent part of a sub-picture");
                            break;
                        case 6:
                            Grumble(foundExponentMarker2
                                ? "There must only be one exponent separator in a sub-picture"
                                : "Passive character must not appear between active characters in a sub-picture");
                            break;
                    }
                }
                else if (c == zeroDigit || IsInDigitFamily(c, zeroDigit))
                {
                    switch (phase)
                    {
                        case 0:
                        case 1:
                        case 2:
                            phase = 2;
                            _minWholePartSize++;
                            _maxWholePartSize++;
                            break;
                        case 3:
                            _minFractionPartSize++;
                            _maxFractionPartSize++;
                            break;
                        case 4:
                            Grumble("Zero digit sign must not appear after a digit sign in the fractional part of a sub-picture");
                            break;
                        case 5:
                            _minExponentSize++;
                            break;
                        case 6:
                            Grumble(foundExponentMarker2
                                ? "There must only be one exponent separator in a sub-picture"
                                : "Passive character must not appear between active characters in a sub-picture");
                            break;
                    }
                }
                else if (c == decimalMarker)
                {
                    if (foundDecimalMarker)
                    {
                        Grumble("There must only be one decimal separator in a sub-picture");
                    }
                    switch (phase)
                    {
                        case 0:
                        case 1:
                        case 2:
                            phase = 3;
                            foundDecimalMarker = true;
                            break;
                        case 3:
                        case 4:
                        case 5:
                            if (foundExponentMarker)
                            {
                                Grumble("Decimal separator must not appear in the exponent part of a sub-picture");
                            }
                            break;
                        case 6:
                            Grumble("Decimal separator cannot come after a character in the suffix");
                            break;
                    }
                }
                else if (c == groupingMarker)
                {
                    switch (phase)
                    {
                        case 0:
                        case 1:
                        case 2:
                            wholePartPositions ??= new List<int>(3);
                            if (wholePartPositions.Contains(_maxWholePartSize))
                            {
                                Grumble("Sub-picture cannot contain adjacent grouping separators");
                            }
                            wholePartPositions.Add(_maxWholePartSize);
                            // note these are positions from a false offset, they will be corrected later
                            break;
                        case 3:
                        case 4:
                            if (_maxFractionPartSize == 0)
                            {
                                Grumble("Grouping separator cannot be adjacent to decimal separator");
                            }
                            fractionalPartPositions ??= new List<int>(3);
                            if (fractionalPartPositions.Contains(_maxFractionPartSize))
                            {
                                Grumble("Sub-picture cannot contain adjacent grouping separators");
                            }
                            fractionalPartPositions.Add(_maxFractionPartSize);
                            break;
                        case 5:
                            if (foundExponentMarker)
                            {
                                Grumble("Grouping separator must not appear in the exponent part of a sub-picture");
                            }
                            break;
                        case 6:
                            Grumble("Grouping separator found in suffix of sub-picture");
                            break;
                    }
                }
                else if (c == exponentSeparator)
                {
                    switch (phase)
                    {
                        case 0:
                            prefixBuilder = prefixBuilder.Append(c);
                            break;
                        case 1:
                        case 2:
                        case 3:
                        case 4:
                            phase = 5;
                            foundExponentMarker = true;
                            break;
                        case 5:
                            if (foundExponentMarker)
                            {
                                foundExponentMarker2 = true;
                                phase = 6;
                                suffixBuilder = suffixBuilder.Append(exponentSeparator);
                            }
                            break;
                        case 6:
                            suffixBuilder = suffixBuilder.Append(c);
                            break;
                    }
                }
                else
                {
                    // passive character found
                    if (phase == 0)
                    {
                        prefixBuilder = prefixBuilder.Append(c);
                    }
                    else if (phase != 6 && _minExponentSize == 0 && foundExponentMarker)
                    {
                        phase = 6;
                        suffixBuilder = suffixBuilder.Append(exponentSeparator).Append(c);
                    }
                    else
                    {
                        phase = 6;
                        suffixBuilder = suffixBuilder.Append(c);
                    }
                }
            }

            _prefix = prefixBuilder.ToUnicodeString();
            _suffix = suffixBuilder.ToUnicodeString();

            // 4.7.4 Rule 3
            _scalingFactor = _minWholePartSize;

            if (_maxWholePartSize == 0 && _maxFractionPartSize == 0)
            {
                Grumble("Mantissa contains no digit or zero-digit sign");
            }

            // 4.7.4 Rule 8
            if (_minWholePartSize == 0 && _maxFractionPartSize == 0)
            {
                if (_minExponentSize != 0)
                {
                    _minFractionPartSize = 1;
                    _maxFractionPartSize = 1;
                }
                else
                {
                    _minWholePartSize = 1;
                }
            }

            // 4.7.4 Rule 9
            if (_minExponentSize != 0 && _minWholePartSize == 0 && _maxWholePartSize != 0)
            {
                _minWholePartSize = 1;
            }

            // 4.7.4 Rule 10
            if (_minWholePartSize == 0 && _minFractionPartSize == 0)
            {
                _minFractionPartSize = 1;
            }

            // Sort out the grouping positions
            if (wholePartPositions is not null)
            {
                // convert to positions relative to the decimal separator
                var n = wholePartPositions.Count;
                var positions = new int[n];
                for (var i = 0; i < n; i++)
                {
                    positions[i] = _maxWholePartSize - wholePartPositions[n - i - 1];
                }
                if (n == 1)
                {
                    _regular = positions[0] * 2 >= _maxWholePartSize;
                }
                else if (n > 1)
                {
                    _regular = true;
                    var first = positions[0];
                    for (var i = 1; i < n; i++)
                    {
                        if (positions[i] != (i + 1) * first)
                        {
                            _regular = false;
                            break;
                        }
                    }
                    if (_regular && _maxWholePartSize - positions[n - 1] > first)
                    {
                        _regular = false;
                    }
                    if (_regular)
                    {
                        positions = [first];
                    }
                }
                if (positions[0] == 0)
                {
                    Grumble("Cannot have a grouping separator at the end of the integer part");
                }
                _wholePartGroupingPositions = positions;
            }
            if (fractionalPartPositions is not null)
            {
                _fractionalPartGroupingPositions = fractionalPartPositions.ToArray();
            }
        }

        /// <summary>Formats a number that isn't negative.</summary>
        /// <param name="value">The number (its absolute value).</param>
        /// <param name="dfs">The decimal format.</param>
        /// <param name="minusSign">The minus sign to put first, or a zero-length string.</param>
        public UnicodeString Format(NumericValue value, DecimalSymbols dfs, UnicodeString minusSign)
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (dfs is null)
            {
                throw new ArgumentNullException(nameof(dfs));
            }
            if (minusSign is null)
            {
                throw new ArgumentNullException(nameof(minusSign));
            }
            if (value.IsNaN)
            {
                return dfs.GetProperty(DecimalProperty.NaN); // changed by W3C Bugzilla 2712
            }
            var multiplier = 1;
            if (_isPercent)
            {
                multiplier = 100;
            }
            else if (_isPerMille)
            {
                multiplier = 1000;
            }
            if (multiplier != 1)
            {
                try
                {
                    value = (NumericValue)ArithmeticExpression.Compute(
                        value, Expr.Calculator.TimesOp, new Int64Value(multiplier), null!);
                }
                catch (XPathException)
                {
                    value = new DoubleValue(double.PositiveInfinity);
                }
            }
            if (value is DoubleValue or FloatValue && double.IsInfinity(value.ToDouble()))
            {
                return minusSign
                    .Concat(_prefix)
                    .Concat(dfs.GetProperty(DecimalProperty.Infinity))
                    .Concat(_suffix);
            }

            var sb = new StringBuilder(16);
            if (value is DoubleValue or FloatValue)
            {
                var dec = AdjustToDecimal(value.ToDouble(), 2);
                FormatDecimal(dec, sb);
            }
            else if (value is IntegerValue)
            {
                if (_minExponentSize != 0)
                {
                    FormatDecimal(value.ToBigDecimal(), sb);
                }
                else
                {
                    FormatInteger(value, sb);
                }
            }
            else if (value is DecimalValue)
            {
                FormatDecimal(value.ToBigDecimal(), sb);
            }

            // Map the digits and decimal point to use the selected characters
            var raw = sb.ToString();
            UnicodeString ib = ZenoString.Of(StringView.Of(raw));
            var ibused = ib.Length32;
            var point = raw.IndexOf('.');
            if (point == -1)
            {
                point = raw.Length;
            }
            else
            {
                // If there is no fractional part, delete the decimal point
                if (_maxFractionPartSize == 0)
                {
                    ibused--;
                }
                // Otherwise render the decimal point
                if (!dfs.HasDefaultValue(DecimalProperty.DecimalSeparatorRendition))
                {
                    ib = ((ZenoString)ib).Replace(point, dfs.GetProperty(DecimalProperty.DecimalSeparatorRendition));
                }
            }

            // Map the digits
            var zeroDigit = dfs.GetMarker(DecimalProperty.ZeroDigit);
            if (zeroDigit != '0')
            {
                var ib2 = StringTool.Expand(ib);
                for (var i = 0; i < ibused; i++)
                {
                    var c = ib2[i];
                    if (c is >= '0' and <= '9')
                    {
                        ib2[i] = c - '0' + zeroDigit;
                    }
                }
                ib = ZenoString.Of(StringTool.FromCodePoints(ib2, ib2.Length));
            }

            // Map the exponent-separator
            if (!dfs.HasDefaultValue(DecimalProperty.ExponentSeparatorRendition))
            {
                var expS = (int)ib.IndexOf('e');
                if (expS != -1)
                {
                    ib = ((ZenoString)ib).Replace(expS, dfs.GetProperty(DecimalProperty.ExponentSeparatorRendition));
                }
            }

            // Add the whole-part grouping separators
            if (_wholePartGroupingPositions is not null)
            {
                var separator = dfs.GetProperty(DecimalProperty.GroupingSeparatorRendition);
                if (_regular)
                {
                    // grouping separators are at regular positions
                    var g = _wholePartGroupingPositions[0];
                    var p = point - g;
                    while (p > 0)
                    {
                        ib = ((ZenoString)ib).Insert(p, separator);
                        p -= g;
                    }
                }
                else
                {
                    // grouping separators are at irregular positions
                    foreach (var wholePartGroupingPosition in _wholePartGroupingPositions)
                    {
                        var p = point - wholePartGroupingPosition;
                        if (p > 0)
                        {
                            ib = ((ZenoString)ib).Insert(p, separator);
                        }
                    }
                }
            }

            // Add the fractional-part grouping separators
            if (_fractionalPartGroupingPositions is not null)
            {
                // grouping separators are at irregular positions.
                var separator = dfs.GetProperty(DecimalProperty.GroupingSeparatorRendition);
                for (var i = 0; i < _fractionalPartGroupingPositions.Length; i++)
                {
                    var p = point + 1 + _fractionalPartGroupingPositions[i] + i;
                    if (p < ib.Length32)
                    {
                        ib = ((ZenoString)ib).Insert(p, separator);
                    }
                    else
                    {
                        break;
                    }
                }
            }

            return minusSign
                .Concat(_prefix)
                .Concat(ib)
                .Concat(_suffix);
        }

        private void FormatDecimal(BigDecimal dval, StringBuilder fsb)
        {
            var exponent = 0;
            if (_minExponentSize == 0)
            {
                dval = dval.SetScale(_maxFractionPartSize, RoundingMode.HalfEven);
            }
            else if (dval.Signum != 0)
            {
                exponent = dval.Precision - dval.Scale - _scalingFactor;
                dval = dval.MovePointLeft(exponent);
                dval = dval.SetScale(_maxFractionPartSize, RoundingMode.HalfEven);
            }
            BigDecimalValue.DecimalToString(dval, fsb);

            var point = fsb.ToString().IndexOf('.');
            int intDigits;
            if (point >= 0)
            {
                var zz = _maxFractionPartSize - _minFractionPartSize;
                while (zz > 0)
                {
                    if (fsb[fsb.Length - 1] == '0')
                    {
                        fsb.Length--;
                        zz--;
                    }
                    else
                    {
                        break;
                    }
                }
                intDigits = point;
                if (fsb[fsb.Length - 1] == '.')
                {
                    fsb.Length--;
                }
            }
            else
            {
                intDigits = fsb.Length;
                if (_minFractionPartSize > 0)
                {
                    fsb.Append('.');
                    fsb.Append('0', _minFractionPartSize);
                }
            }
            if (_minWholePartSize == 0 && intDigits == 1 && fsb[0] == '0')
            {
                fsb.Remove(0, 1);
            }
            else if (_minWholePartSize > intDigits)
            {
                StringTool.PrependRepeated(fsb, '0', _minWholePartSize - intDigits);
            }

            if (_minExponentSize != 0)
            {
                fsb.Append('e');
                var exp = (IntegerValue)IntegerValue.FromDouble(exponent).AsAtomic();
                var expStr = exp.UnicodeStringValue.ToString();
                if (expStr[0] == '-')
                {
                    fsb.Append('-');
                    expStr = expStr.Substring(1);
                }
                var length = expStr.Length;
                if (length < _minExponentSize)
                {
                    fsb.Append('0', _minExponentSize - length);
                }
                fsb.Append(expStr);
            }
        }

        private void FormatInteger(NumericValue value, StringBuilder sb)
        {
            if (!(_minWholePartSize == 0 && value.CompareTo(0) == 0))
            {
                sb.Append(value.UnicodeStringValue);
                var leadingZeroes = _minWholePartSize - sb.Length;
                if (leadingZeroes > 0)
                {
                    StringTool.PrependRepeated(sb, '0', leadingZeroes);
                }
            }
            if (_minFractionPartSize != 0)
            {
                sb.Append('.');
                sb.Append('0', _minFractionPartSize);
            }
        }
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var numArgs = arguments.Length;
        var dfm = RetainedStaticContext.DecimalFormatManager!;
        var av0 = (AtomicValue?)arguments[0].Head() ?? DoubleValue.NaN;
        var number = (NumericValue)av0;
        if (_picture is not null)
        {
            // Decimal format and picture known statically
            return new StringValue(DoFormatNumber(number, _subPictures!, _decimalSymbols!));
        }
        DecimalSymbols dfs;
        if (numArgs == 2)
        {
            dfs = dfm.DefaultDecimalFormat;
        }
        else
        {
            // the decimal-format name was given as a run-time expression
            var arg2 = arguments[2].Head();
            if (arg2 is null)
            {
                dfs = dfm.DefaultDecimalFormat;
            }
            else if (arg2 is MapItem options)
            {
                dfs = ProcessOptions(dfm, options);
            }
            else
            {
                dfs = GetNamedDecimalFormat(dfm, arg2.UnicodeStringValue.ToString());
            }
        }
        var format = arguments[1].Head()!.UnicodeStringValue;
        var pics = GetSubPictures(format, dfs);
        return new StringValue(DoFormatNumber(number, pics, dfs));
    }

    /// <summary>The decimal format given by an XPath 4.0 options map.</summary>
    /// <param name="dfm">The decimal formats.</param>
    /// <param name="options">The options.</param>
    /// <exception cref="XPathException">A property is wrong (FODF1290) or the named format isn't known (FODF1280).</exception>
    public DecimalSymbols ProcessOptions(DecimalFormatManager dfm, MapItem options)
    {
        if (dfm is null)
        {
            throw new ArgumentNullException(nameof(dfm));
        }
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        DecimalSymbols? baseFormat = null;
        var format = options.Get(new StringValue("format-name"));
        if (format is not null)
        {
            if (format is StringValue sv)
            {
                baseFormat = GetNamedDecimalFormat(dfm, sv.StringValue);
            }
            else if (format is QNameValue qv)
            {
                baseFormat = GetNamedDecimalFormat(dfm, qv.StructuredQName);
            }
        }
        baseFormat = new DecimalSymbols(baseFormat ?? dfm.DefaultDecimalFormat);
        foreach (var kvp in options.KeyValuePairs())
        {
            var key = kvp.Key.StringValue;
            if (DecimalSymbols.IsValidPropertyName(key))
            {
                var val = Atomizer.Atomize(kvp.Value).Materialize();
                baseFormat.SetProperty(key, val.UnicodeStringValue);
            }
        }
        try
        {
            baseFormat.CheckConsistency(null);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.WithErrorCode("FODF1290")))
        {
            throw;
        }
        return baseFormat;
    }

    /// <summary>A named decimal format, given its lexical name.</summary>
    /// <param name="dfm">The decimal formats.</param>
    /// <param name="lexicalName">The name, as a lexical QName or EQName.</param>
    /// <exception cref="XPathException">The name is wrong or not known (FODF1280).</exception>
    protected DecimalSymbols GetNamedDecimalFormat(DecimalFormatManager dfm, string lexicalName)
    {
        StructuredQName qName;
        try
        {
            qName = StructuredQName.FromLexicalQName(lexicalName, false, StructuredQName.Qupl, RetainedStaticContext);
        }
        catch (XPathException e)
        {
            throw new XPathException("Invalid decimal format name. " + e.Message, "FODF1280");
        }
        return GetNamedDecimalFormat(dfm, qName);
    }

    /// <summary>A named decimal format.</summary>
    /// <param name="dfm">The decimal formats.</param>
    /// <param name="qName">The name.</param>
    /// <exception cref="XPathException">It isn't known (FODF1280).</exception>
    protected static DecimalSymbols GetNamedDecimalFormat(DecimalFormatManager dfm, StructuredQName qName)
    {
        if (dfm is null)
        {
            throw new ArgumentNullException(nameof(dfm));
        }
        return dfm.GetNamedDecimalFormat(qName) ??
               throw new XPathException("format-number function: decimal-format '" + qName + "' is not defined", "FODF1280");
    }

    /// <summary>A double in exponential notation, as the adaptive serialization method writes it.</summary>
    /// <param name="value">The value.</param>
    public static UnicodeString FormatExponential(DoubleValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        try
        {
            var dfs = new DecimalSymbols(HostLanguage.XSLT, 31);
            dfs.SetProperty("infinity", new Twine8("INF"));
            var pics = GetSubPictures(new Twine8("0.0##########################e0"), dfs);
            return DoFormatNumber(value, pics, dfs);
        }
        catch (XPathException)
        {
            return value.UnicodeStringValue;
        }
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        var copy = (FormatNumber)MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        copy._decimalFormatName = _decimalFormatName;
        copy._picture = _picture;
        copy._decimalSymbols = _decimalSymbols;
        copy._subPictures = _subPictures;
        return copy;
    }

    /// <summary>A function that formats doubles with a picture and the default decimal format.</summary>
    /// <param name="picture">The picture.</param>
    /// <exception cref="XPathException">The picture is wrong.</exception>
    public static Func<double, UnicodeString> GetFormatter(UnicodeString picture)
    {
        var symbols = new DecimalSymbols(HostLanguage.XSLT, 30);
        var subPictures = GetSubPictures(picture, symbols);
        return dbl => DoFormatNumber(new DoubleValue(dbl), subPictures, symbols);
    }
}
