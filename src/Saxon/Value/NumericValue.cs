// Ported from net/sf/saxon/value/NumericValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// The superclass of the numeric values: <see cref="IntegerValue"/>, <see cref="BigDecimalValue"/>,
/// <see cref="FloatValue"/> and <see cref="DoubleValue"/>.
/// </summary>
/// <remarks>
/// Java's <c>getDoubleValue()</c>, <c>getFloatValue()</c>, <c>getDecimalValue()</c>,
/// <c>getExactDecimalValue()</c> and <c>longValue()</c> are the methods <see cref="ToDouble"/>,
/// <see cref="ToFloat"/>, <see cref="ToBigDecimal"/>, <see cref="ToExactBigDecimal"/> and
/// <see cref="ToLong"/> here, because properties named <c>DoubleValue</c> and so on would clash with
/// the classes of those names.
/// </remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java; operators would suggest an ordering that NaN and mixed types don't have.")]
internal abstract class NumericValue : AtomicValue, IXPathComparable, IAtomicMatchKey
{
    /// <summary>Creates a numeric value with the given type.</summary>
    protected NumericValue(IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
    }

    /// <summary>
    /// Parses a string as a number, by the rules for XPath numeric literals: with an exponent it's
    /// a double, with a decimal point a decimal, and otherwise an integer.
    /// </summary>
    /// <returns>The number, or <see cref="DoubleValue.NaN"/> if the string isn't a number.</returns>
    public static NumericValue ParseNumber(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (input.IndexOf('e') >= 0 || input.IndexOf('E') >= 0)
        {
            try
            {
                return new DoubleValue(JavaNumbers.ParseDouble(input));
            }
            catch (FormatException)
            {
                return DoubleValue.NaN;
            }
        }
        var v = input.IndexOf('.') >= 0
            ? BigDecimalValue.MakeDecimalValue(input, true)
            : IntegerValue.StringToInteger(input);
        return v as NumericValue ?? DoubleValue.NaN;
    }

    /// <summary>The value as a double; NaN if it can't be converted.</summary>
    public abstract double ToDouble();

    /// <summary>The value as a float; NaN if it can't be converted.</summary>
    public abstract float ToFloat();

    /// <summary>The value as a decimal, by the casting rules, which may lose precision.</summary>
    /// <exception cref="ValidationException">The value is NaN or infinite.</exception>
    public abstract BigDecimal ToBigDecimal();

    /// <summary>
    /// The exact value as a decimal, as map keys and <c>fn:compare</c> need for transitive comparison.
    /// </summary>
    /// <exception cref="ValidationException">The value is NaN or infinite.</exception>
    public virtual BigDecimal ToExactBigDecimal() => ToBigDecimal();

    /// <summary>Whether the value is an xs:integer (or a subtype).</summary>
    public static bool IsInteger(AtomicValue value) => value is IntegerValue;

    /// <summary>The value as a long, truncated toward zero.</summary>
    /// <exception cref="XPathException">The value can't be converted.</exception>
    public abstract long ToLong();

    /// <summary>The value with its sign inverted, of the same type.</summary>
    public abstract NumericValue Negate();

    /// <summary>XPath <c>floor()</c>: rounded toward minus infinity, of the same type.</summary>
    public abstract NumericValue Floor();

    /// <summary>XPath <c>ceiling()</c>: rounded toward plus infinity, of the same type.</summary>
    public abstract NumericValue Ceiling();

    /// <summary>
    /// XPath <c>round()</c>: rounded to <paramref name="scale"/> decimal places (0 for a whole number),
    /// with halves rounded up.
    /// </summary>
    public abstract NumericValue Round(int scale);

    /// <summary>
    /// XPath <c>round-half-to-even()</c> and the 4.0 <c>round#3</c>: rounded to a multiple of
    /// 10^-<paramref name="scale"/> by the given rule (so scale 2 gives a multiple of 0.01 and -2 a
    /// multiple of 100).
    /// </summary>
    public abstract NumericValue Round(int scale, RoundingRule roundingRule);

    /// <summary>-1 if negative, 0 if zero (including negative zero) or NaN, +1 if positive.</summary>
    public abstract int Signum { get; }

    /// <summary>Whether this is float or double negative zero.</summary>
    public virtual bool IsNegativeZero => false;

    /// <summary>Whether the value is a whole number, equal to some integer.</summary>
    public abstract bool IsWholeNumber { get; }

    /// <summary>
    /// The value as an int if it could be a subscript into a sequence (a whole number from 1 to
    /// 2^31 - 1), or -1 if not.
    /// </summary>
    public abstract int AsSubscript();

    /// <summary>The absolute value, as XPath <c>abs()</c> defines it.</summary>
    public abstract NumericValue Abs();

    /// <summary>
    /// The match key: the value itself for XPath 3.1, and from 4.0 the map key, which gives
    /// transitive equality.
    /// </summary>
    public sealed override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? AsMapKey(40) : this;

    /// <summary>
    /// A key whose <c>Equals</c> and <c>GetHashCode</c> follow the "same key" rules for maps: NaN
    /// gives a key equal only to itself, an infinity gives the value itself, a value equal to some
    /// 32-bit integer gives an <see cref="Ma.Map.Int32MapKey"/>, and anything else gives a
    /// <see cref="Ma.Map.BigDecimalMapKey"/>.
    /// </summary>
    public abstract override IAtomicMatchKey AsMapKey(int specVersion);

    /// <summary>
    /// The comparable: the value itself for XPath 3.1, which compares mixed types as doubles, and
    /// from 4.0 a <see cref="TransitiveNumericComparable"/>.
    /// </summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion < 40 ? this : new TransitiveNumericComparable(this);

    /// <summary>
    /// Compares with another numeric value. This default converts both to double, as XPath 3.1
    /// does; subclasses avoid that for values of the same type. Callers handle NaN first.
    /// </summary>
    /// <returns>-1, 0 or +1; +1 also if either is NaN.</returns>
    /// <exception cref="InvalidCastException">The other value isn't numeric.</exception>
    public virtual int CompareTo(IXPathComparable? other)
    {
        if (other is NumericValue n)
        {
            var a = ToDouble();
            var b = n.ToDouble();
            // Not Compare: positive and negative zero must be equal (XSLT 3 test boolean-014).
            if (a == b)
            {
                return 0;
            }
            return a < b ? -1 : +1;
        }
        throw new InvalidCastException("Cannot compare numeric value to " + other);
    }

    /// <summary>
    /// Compares by the transitive rules of XPath 4.0, where doubles and floats compared with other
    /// types are converted to an exact decimal. Callers handle NaN first.
    /// </summary>
    public abstract int TransitiveCompareTo(NumericValue other);

    /// <summary>Compares with a long: -1, 0 or +1, and +1 if this is NaN.</summary>
    public abstract int CompareTo(long other);

    /// <summary>Numeric equality across integers, decimals, floats and doubles.</summary>
    public sealed override bool Equals(object? obj) => obj is NumericValue n && CompareTo(n) == 0;

    /// <summary>
    /// A hash code that's the same for equal numbers of any type: the value itself for whole
    /// numbers in the range of an int, otherwise the hash of the double.
    /// </summary>
    public abstract override int GetHashCode();

    /// <summary>The value as cast to a string.</summary>
    public override string Show() => StringValue;
}
