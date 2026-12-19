// Ported from net/sf/saxon/value/YearMonthDurationValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:yearMonthDuration value: a whole number of months.</summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal sealed class YearMonthDurationValue : DurationValue
{
    /// <summary>A value of xs:yearMonthDuration or a type derived from it.</summary>
    public YearMonthDurationValue(int months, IAtomicType typeLabel)
        : base(months, BigDecimal.Zero, typeLabel)
    {
    }

    /// <summary>
    /// A yearMonthDuration from its lexical form (<c>[-]PnYnM</c>), or a
    /// <see cref="ValidationFailure"/>.
    /// </summary>
    public static IConversionResult MakeYearMonthDurationValue(UnicodeString s)
    {
        var d = MakeDuration(s, true, false);
        if (d is ValidationFailure)
        {
            return d;
        }
        var dv = (DurationValue)d;
        return FromMonths(unchecked(((dv.Years * 12) + dv.Months) * dv.Signum));
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        new YearMonthDurationValue(TotalMonths, (metadata ?? throw new ArgumentNullException(nameof(metadata))).Type);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.YearMonthDuration;

    /// <summary>The canonical form, such as <c>P1Y2M</c>; zero is <c>P0M</c>.</summary>
    public override UnicodeString PrimitiveStringValue
    {
        get
        {
            var y = Years;
            var m = Months;
            var sb = new UnicodeBuilder(16);
            if (Signum < 0)
            {
                sb.Append('-');
            }
            sb.Append('P');
            if (y != 0)
            {
                sb.Append(UnicodeString.FromLong(y)).Append('Y');
            }
            if (m != 0 || y == 0)
            {
                sb.Append(UnicodeString.FromLong(m)).Append('M');
            }
            return sb.ToUnicodeString();
        }
    }

    /// <summary>The length in months, negative for a negative duration.</summary>
    public int LengthInMonths => TotalMonths;

    /// <summary>A yearMonthDuration of the given number of months.</summary>
    public static YearMonthDurationValue FromMonths(int months) => new(months, BuiltInAtomicType.YearMonthDuration);

    /// <summary>Multiplies by a whole number.</summary>
    /// <exception cref="XPathException">The result is out of range (FODT0002).</exception>
    public override DurationValue Multiply(long factor)
    {
        // A fast path for small cases.
        if (JavaNumbers.Abs(factor) < 30_000 && JavaNumbers.Abs(TotalMonths) < 30_000)
        {
            return FromMonths((int)factor * LengthInMonths);
        }
        return Multiply((double)factor);
    }

    /// <summary>Multiplies by a double, rounding to whole months.</summary>
    /// <exception cref="XPathException">The factor is NaN (FOCA0005), or the result is out of range (FODT0002).</exception>
    public override DurationValue Multiply(double factor)
    {
        if (double.IsNaN(factor))
        {
            throw new XPathException("Cannot multiply a duration by NaN", "FOCA0005");
        }
        double m = LengthInMonths;
        var product = factor * m;
        if (double.IsInfinity(product) || product > int.MaxValue || product < int.MinValue)
        {
            throw new XPathException("Overflow when multiplying a duration by a number", "FODT0002");
        }
        return FromMonths((int)new DoubleValue(product).Round(0).ToLong());
    }

    /// <summary>Multiplies by a decimal, rounding to whole months.</summary>
    /// <exception cref="XPathException">The result is out of range (FODT0002).</exception>
    public override DurationValue Multiply(BigDecimal factor)
    {
        if (factor is null)
        {
            throw new ArgumentNullException(nameof(factor));
        }
        var product = factor.Multiply(BigDecimal.ValueOf(LengthInMonths));
        if (product.Abs().CompareTo(BigDecimal.ValueOf(int.MaxValue)) > 0)
        {
            throw new XPathException("Overflow when multiplying a duration by a number", "FODT0002");
        }
        return FromMonths((int)new BigDecimalValue(product).Round(0).ToLong());
    }

    /// <summary>Divides by a double, rounding to whole months.</summary>
    /// <exception cref="XPathException">The divisor is NaN (FOCA0005), or the result is out of range (FODT0002).</exception>
    public override DurationValue Divide(double factor)
    {
        if (double.IsNaN(factor))
        {
            throw new XPathException("Cannot divide a duration by NaN", "FOCA0005");
        }
        double m = LengthInMonths;
        var product = m / factor;
        if (double.IsInfinity(product) || product > int.MaxValue || product < int.MinValue)
        {
            throw new XPathException("Overflow when dividing a duration by a number", "FODT0002");
        }
        return FromMonths((int)new DoubleValue(product).Round(0).ToLong());
    }

    /// <summary>The ratio of two yearMonthDurations, to 20 decimal places.</summary>
    /// <exception cref="XPathException">
    /// The other duration is zero (FOAR0001) or not a yearMonthDuration (XPTY0004).
    /// </exception>
    public override BigDecimalValue Divide(DurationValue other)
    {
        if (other is YearMonthDurationValue ym)
        {
            var v1 = BigDecimal.ValueOf(LengthInMonths);
            var v2 = BigDecimal.ValueOf(ym.LengthInMonths);
            if (v2.Signum == 0)
            {
                throw new XPathException("Divide by zero (durations)", "FOAR0001");
            }
            return new BigDecimalValue(v1.Divide(v2, 20, RoundingMode.HalfEven));
        }
        throw new XPathException("Cannot divide two durations of different type", "XPTY0004");
    }

    /// <summary>Adds a yearMonthDuration.</summary>
    /// <exception cref="XPathException">The other duration isn't a yearMonthDuration (XPTY0004).</exception>
    public override DurationValue Add(DurationValue other)
    {
        if (other is YearMonthDurationValue ym)
        {
            return FromMonths(unchecked(LengthInMonths + ym.LengthInMonths));
        }
        throw new XPathException("Cannot add two durations of different type", "XPTY0004").AsTypeError();
    }

    /// <summary>Subtracts a yearMonthDuration.</summary>
    /// <exception cref="XPathException">The other duration isn't a yearMonthDuration (XPTY0004).</exception>
    public override DurationValue Subtract(DurationValue other)
    {
        if (other is YearMonthDurationValue ym)
        {
            return FromMonths(unchecked(LengthInMonths - ym.LengthInMonths));
        }
        throw new XPathException("Cannot subtract two durations of different type", "XPTY0004").AsTypeError();
    }

    /// <inheritdoc/>
    public override DurationValue Negate() => FromMonths(unchecked(-LengthInMonths));

    /// <summary>
    /// Under XPath 4.0, an xs:duration of the same length (so that it compares with any
    /// duration); otherwise the value itself.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? new DurationValue(TotalMonths, TotalSeconds, BuiltInAtomicType.Duration) : this;
}
