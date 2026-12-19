// Ported from net/sf/saxon/value/FloatValue.java (Saxon-HE 13.1).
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

/// <summary>An xs:float.</summary>
internal sealed class FloatValue : NumericValue
{
    /// <summary>0.0.</summary>
    public static readonly FloatValue Zero = new(0.0f);

    /// <summary>Negative zero.</summary>
    public static readonly FloatValue NegativeZero = new(-0.0f);

    /// <summary>1.0.</summary>
    public static readonly FloatValue One = new(1.0f);

    /// <summary>NaN.</summary>
    public static readonly FloatValue NaN = new(float.NaN);

    private readonly float _value;

    /// <summary>Creates an xs:float.</summary>
    public FloatValue(float value)
        : base(BuiltInAtomicType.Float)
    {
        _value = value;
    }

    /// <summary>Creates a float with a type derived from xs:float, which the caller has checked.</summary>
    public FloatValue(float value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        _value = value;
    }

    /// <summary>Creates an xs:float.</summary>
    public static FloatValue MakeFloatValue(float value) => new(value);

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new FloatValue(_value, metadata);

    /// <summary>xs:float.</summary>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Float;

    /// <inheritdoc/>
    public override float ToFloat() => _value;

    /// <inheritdoc/>
    public override double ToDouble() => _value;

    /// <summary>
    /// The decimal with the shortest digits that give back the float widened to a double (Java
    /// <c>BigDecimal.valueOf(double)</c>), so 0.1f gives 0.10000000149011612.
    /// </summary>
    /// <exception cref="ValidationException">The value is NaN or infinite.</exception>
    public override BigDecimal ToBigDecimal()
    {
        if (float.IsNaN(_value) || float.IsInfinity(_value))
        {
            throw new ValidationException(new FormatException("Infinite or NaN"));
        }
        return BigDecimal.ValueOf((double)_value);
    }

    /// <summary>The exact value as a decimal.</summary>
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
        if (float.IsNaN(_value))
        {
            return AtomicSortComparer.CollationKeyNaN.GetHashCode();
        }
        if (float.IsInfinity(_value))
        {
            return JavaNumbers.DoubleHashCode(ToDouble());
        }
        if (IsWholeNumber && _value > int.MinValue && _value < int.MaxValue)
        {
            return (int)_value;
        }
        return JavaNumbers.DoubleHashCode(ToDouble());
    }

    /// <inheritdoc/>
    public override bool IsNaN => float.IsNaN(_value);

    /// <summary>False for zero and NaN, otherwise true.</summary>
    public override bool EffectiveBooleanValue() => _value != 0.0 && !float.IsNaN(_value);

    /// <summary>The value cast to a string by the XPath rules.</summary>
    public override UnicodeString PrimitiveStringValue => FloatToString(_value);

    /// <summary>The canonical form in XML Schema, which always has an exponent.</summary>
    public override UnicodeString CanonicalLexicalRepresentation => FloatingPointConverter.AppendFloat(_value, true);

    /// <summary>
    /// A float cast to a string by the XPath rules: with an exponent only outside the range 1e-6
    /// to 1e6.
    /// </summary>
    public static UnicodeString FloatToString(float value) => FloatingPointConverter.AppendFloat(value, false);

    /// <inheritdoc/>
    public override NumericValue Negate() => new FloatValue(-_value);

    /// <inheritdoc/>
    public override NumericValue Floor() => new FloatValue((float)JavaNumbers.Floor(_value));

    /// <inheritdoc/>
    public override NumericValue Ceiling() => new FloatValue((float)JavaNumbers.Ceiling(_value));

    /// <inheritdoc/>
    public override NumericValue Round(int scale)
    {
        if (float.IsNaN(_value) || float.IsInfinity(_value) || _value == 0.0)
        {
            // Zero includes negative zero, which stays as it is.
            return this;
        }
        if (scale == 0 && _value > int.MinValue && _value < int.MaxValue)
        {
            if (_value is >= -0.5f and < 0.0f)
            {
                return new FloatValue(-0.0f);
            }
            return new FloatValue(JavaNumbers.Round(_value));
        }
        var d = (DoubleValue)new DoubleValue(ToDouble()).Round(scale);
        return new FloatValue(d.ToFloat());
    }

    /// <inheritdoc/>
    public override NumericValue Round(int scale, RoundingRule roundingRule)
    {
        var d = (DoubleValue)new DoubleValue(ToDouble()).Round(scale, roundingRule);
        return new FloatValue(d.ToFloat());
    }

    /// <summary>-1, 0 or +1 by the sign; 0 for NaN and negative zero.</summary>
    public override int Signum => float.IsNaN(_value) ? 0 : CompareTo(0);

    /// <inheritdoc/>
    public override bool IsNegativeZero => _value == 0.0 && JavaNumbers.FloatToIntBits(_value) < 0;

    /// <inheritdoc/>
    public override bool IsWholeNumber => _value == Math.Floor(_value) && !float.IsInfinity(_value);

    /// <inheritdoc/>
    public override int AsSubscript() =>
        IsWholeNumber && _value > 0 && _value <= int.MaxValue ? JavaNumbers.DoubleToInt(_value) : -1;

    /// <inheritdoc/>
    public override NumericValue Abs() => _value > 0.0 ? this : new FloatValue(Math.Abs(_value));

    /// <inheritdoc/>
    public override int CompareTo(IXPathComparable? other)
    {
        switch (other)
        {
            case FloatValue f:
                if (_value == f._value)
                {
                    return 0;
                }
                return _value < f._value ? -1 : +1;
            case DoubleValue:
                return base.CompareTo(other);
            case NumericValue n:
                return CompareTo((FloatValue)Converter.NumericToFloat.Instance.ConvertValue(n));
            default:
                throw new InvalidCastException("Cannot compare xs:float to " + other);
        }
    }

    /// <inheritdoc/>
    public override int CompareTo(long other)
    {
        float otherFloat = other;
        if (_value == otherFloat)
        {
            return 0;
        }
        return _value < otherFloat ? -1 : +1;
    }

    /// <inheritdoc/>
    public override int TransitiveCompareTo(NumericValue other)
    {
        switch (other)
        {
            case null:
                throw new ArgumentNullException(nameof(other));
            case FloatValue or DoubleValue:
                var d1 = ToDouble();
                var d2 = other.ToDouble();
                if (d1 == d2)
                {
                    return 0; // positive and negative zero are equal
                }
                return JavaNumbers.Compare(d1, d2);
            case Int64Value:
                return CompareTo(other.ToLong());
            default:
                return -other.TransitiveCompareTo(this);
        }
    }

    /// <inheritdoc/>
    public override IAtomicMatchKey AsMapKey(int specVersion)
    {
        if (float.IsNaN(_value))
        {
            return AtomicSortComparer.CollationKeyNaN;
        }
        if (float.IsInfinity(_value))
        {
            return this;
        }
        if (Math.Floor(_value) == _value && _value >= int.MinValue && _value <= int.MaxValue)
        {
            return new Int32MapKey(JavaNumbers.DoubleToInt(_value));
        }
        return new BigDecimalMapKey(BigDecimal.FromDouble(_value));
    }

    /// <summary>
    /// Whether the other value is a float with the same value. NaN is identical to itself, and
    /// positive and negative zero are identical.
    /// </summary>
    public override bool IsIdentical(AtomicValue v) =>
        v is FloatValue f && (IsNaN ? f.IsNaN : !f.IsNaN && CompareTo(f) == 0);
}
