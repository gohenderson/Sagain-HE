// Ported from net/sf/saxon/value/Int64Value.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:integer (or built-in subtype) in the range of a long.
/// </summary>
internal sealed class Int64Value : IntegerValue
{
    private static readonly Int64Value[] SmallIntegers = MakeSmallIntegers();

    /// <summary>-1.</summary>
    public static readonly Int64Value MinusOne = new(-1);

    /// <summary>0.</summary>
    public static readonly Int64Value Zero = SmallIntegers[0];

    /// <summary>+1.</summary>
    public static readonly Int64Value PlusOne = SmallIntegers[1];

    /// <summary>The largest 32-bit int.</summary>
    public static readonly Int64Value MaxInt = new(int.MaxValue);

    /// <summary>The largest long.</summary>
    public static readonly Int64Value MaxLong = new(long.MaxValue);

    /// <summary>The smallest long.</summary>
    public static readonly Int64Value MinLong = new(long.MinValue);

    private readonly long _value;

    /// <summary>Creates an xs:integer.</summary>
    public Int64Value(long value)
        : base(BuiltInAtomicType.Integer)
    {
        _value = value;
    }

    /// <summary>Creates an integer with the given type, which the caller has checked.</summary>
    public Int64Value(long value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        _value = value;
    }

    /// <summary>Creates an integer of a built-in subtype of xs:integer, checking the range if asked.</summary>
    /// <param name="value">The value.</param>
    /// <param name="typeLabel">The subtype.</param>
    /// <param name="check">False if the caller has already checked the value against the type.</param>
    /// <exception cref="XPathException">The value is out of range for the type (XPTY0004).</exception>
    public Int64Value(long value, BuiltInAtomicType typeLabel, bool check)
        : base(typeLabel)
    {
        _value = value;
        if (check && !CheckRange(value, typeLabel))
        {
            throw new XPathException("Integer value " + value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                     + " is out of range for the requested type " + typeLabel.Description)
                .WithErrorCode("XPTY0004").AsTypeError();
        }
    }

