// Ported from net/sf/saxon/value/DoubleValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:double.</summary>
internal sealed class DoubleValue : NumericValue
{
    /// <summary>0.0e0.</summary>
    public static readonly DoubleValue Zero = new(0.0);

    /// <summary>Negative zero.</summary>
    public static readonly DoubleValue NegativeZero = new(-0.0);

    /// <summary>1.0e0.</summary>
    public static readonly DoubleValue One = new(1.0);

    /// <summary>NaN.</summary>
    public static readonly DoubleValue NaN = new(double.NaN);

    private readonly double _value;

    /// <summary>Creates an xs:double.</summary>
    public DoubleValue(double value)
        : base(BuiltInAtomicType.Double)
    {
        _value = value;
    }

    /// <summary>Creates a double with a type derived from xs:double, which the caller has checked.</summary>
    public DoubleValue(double value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        _value = value;
    }

    /// <summary>Creates an xs:double.</summary>
    public static DoubleValue MakeDoubleValue(double value) => new(value);

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new DoubleValue(_value, metadata);

    /// <summary>xs:double.</summary>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Double;

    /// <inheritdoc/>
    public override double ToDouble() => _value;

    /// <inheritdoc/>
    public override float ToFloat() => (float)_value;

    /// <summary>
    /// The decimal with the shortest digits that give back the double (Java
    /// <c>BigDecimal.valueOf(double)</c>), so 0.1 gives 0.1.
    /// </summary>
    /// <exception cref="ValidationException">The value is NaN or infinite.</exception>
    public override BigDecimal ToBigDecimal()
    {
        if (double.IsNaN(_value) || double.IsInfinity(_value))
        {
            throw new ValidationException(new FormatException("Infinite or NaN"));
        }
        return BigDecimal.ValueOf(_value);
    }

    /// <summary>The exact value as a decimal (Java <c>new BigDecimal(double)</c>).</summary>
    /// <exception cref="ValidationException">The value is NaN or infinite.</exception>
    public override BigDecimal ToExactBigDecimal()
    {
        try
        {
            return BigDecimal.FromDouble(_value);
        }
        catch (FormatException e)
        {
            throw new ValidationException(e);
        }
    }

