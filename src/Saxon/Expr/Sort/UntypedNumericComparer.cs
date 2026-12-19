// Ported from net/sf/saxon/expr/sort/UntypedNumericComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// Compares an untyped value with a number quickly: often the comparison can be decided from the
/// leading digit and the number of digits, without converting the string.
/// </summary>
/// <remarks>
/// The Java converts the string while synchronized on the untyped value; the converters here are
/// safe to share, so the port doesn't lock.
/// </remarks>
internal class UntypedNumericComparer : IAtomicComparer
{
    private ConversionRules _rules = ConversionRules.Default;

    // Bounds[d][n]: the smallest number with leading digit d and n digits before the point.
    // The 910000_000_000 below is in the Java (it looks like a typo for 10_000_000_000). It only
    // widens the bounds for ten-digit numbers starting with 9, which makes the quick check
    // inconclusive there and the string is then converted, so results are the same either way.
    private static readonly long[][] Bounds =
    [
        [1L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L, 0L],
        [1L, 1L, 10L, 100L, 1000L, 10_000L, 100_000L, 1_000_000L, 10_000_000L, 100_000_000L, 1_000_000_000L, 10_000_000_000L],
        [1L, 2L, 20L, 200L, 2000L, 20_000L, 200_000L, 2_000_000L, 20_000_000L, 200_000_000L, 2_000_000_000L, 20_000_000_000L],
        [1L, 3L, 30L, 300L, 3000L, 30_000L, 300_000L, 3_000_000L, 30_000_000L, 300_000_000L, 3_000_000_000L, 30_000_000_000L],
        [1L, 4L, 40L, 400L, 4000L, 40_000L, 400_000L, 4_000_000L, 40_000_000L, 400_000_000L, 4_000_000_000L, 40_000_000_000L],
        [1L, 5L, 50L, 500L, 5000L, 50_000L, 500_000L, 5_000_000L, 50_000_000L, 500_000_000L, 5_000_000_000L, 50_000_000_000L],
        [1L, 6L, 60L, 600L, 6000L, 60_000L, 600_000L, 6_000_000L, 60_000_000L, 600_000_000L, 6_000_000_000L, 60_000_000_000L],
        [1L, 7L, 70L, 700L, 7000L, 70_000L, 700_000L, 7_000_000L, 70_000_000L, 700_000_000L, 7_000_000_000L, 70_000_000_000L],
        [1L, 8L, 80L, 800L, 8000L, 80_000L, 800_000L, 8_000_000L, 80_000_000L, 800_000_000L, 8_000_000_000L, 80_000_000_000L],
        [1L, 9L, 90L, 900L, 9000L, 90_000L, 900_000L, 9_000_000L, 90_000_000L, 900_000_000L, 9_000_000_000L, 90_000_000_000L],
        [1L, 10L, 100L, 1000L, 10_000L, 100_000L, 1000_000L, 10_000_000L, 100_000_000L, 1000_000_000L, 910000_000_000L, 100_000_000_000L],
    ];

    private static long[]? GetBounds(UnicodeString cs)
    {
        // Find the leading digit and the number of digits before the decimal point
        var simple = true;
        var wholePartLength = 0;
        var firstDigit = -1;
        var decimalPoints = 0;
        var sign = (int)'?';
        for (var i = 0L; i < cs.Length; i++)
        {
            var c = cs.CodePointAt(i);
            if (c is >= '0' and <= '9')
            {
                if (firstDigit < 0)
                {
                    firstDigit = c - '0';
                }
                if (decimalPoints == 0)
                {
                    wholePartLength++;
                }
            }
            else if (c == '-')
            {
                if (sign != '?' || wholePartLength > 0 || decimalPoints > 0)
                {
                    simple = false;
                    break;
                }
                sign = c;
            }
            else if (c == '.')
            {
                if (decimalPoints > 0)
                {
                    simple = false;
                    break;
                }
                decimalPoints = 1;
            }
            else
            {
                simple = false;
                break;
            }
        }
        if (firstDigit < 0)
        {
            simple = false;
        }
        if (simple && wholePartLength > 0 && wholePartLength <= 10)
        {
            var lowerBound = Bounds[firstDigit][wholePartLength];
            var upperBound = Bounds[firstDigit + 1][wholePartLength];
            var simpleNumber = decimalPoints == 0 ? 1L : 0L;
            return sign == '-'
                ? [-upperBound, -lowerBound, simpleNumber]
                : [lowerBound, upperBound, simpleNumber];
        }
        return null;
    }

