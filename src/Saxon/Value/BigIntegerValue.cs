// Ported from net/sf/saxon/value/BigIntegerValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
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
/// An xs:integer (or built-in subtype, including xs:unsignedLong) of any size, used for values that
/// don't fit comfortably in a long.
/// </summary>
internal sealed class BigIntegerValue : IntegerValue
{
    private static readonly BigInteger MaxIntBig = new(int.MaxValue);
    private static readonly BigInteger MinIntBig = new(int.MinValue);

    /// <summary>The largest long.</summary>
    public static readonly BigInteger MaxLong = new(long.MaxValue);

    /// <summary>The smallest long.</summary>
    public static readonly BigInteger MinLong = new(long.MinValue);

    /// <summary>The largest xs:unsignedLong, 2^64 - 1.</summary>
    public static readonly BigInteger MaxUnsignedLong = new(ulong.MaxValue);

    private readonly BigInteger _value;

    /// <summary>Creates an xs:integer.</summary>
    public BigIntegerValue(BigInteger value)
        : base(BuiltInAtomicType.Integer)
    {
        _value = value;
    }

    /// <summary>Creates an integer with the given type, which the caller has checked.</summary>
    public BigIntegerValue(BigInteger value, IAtomicType typeLabel)
        : base(typeLabel)
    {
        _value = value;
    }