    /// <summary>The value truncated to a long, with Java's saturating cast.</summary>
    public override long ToLong() => JavaNumbers.DoubleToLong(_value);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (double.IsNaN(_value))
        {
            return AtomicSortComparer.CollationKeyNaN.GetHashCode();
        }
        if (double.IsInfinity(_value))
        {
            return JavaNumbers.DoubleHashCode(_value);
        }
        if (IsWholeNumber && _value > int.MinValue && _value < int.MaxValue)
        {
            return (int)_value;
        }
        return JavaNumbers.DoubleHashCode(_value);
    }

    /// <inheritdoc/>
    public override bool IsNaN => double.IsNaN(_value);

    /// <summary>False for zero and NaN, otherwise true.</summary>
    public override bool EffectiveBooleanValue() => _value != 0.0 && !double.IsNaN(_value);

    /// <summary>The value cast to a string by the XPath rules.</summary>
    public override UnicodeString PrimitiveStringValue => DoubleToString(_value);

    /// <summary>The canonical form in XML Schema, which always has an exponent.</summary>
    public override UnicodeString CanonicalLexicalRepresentation => FloatingPointConverter.ConvertDouble(_value, true);

    /// <summary>
    /// A double cast to a string by the XPath rules: with an exponent only outside the range 1e-6
    /// to 1e6.
    /// </summary>
    public static UnicodeString DoubleToString(double value)
    {
        var d = Math.Abs(value);
        return FloatingPointConverter.ConvertDouble(value, d != 0 && (d >= 1000000 || d < 0.000001));
    }

    /// <inheritdoc/>
    public override NumericValue Negate() => new DoubleValue(-_value);

    /// <inheritdoc/>
    public override NumericValue Floor() => new DoubleValue(JavaNumbers.Floor(_value));

    /// <inheritdoc/>
    public override NumericValue Ceiling() => new DoubleValue(JavaNumbers.Ceiling(_value));

    /// <inheritdoc/>
    public override NumericValue Round(int scale)
    {
        if (double.IsNaN(_value) || double.IsInfinity(_value) || _value == 0.0)
        {
            // Zero includes negative zero, which stays as it is.
            return this;
        }
        if (scale == 0 && _value > long.MinValue && _value < long.MaxValue)
        {
            if (_value is >= -0.5 and < 0.0)
            {
                return new DoubleValue(-0.0);
            }
            return new DoubleValue(JavaNumbers.Round(_value));
        }
        return RoundViaDecimal(scale, RoundingRule.HalfToCeiling);
    }

    /// <inheritdoc/>
    public override NumericValue Round(int scale, RoundingRule roundingRule)
    {
        if (_value == 0.0 || double.IsNaN(_value) || double.IsInfinity(_value))
        {
            return this;
        }
        if (scale == 0)
        {
            switch (roundingRule)
            {
                case RoundingRule.Ceiling:
                    return Ceiling();
                case RoundingRule.Floor:
                    return Floor();
                case RoundingRule.HalfToCeiling when _value > long.MinValue && _value < long.MaxValue:
                    if (_value is >= -0.5 and < 0.0)
                    {
                        return new DoubleValue(-0.0);
                    }
                    return new DoubleValue(JavaNumbers.Round(_value));
            }
        }
        return RoundViaDecimal(scale, roundingRule);
    }

    private DoubleValue RoundViaDecimal(int scale, RoundingRule roundingRule)
    {
        if (_value == 0.0 || double.IsNaN(_value) || double.IsInfinity(_value))
        {
            return this;
        }
        var decimalValue = new BigDecimalValue(BigDecimal.FromDouble(_value));
        var rounded = decimalValue.Round(scale, roundingRule);
        var result = rounded.ToDouble();
        if (result == 0.0e0)
        {
            // Negative zero if the original value was negative.
            return _value < 0 ? NegativeZero : Zero;
        }
        return new DoubleValue(result);
    }

    /// <summary>-1, 0 or +1 by the sign; 0 for NaN and negative zero.</summary>
    public override int Signum
    {
        get
        {
            if (double.IsNaN(_value))
            {
                return 0;
            }
            return _value > 0 ? 1 : _value == 0 ? 0 : -1;
        }
    }

    /// <inheritdoc/>
    public override bool IsNegativeZero => _value == 0.0 && BitConverter.DoubleToInt64Bits(_value) < 0;

    /// <inheritdoc/>
    public override bool IsWholeNumber => _value == Math.Floor(_value) && !double.IsInfinity(_value);

    /// <inheritdoc/>
    public override int AsSubscript() =>
        IsWholeNumber && _value > 0 && _value <= int.MaxValue ? (int)_value : -1;

    /// <inheritdoc/>
    public override NumericValue Abs() => _value > 0.0 ? this : new DoubleValue(Math.Abs(_value));

    /// <inheritdoc/>
    public override int CompareTo(long other)
    {
        double otherDouble = other;
        if (_value == otherDouble)
        {
            return 0;
        }
        return _value < otherDouble ? -1 : +1;
    }

    /// <inheritdoc/>
    public override int TransitiveCompareTo(NumericValue other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other is DoubleValue or FloatValue)
        {
            var d2 = other.ToDouble();
            if (_value == d2)
            {
                return 0; // positive and negative zero are equal
            }
            return JavaNumbers.Compare(_value, d2);
        }
        return -other.TransitiveCompareTo(this);
    }

    /// <inheritdoc/>
    public override IAtomicMatchKey AsMapKey(int specVersion)
    {
        if (double.IsNaN(_value))
        {
            return AtomicSortComparer.CollationKeyNaN;
        }
        if (double.IsInfinity(_value))
        {
            return this;
        }
        if (Math.Floor(_value) == _value && _value >= int.MinValue && _value <= int.MaxValue)
        {
            return new Int32MapKey((int)_value);
        }
        return new BigDecimalMapKey(BigDecimal.FromDouble(_value));
    }

    /// <summary>
    /// Whether the other value is a double with the same value. NaN is identical to itself, and
    /// (unlike XSD 1.1) positive and negative zero are identical, since being equal is good enough
    /// wherever identity is needed.
    /// </summary>
    public override bool IsIdentical(AtomicValue v) =>
        v is DoubleValue d && (IsNaN ? d.IsNaN : !d.IsNaN && CompareTo(d) == 0);
}