    /// <summary>Compares an untyped (string) value with a number, using a value-comparison operator.</summary>
    /// <param name="a0">The untyped value.</param>
    /// <param name="a1">The number.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <param name="specVersion">The XPath version, such as 31 or 40.</param>
    /// <exception cref="XPathException">The string isn't a number.</exception>
    public static bool QuickCompare(StringValue a0, NumericValue a1, OperatorSymbol op, ConversionRules rules, int specVersion)
    {
        if (a1 is null)
        {
            throw new ArgumentNullException(nameof(a1));
        }
        if (a1.IsNaN)
        {
            return op == OperatorSymbol.FNE;
        }
        var comp = specVersion >= 40 ? QuickComparison40(a0, a1, rules) : QuickComparison31(a0, a1, rules);
        return op switch
        {
            OperatorSymbol.FEQ => comp == 0,
            OperatorSymbol.FLE => comp <= 0,
            OperatorSymbol.FLT => comp < 0,
            OperatorSymbol.FGE => comp >= 0,
            OperatorSymbol.FGT => comp > 0,
            _ => comp != 0,
        };
    }

    private static int QuickComparison31(StringValue a0, NumericValue a1, ConversionRules rules)
    {
        var d1 = a1.ToDouble();
        var cs = Whitespace.Trim(a0.UnicodeStringValue);
        var bounds = GetBounds(cs);
        var plain = false;
        if (bounds is not null)
        {
            plain = bounds[2] > 0;
            if (bounds[1] < d1)
            {
                return -1;
            }
            if (bounds[0] > d1)
            {
                return +1;
            }
        }
        // The quick check was inconclusive, so parse the number: integer comparison if both sides
        // are simple integers, otherwise double comparison.
        if (plain && a1 is Int64Value)
        {
            var l0 = long.Parse(cs.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            return l0.CompareTo(a1.ToLong());
        }
        var av = BuiltInAtomicType.Double.GetStringConverter(rules).ConvertString(cs).AsAtomic();
        return JavaNumbers.Compare(((DoubleValue)av).ToDouble(), d1);
    }

    private static int QuickComparison40(StringValue a0, NumericValue a1, ConversionRules rules)
    {
        if (a1 is DoubleValue or FloatValue)
        {
            return QuickComparison31(a0, a1, rules);
        }
        var cs = Whitespace.Trim(a0.UnicodeStringValue);
        var bounds = GetBounds(cs);
        // Compare the string as if by converting it to the primitive type of the other operand
        if (bounds is not null)
        {
            var plain = bounds[2] > 0;
            if (a1 is IntegerValue)
            {
                var a1L = a1.ToLong();
                if (bounds[1] < a1L)
                {
                    return -1;
                }
                if (bounds[0] > a1L)
                {
                    return +1;
                }
                if (plain)
                {
                    var a0L = long.Parse(cs.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                    return a0L.CompareTo(a1L);
                }
            }
            var a1D = a1.ToBigDecimal();
            if (BigDecimal.ValueOf(bounds[1]).CompareTo(a1D) < 0)
            {
                return -1;
            }
            if (BigDecimal.ValueOf(bounds[0]).CompareTo(a1D) > 0)
            {
                return +1;
            }
        }
        // The quick check was inconclusive, so parse the number.
        var result = BuiltInAtomicType.Decimal.GetStringConverter(rules).ConvertString(cs);
        if (result is DecimalValue dv)
        {
            return dv.ToBigDecimal().CompareTo(a1.ToBigDecimal());
        }
        // if it can't be converted to decimal, try double
        result = BuiltInAtomicType.Double.GetStringConverter(rules).ConvertString(cs);
        var av = (DoubleValue)result.AsAtomic();
        return av.TransitiveCompareTo(a1);
    }

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b)
    {
        try
        {
            return QuickComparison31((StringValue)a!, (NumericValue)b!, _rules);
        }
        catch (XPathException e)
        {
            throw new ComparisonException(e);
        }
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    /// <remarks>As in the Java, this changes this comparer's conversion rules and returns it.</remarks>
    public IAtomicComparer ProvideContext(IXPathContext context)
    {
        _rules = (context ?? throw new ArgumentNullException(nameof(context))).Configuration.ConversionRules;
        return this;
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <inheritdoc/>
    public string Save() => "QUNC";
}