    /// <summary>
    /// Creates an xs:integer from a long. A long normally belongs in an <see cref="Int64Value"/>;
    /// this is for arithmetic that needs both operands to be the same class.
    /// </summary>
    public BigIntegerValue(long value)
        : base(BuiltInAtomicType.Integer)
    {
        _value = new BigInteger(value);
    }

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
            ? new BigIntegerValue(_value, metadata.Type)
            : new BigDecimalValue(new BigDecimal(_value), metadata);
    }

    /// <inheritdoc/>
    public override ValidationFailure? ValidateAgainstSubType(BuiltInAtomicType type)
    {
        if (CheckBigRange(_value, type))
        {
            return null;
        }
        return new ValidationFailure("Integer value is out of range for subtype " + type.DisplayName, "FORG0001");
    }

    /// <inheritdoc/>
    public override int GetHashCode() =>
        IsWithinIntRange ? (int)_value : JavaNumbers.DoubleHashCode(ToDouble());

    /// <summary>The low 64 bits, as Java's <c>BigInteger.longValue()</c> gives.</summary>
    public override long ToLong() => JavaNumbers.LowBits(_value);

    /// <inheritdoc/>
    public override BigInteger AsBigInteger() => _value;

    /// <summary>Whether the value fits in a long.</summary>
    public bool IsWithinLongRange => _value >= MinLong && _value <= MaxLong;

    /// <summary>Whether the value fits in an int.</summary>
    public bool IsWithinIntRange => _value >= MinIntBig && _value <= MaxIntBig;

    /// <summary>The value as a decimal.</summary>
    public BigDecimal AsDecimal() => new(_value);

    /// <summary>True unless the value is zero.</summary>
    public override bool EffectiveBooleanValue() => !_value.IsZero;

    /// <inheritdoc/>
    public override IAtomicMatchKey AsMapKey(int specVersion) =>
        IsWithinIntRange ? new Int32MapKey((int)_value) : new BigDecimalMapKey(new BigDecimal(_value));

    /// <inheritdoc/>
    public override int CompareTo(IXPathComparable? other)
    {
        switch (other)
        {
            case BigIntegerValue b:
                return _value.CompareTo(b._value);
            case Int64Value i:
                return _value.CompareTo(new BigInteger(i.ToLong()));
            case BigDecimalValue d:
                return AsDecimal().CompareTo(d.ToBigDecimal());
            case NumericValue:
                return base.CompareTo(other);
            default:
                throw new InvalidCastException("Cannot compare xs:integer to " + other);
        }
    }

    /// <inheritdoc/>
    public override int CompareTo(long other) => other == 0 ? _value.Sign : _value.CompareTo(new BigInteger(other));

    /// <inheritdoc/>
    public override UnicodeString PrimitiveStringValue => BmpString.Of(_value.ToString(CultureInfo.InvariantCulture));

    /// <inheritdoc/>
    public override double ToDouble() => JavaNumbers.ToDouble(_value);

    /// <inheritdoc/>
    public override BigDecimal ToBigDecimal() => new(_value);

    /// <inheritdoc/>
    public override float ToFloat() => (float)ToDouble();

    /// <inheritdoc/>
    public override NumericValue Negate() => new BigIntegerValue(-_value);

    /// <inheritdoc/>
    public override NumericValue Floor() => this;

    /// <inheritdoc/>
    public override NumericValue Ceiling() => this;

    /// <inheritdoc/>
    public override NumericValue Round(int scale) => Round(scale, RoundingRule.HalfToCeiling);

    /// <inheritdoc/>
    public override NumericValue Round(int scale, RoundingRule roundingRule)
    {
        if (scale >= 0 || _value.IsZero)
        {
            return this;
        }
        var negative = _value.Sign < 0;
        // factor is 10 for scale -1, 100 for scale -2, and so on. As in Java, it's a long, so it
        // overflows for scales below -18.
        long factor = 1;
        for (long i = 1; i <= -scale; i++)
        {
            factor = unchecked(factor * 10);
        }
        var factorB = new BigInteger(factor);
        var towardsZero = BigInteger.Divide(_value, factorB) * factorB;
        if (towardsZero == _value)
        {
            return this;
        }
        var awayFromZero = negative ? towardsZero - factorB : towardsZero + factorB;
        var floor = negative ? awayFromZero : towardsZero;
        var ceiling = negative ? towardsZero : awayFromZero;
        var midpoint = floor + BigInteger.Divide(ceiling - floor, 2);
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
            RoundingRule.HalfToEven => MakeIntegerValue(midway ? (FloorMod(BigInteger.Divide(floor, factorB), 2).IsZero ? floor : ceiling) : nearest),
            _ => MakeIntegerValue(midway ? ceiling : nearest),
        };
    }

    // Java BigInteger.mod: the remainder, never negative.
    private static BigInteger FloorMod(BigInteger a, BigInteger m)
    {
        var r = BigInteger.Remainder(a, m);
        return r.Sign < 0 ? r + m : r;
    }

    /// <inheritdoc/>
    public override int Signum => _value.Sign;

    /// <inheritdoc/>
    public override NumericValue Abs() => _value.Sign >= 0 ? this : new BigIntegerValue(BigInteger.Abs(_value));

    /// <inheritdoc/>
    public override int AsSubscript() =>
        _value.Sign > 0 && _value <= MaxIntBig ? (int)ToLong() : -1;

    /// <inheritdoc/>
    public override IntegerValue Plus(IntegerValue other) =>
        MakeIntegerValue(_value + OtherValue(other));

    /// <inheritdoc/>
    public override IntegerValue Minus(IntegerValue other) =>
        MakeIntegerValue(_value - OtherValue(other));

    /// <inheritdoc/>
    public override IntegerValue Times(IntegerValue other) =>
        MakeIntegerValue(_value * OtherValue(other));

    private static BigInteger OtherValue(IntegerValue other) =>
        other switch
        {
            null => throw new ArgumentNullException(nameof(other)),
            BigIntegerValue b => b._value,
            _ => new BigInteger(other.ToLong()),
        };

    /// <inheritdoc/>
    public override NumericValue Div(IntegerValue other)
    {
        var a = new BigDecimalValue(new BigDecimal(_value));
        var b = new BigDecimalValue(new BigDecimal(OtherValue(other)));
        return Calculator.DecimalDivide(a, b);
    }

    /// <inheritdoc/>
    public override IntegerValue Mod(IntegerValue other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other.Signum == 0)
        {
            throw new XPathException("Integer modulo zero", "FOAR0001");
        }
        return MakeIntegerValue(BigInteger.Remainder(_value, OtherValue(other)));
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
        return MakeIntegerValue(BigInteger.Divide(_value, OtherValue(other)));
    }

    /// <summary>An <see cref="Int64Value"/> with the same type if the value fits comfortably in a long.</summary>
    public override IGroundedValue Reduce()
    {
        if (CompareTo(long.MaxValue) < 0 && CompareTo(long.MinValue) > 0)
        {
            return new Int64Value(ToLong(), ItemType);
        }
        return this;
    }
}