    private static Int64Value[] MakeSmallIntegers()
    {
        var result = new Int64Value[21];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = new Int64Value(i);
        }
        return result;
    }

    /// <summary>
    /// An xs:integer, shared for small values (so the result mustn't be given a type label in place).
    /// </summary>
    public static Int64Value MakeIntegerValue(long value) =>
        value is <= 20 and >= 0 ? SmallIntegers[(int)value] : new Int64Value(value);

    /// <summary>An integer of a derived type, without checking the value against the type.</summary>
    public static Int64Value MakeDerived(long value, IAtomicType type) => new(value, type);

    /// <summary>The integer -1, 0 or +1 by the sign of the argument.</summary>
    public static Int64Value SignumOf(long value)
    {
        if (value == 0)
        {
            return Zero;
        }
        return value < 0 ? MinusOne : PlusOne;
    }

    /// <inheritdoc/>
    public override int AsSubscript() => _value is > 0 and <= int.MaxValue ? (int)_value : -1;

    /// <summary>
    /// A copy with a different type label; a type not derived from xs:integer gives a decimal.
    /// </summary>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata)
    {
        if (metadata is null)
        {
            throw new ArgumentNullException(nameof(metadata));
        }
        return metadata.Type.PrimitiveType == StandardNames.XsInteger
            ? new Int64Value(_value, metadata)
            : new BigDecimalValue(_value).WithMetadata(metadata);
    }

    /// <inheritdoc/>
    public override ValidationFailure? ValidateAgainstSubType(BuiltInAtomicType type)
    {
        if (CheckRange(_value, type))
        {
            return null;
        }
        return new ValidationFailure("Value " + _value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                     + " cannot be converted to integer subtype " + type.Description, "FORG0001");
    }

    /// <inheritdoc/>
    public override int GetHashCode() =>
        _value is > int.MinValue and < int.MaxValue ? (int)_value : JavaNumbers.DoubleHashCode(ToDouble());

    /// <inheritdoc/>
    public override long ToLong() => _value;

    /// <summary>True unless the value is zero.</summary>
    public override bool EffectiveBooleanValue() => _value != 0;

    /// <inheritdoc/>
    public override int CompareTo(IXPathComparable? other)
    {
        switch (other)
        {
            case Int64Value i:
                return _value.CompareTo(i._value);
            case BigIntegerValue b:
                return new BigInteger(_value).CompareTo(b.AsBigInteger());
            case BigDecimalValue d:
                return BigDecimal.ValueOf(_value).CompareTo(d.ToBigDecimal());
            case NumericValue:
                return base.CompareTo(other);
            default:
                throw new InvalidCastException("Cannot compare xs:integer to " + other);
        }
    }

    /// <inheritdoc/>
    public override int TransitiveCompareTo(NumericValue other) =>
        other is Int64Value i ? CompareTo(i._value) : base.TransitiveCompareTo(other);

    /// <inheritdoc/>
    public override int CompareTo(long other) => _value.CompareTo(other);

    /// <inheritdoc/>
    public override UnicodeString PrimitiveStringValue => UnicodeString.FromLong(_value);

    /// <inheritdoc/>
    public override double ToDouble() => _value;

    /// <inheritdoc/>
    public override float ToFloat() => _value;

    /// <inheritdoc/>
    public override BigDecimal ToBigDecimal() => BigDecimal.ValueOf(_value);

    /// <inheritdoc/>
    public override NumericValue Negate() =>
        _value == long.MinValue ? MakeIntegerValue(new BigInteger(_value)).Negate() : new Int64Value(-_value);

    /// <inheritdoc/>
    public override NumericValue Floor() => this;

    /// <inheritdoc/>
    public override NumericValue Ceiling() => this;

    /// <inheritdoc/>
    public override NumericValue Round(int scale)
    {
        if (scale >= 0 || _value == 0)
        {
            return this;
        }
        if (scale < -15)
        {
            return new BigIntegerValue(_value).Round(scale);
        }
        // As in Java, the absolute value of long.MinValue is long.MinValue (Math.Abs would throw).
        var absolute = _value < 0 ? unchecked(-_value) : _value;
        long factor = 1;
        for (long i = 1; i <= -scale; i++)
        {
            factor *= 10;
        }
        var modulus = absolute % factor;
        var rval = absolute - modulus;
        var d = modulus * 2;
        if (_value > 0)
        {
            if (d >= factor)
            {
                rval += factor;
            }
        }
        else
        {
            if (d > factor)
            {
                rval += factor;
            }
            rval = -rval;
        }
        return new Int64Value(rval);
    }

    /// <inheritdoc/>
    public override NumericValue Round(int scale, RoundingRule roundingRule)
    {
        if (scale >= 0 || _value == 0)
        {
            return this;
        }
        if (scale < -15)
        {
            return new BigIntegerValue(_value).Round(scale, roundingRule);
        }
        var negative = _value < 0;
        // factor is 10 for scale -1, 100 for scale -2, and so on.
        long factor = 1;
        for (long i = 1; i <= -scale; i++)
        {
            factor *= 10;
        }
        var towardsZero = _value / factor * factor;
        if (towardsZero == _value)
        {
            return this;
        }
        var awayFromZero = negative ? towardsZero - factor : towardsZero + factor;
        var floor = negative ? awayFromZero : towardsZero;
        var ceiling = negative ? towardsZero : awayFromZero;
        var midpoint = floor + ((ceiling - floor) / 2);
        var midway = _value == midpoint;
        var nearest = _value > midpoint ? ceiling : floor;
        return roundingRule switch
        {
            RoundingRule.Floor => MakeIntegerValue(floor),
            RoundingRule.TowardZero => MakeIntegerValue(towardsZero),
            RoundingRule.Ceiling => MakeIntegerValue(ceiling),
            RoundingRule.AwayFromZero => MakeIntegerValue(awayFromZero),
            RoundingRule.HalfToFloor => MakeIntegerValue(midway ? floor : nearest),
            RoundingRule.HalfTowardZero => MakeIntegerValue(midway ? towardsZero : nearest),
            RoundingRule.HalfAwayFromZero => MakeIntegerValue(midway ? awayFromZero : nearest),
            RoundingRule.HalfToEven => MakeIntegerValue(midway ? (floor / factor % 2 == 0 ? floor : ceiling) : nearest),
            _ => MakeIntegerValue(midway ? ceiling : nearest),
        };
    }

    /// <inheritdoc/>
    public override int Signum => _value > 0 ? +1 : _value == 0 ? 0 : -1;

    /// <inheritdoc/>
    public override NumericValue Abs()
    {
        if (_value > 0)
        {
            return this;
        }
        return _value == long.MinValue
            ? new BigIntegerValue(BigInteger.Parse("9223372036854775808", System.Globalization.CultureInfo.InvariantCulture))
            : MakeIntegerValue(-_value);
    }

    /// <inheritdoc/>
    public override IntegerValue Plus(IntegerValue other)
    {
        // If either value is large, use big integer arithmetic to be safe.
        if (other is Int64Value o)
        {
            if (IsLarge(_value) || IsLarge(o._value))
            {
                return new BigIntegerValue(_value).Plus(new BigIntegerValue(o._value));
            }
            return MakeIntegerValue(_value + o._value);
        }
        return new BigIntegerValue(_value).Plus(other);
    }

    /// <inheritdoc/>
    public override IntegerValue Minus(IntegerValue other)
    {
        if (other is Int64Value o)
        {
            if (IsLarge(_value) || IsLarge(o._value))
            {
                return new BigIntegerValue(_value).Minus(new BigIntegerValue(o._value));
            }
            return MakeIntegerValue(_value - o._value);
        }
        return new BigIntegerValue(_value).Minus(other);
    }

    // Whether the top four bits aren't all the same, so adding or subtracting might overflow.
    private static bool IsLarge(long value)
    {
        var top = (value >> 60) & 0xf;
        return top != 0 && top != 0xf;
    }

    /// <inheritdoc/>
    public override IntegerValue Times(IntegerValue other)
    {
        if (other is Int64Value o)
        {
            if (NeedsLong || o.NeedsLong)
            {
                return new BigIntegerValue(_value).Times(new BigIntegerValue(o._value));
            }
            return MakeIntegerValue(_value * o._value);
        }
        return new BigIntegerValue(_value).Times(other);
    }

    /// <inheritdoc/>
    public override NumericValue Div(IntegerValue other)
    {
        if (other is Int64Value o)
        {
            var quotient = o._value;
            if (quotient == 0)
            {
                throw new XPathException("Integer division by zero", "FOAR0001");
            }
            if (NeedsLong || o.NeedsLong)
            {
                return new BigIntegerValue(_value).Div(new BigIntegerValue(quotient));
            }
            // Dividing two integers gives a decimal, but an integer if it divides exactly.
            return _value % quotient == 0
                ? MakeIntegerValue(_value / quotient)
                : Calculator.DecimalDivide(new BigDecimalValue(_value), new BigDecimalValue(quotient));
        }
        return new BigIntegerValue(_value).Div(other);
    }

    /// <inheritdoc/>
    public override IntegerValue Mod(IntegerValue other)
    {
        if (other is Int64Value o)
        {
            var quotient = o._value;
            if (quotient == 0)
            {
                throw new XPathException("Integer modulo zero", "FOAR0001");
            }
            if (NeedsLong || o.NeedsLong)
            {
                return new BigIntegerValue(_value).Mod(new BigIntegerValue(quotient));
            }
            return MakeIntegerValue(_value % quotient);
        }
        return new BigIntegerValue(_value).Mod(other);
    }

    /// <inheritdoc/>
    public override IntegerValue Idiv(IntegerValue other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other.Signum == 0)
        {
            throw new XPathException("Integer division by zero", "FOAR0001");
        }
        if (other is Int64Value o)
        {
            if (NeedsLong || o.NeedsLong)
            {
                return new BigIntegerValue(_value).Idiv(new BigIntegerValue(o._value));
            }
            return MakeIntegerValue(_value / o._value);
        }
        return new BigIntegerValue(_value).Idiv(other);
    }

    // Whether the value is outside the range of an int (Java isLong()).
    private bool NeedsLong => _value >> 31 != 0;

    /// <inheritdoc/>
    public override BigInteger AsBigInteger() => new(_value);

    /// <inheritdoc/>
    public override IAtomicMatchKey AsMapKey(int specVersion) =>
        _value is >= int.MinValue and <= int.MaxValue
            ? new Int32MapKey((int)_value)
            : new BigDecimalMapKey(BigDecimal.ValueOf(_value));
}
