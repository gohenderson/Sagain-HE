// Ported from net/sf/saxon/value/BigDecimalValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using System.Text;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:decimal that isn't an integer (integers are <see cref="IntegerValue"/>s).
/// </summary>
/// <remarks>
/// The value is held as a <see cref="BigDecimal"/> (the port's own, with Java's semantics) with
/// trailing zeros stripped.
/// </remarks>
internal sealed class BigDecimalValue : DecimalValue
{
    /// <summary>The minimum number of decimal places in the result of a decimal division.</summary>
    public const int DividePrecision = 18;

    private readonly BigDecimal _value;

    // Cached double value; NaN means not yet computed.
    private double _doubleValue = double.NaN;

    /// <summary>1000.</summary>
    public static readonly BigDecimal OneThousand = BigDecimal.ValueOf(1000);

    /// <summary>1,000,000.</summary>
    public static readonly BigDecimal OneMillion = BigDecimal.ValueOf(1_000_000);

    /// <summary>1,000,000,000.</summary>
    public static readonly BigDecimal OneBillion = BigDecimal.ValueOf(1_000_000_000);

    /// <summary>Decimal 0.</summary>
    public static readonly BigDecimalValue Zero = new(BigDecimal.Zero);

    /// <summary>Decimal 1.</summary>
    public static readonly BigDecimalValue One = new(BigDecimal.One);

    /// <summary>Decimal 2.</summary>
    public static readonly BigDecimalValue Two = new(BigDecimal.ValueOf(2));

    /// <summary>The smallest int.</summary>
    public static readonly BigDecimal MinInt = BigDecimal.ValueOf(int.MinValue);

    /// <summary>The largest int.</summary>
    public static readonly BigDecimal MaxInt = BigDecimal.ValueOf(int.MaxValue);

    /// <summary>60.</summary>
    public static readonly BigDecimal Sixty = BigDecimal.ValueOf(60);

    /// <summary>24.</summary>
    public static readonly BigDecimal HoursPerDay = BigDecimal.ValueOf(24);

    /// <summary>86,400.</summary>
    public static readonly BigDecimal SecondsPerDay = BigDecimal.ValueOf(24 * 60 * 60);

    /// <summary>3,600.</summary>
    public static readonly BigDecimal SecondsPerHour = BigDecimal.ValueOf(60 * 60);

    /// <summary>60.</summary>
    public static readonly BigDecimal SecondsPerMinute = Sixty;

    /// <summary>Creates an xs:decimal.</summary>
    public BigDecimalValue(BigDecimal value)
        : base(BuiltInAtomicType.Decimal)
    {
        _value = (value ?? throw new ArgumentNullException(nameof(value))).StripTrailingZeros();
    }

    /// <summary>Creates a decimal with the given type, which the caller has checked.</summary>
    public BigDecimalValue(BigDecimal value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        _value = (value ?? throw new ArgumentNullException(nameof(value))).StripTrailingZeros();
    }

    // For a value known to have no trailing zeros already.
    private BigDecimalValue(BigDecimal value, IAtomicMetadata typeLabel, bool alreadyScaled)
        : base(typeLabel)
    {
        _ = alreadyScaled;
        _value = value;
    }

    /// <summary>
    /// The exact value of a double, as an xs:decimal (so 0.1 gives 0.1000000000000000055511151231257827…).
    /// </summary>
    /// <exception cref="ValidationException">The double is NaN or infinite (FOCA0002).</exception>
    public BigDecimalValue(double value)
        : base(BuiltInAtomicType.Decimal)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ValidationFailure("Cannot convert double " + Err.Wrap(JavaNumbers.DoubleToString(value), Err.Value)
                                        + " to decimal", "FOCA0002").MakeException();
        }
        _value = BigDecimal.FromDouble(value);
    }

    /// <summary>Creates an xs:decimal from a long.</summary>
    public BigDecimalValue(long value)
        : base(BuiltInAtomicType.Decimal)
    {
        _value = BigDecimal.ValueOf(value);
    }

    /// <summary>Converts a string to a decimal.</summary>
    /// <param name="input">The string.</param>
    /// <param name="validate">Unused, as in the Java.</param>
    /// <returns>The value (an integer if the string has no decimal point), or the failure (FORG0001).</returns>
    public static IConversionResult MakeDecimalValue(string input, bool validate)
    {
        _ = validate;
        try
        {
            return Parse(input);
        }
        catch (FormatException err)
        {
            return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value)
                                         + " to xs:decimal: " + err.Message, "FORG0001");
        }
    }

    /// <summary>
    /// Parses a string as a decimal, allowing leading and trailing whitespace. A string with no
    /// decimal point and fewer than 16 digits gives an <see cref="Int64Value"/>.
    /// </summary>
    /// <exception cref="FormatException">The string isn't a decimal.</exception>
    public static NumericValue Parse(string input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var digits = new StringBuilder(input.Length);
        var scale = 0;
        // 0: initial whitespace; 1: after the sign or a digit; 3: after the decimal point;
        // 5: final whitespace.
        var state = 0;
        var foundDigit = false;
        var foundDot = false;
        foreach (var c in input)
        {
            switch (c)
            {
                case ' ' or '\t' or '\r' or '\n':
                    if (state != 0)
                    {
                        state = 5;
                    }
                    break;
                case '+':
                    if (state != 0)
                    {
                        throw new FormatException("unexpected sign");
                    }
                    state = 1;
                    break;
                case '-':
                    if (state != 0)
                    {
                        throw new FormatException("unexpected sign");
                    }
                    state = 1;
                    digits.Append(c);
                    break;
                case >= '0' and <= '9':
                    if (state == 0)
                    {
                        state = 1;
                    }
                    else if (state >= 3)
                    {
                        scale++;
                    }
                    if (state == 5)
                    {
                        throw new FormatException("contains embedded whitespace");
                    }
                    digits.Append(c);
                    foundDigit = true;
                    break;
                case '.':
                    if (state == 5)
                    {
                        throw new FormatException("contains embedded whitespace");
                    }
                    if (state >= 3)
                    {
                        throw new FormatException("more than one decimal point");
                    }
                    foundDot = true;
                    state = 3;
                    break;
                default:
                    throw new FormatException("invalid character '" + c + "'");
            }
        }
        if (!foundDigit)
        {
            throw new FormatException("no digits in value");
        }
        // Remove insignificant trailing zeros.
        while (scale > 0 && digits[digits.Length - 1] == '0')
        {
            digits.Length--;
            scale--;
        }
        if (digits.Length == 0 || (digits.Length == 1 && digits[0] == '-'))
        {
            return Zero;
        }
        var text = digits.ToString();
        if (!foundDot && digits.Length < 16)
        {
            // Simple cases such as xs:decimal('2') give an integer.
            return new Int64Value(long.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
        }
        var bigInt = BigInteger.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        return new BigDecimalValue(new BigDecimal(bigInt, scale));
    }

    /// <summary>
    /// Whether a string can be cast to a decimal: after trimming whitespace, an optional sign, then
    /// digits with an optional decimal point, or a decimal point and digits.
    /// </summary>
    /// <remarks>Java matches a regular expression; this checks the same pattern by hand.</remarks>
    public static bool CastableAsDecimal(string input)
    {
        var s = Whitespace.Trim(input ?? throw new ArgumentNullException(nameof(input)));
        var i = 0;
        if (i < s.Length && s[i] is '+' or '-')
        {
            i++;
        }
        var intDigits = 0;
        while (i < s.Length && s[i] is >= '0' and <= '9')
        {
            i++;
            intDigits++;
        }
        if (i == s.Length)
        {
            return intDigits > 0;
        }
        if (s[i] != '.')
        {
            return false;
        }
        i++;
        var fractionDigits = 0;
        while (i < s.Length && s[i] is >= '0' and <= '9')
        {
            i++;
            fractionDigits++;
        }
        return i == s.Length && (intDigits > 0 || fractionDigits > 0);
    }

    /// <summary>
    /// A copy with a different type label; a type derived from xs:integer gives an integer
    /// (truncated).
    /// </summary>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata)
    {
        if (metadata is null)
        {
            throw new ArgumentNullException(nameof(metadata));
        }
        if (ReferenceEquals(metadata.Type.PrimitiveAtomicType, BuiltInAtomicType.Integer))
        {
            return IntegerValue.MakeIntegerValue(_value.ToBigInteger()).WithMetadata(metadata);
        }
        return new BigDecimalValue(_value, metadata, true);
    }

    /// <summary>xs:decimal.</summary>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Decimal;

    /// <inheritdoc/>
    public override double ToDouble()
    {
        if (double.IsNaN(_doubleValue))
        {
            _doubleValue = _value.ToDouble();
        }
        return _doubleValue;
    }

    /// <inheritdoc/>
    public override float ToFloat() => (float)_value.ToDouble();

    /// <summary>The value as a long, by way of a double, as in the Java.</summary>
    public override long ToLong() => JavaNumbers.DoubleToLong(_value.ToDouble());

    /// <inheritdoc/>
    public override BigDecimal ToBigDecimal() => _value;

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var round = _value.StripTrailingZeros();
        if (IsWholeNumber)
        {
            var longVal = round.ToLong();
            if (longVal is > int.MinValue and < int.MaxValue)
            {
                return (int)longVal;
            }
        }
        return JavaNumbers.DoubleHashCode(ToDouble());
    }

    /// <summary>True unless the value is zero.</summary>
    public override bool EffectiveBooleanValue() => _value.Signum != 0;

    /// <summary>The canonical form in XML Schema, which always has a decimal point.</summary>
    public override UnicodeString CanonicalLexicalRepresentation
    {
        get
        {
            var s = UnicodeStringValue.Tidy();
            if (s.IndexOf('.') < 0)
            {
                s = s.Concat(StringConstants.PointZero);
            }
            return s;
        }
    }

    /// <inheritdoc/>
    public override UnicodeString PrimitiveStringValue =>
        BmpString.Of(DecimalToString(_value, new StringBuilder(16)).ToString());

    /// <summary>
    /// Appends a decimal formatted by the XPath rules: no exponent, and no trailing zeros after the
    /// decimal point beyond those the scale holds.
    /// </summary>
    public static StringBuilder DecimalToString(BigDecimal value, StringBuilder fsb)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (fsb is null)
        {
            throw new ArgumentNullException(nameof(fsb));
        }
        var scale = value.Scale;
        if (scale == 0)
        {
            return fsb.Append(value.ToString());
        }
        var s = BigInteger.Abs(value.UnscaledValue).ToString(CultureInfo.InvariantCulture);
        if (s == "0")
        {
            return fsb.Append('0');
        }
        if (value.Signum < 0)
        {
            fsb.Append('-');
        }
        if (scale < 0)
        {
            return fsb.Append(s).Append('0', -scale);
        }
        var len = s.Length;
        if (scale >= len)
        {
            return fsb.Append("0.").Append('0', scale - len).Append(s);
        }
        return fsb.Append(s, 0, len - scale).Append('.').Append(s, len - scale, scale);
    }

    /// <summary>As <see cref="DecimalToString"/>, appending to a <see cref="UnicodeBuilder"/>.</summary>
    public static UnicodeBuilder DecimalToUnicodeString(BigDecimal value, UnicodeBuilder fsb)
    {
        if (fsb is null)
        {
            throw new ArgumentNullException(nameof(fsb));
        }
        return fsb.Append(DecimalToString(value, new StringBuilder(16)).ToString());
    }

    /// <inheritdoc/>
    public override NumericValue Negate() => new BigDecimalValue(_value.Negate());

    /// <inheritdoc/>
    public override NumericValue Floor() => new BigDecimalValue(_value.SetScale(0, RoundingMode.Floor));

    /// <inheritdoc/>
    public override NumericValue Ceiling() => new BigDecimalValue(_value.SetScale(0, RoundingMode.Ceiling));

    /// <inheritdoc/>
    public override NumericValue Round(int scale)
    {
        // XPath rounds halves toward plus infinity, which isn't a BigDecimal rounding mode: positive
        // values use HalfUp and negative ones HalfDown ("up" being away from zero).
        if (scale >= _value.Scale)
        {
            return this;
        }
        return _value.Signum switch
        {
            -1 => new BigDecimalValue(_value.SetScale(scale, RoundingMode.HalfDown)),
            +1 => new BigDecimalValue(_value.SetScale(scale, RoundingMode.HalfUp)),
            _ => this,
        };
    }

    /// <inheritdoc/>
    public override NumericValue Round(int scale, RoundingRule roundingRule)
    {
        if (scale >= _value.Scale)
        {
            return this;
        }
        var mode = roundingRule switch
        {
            RoundingRule.Floor => RoundingMode.Floor,
            RoundingRule.Ceiling => RoundingMode.Ceiling,
            RoundingRule.AwayFromZero => RoundingMode.Up,
            RoundingRule.TowardZero => RoundingMode.Down,
            RoundingRule.HalfToFloor => Signum >= 0 ? RoundingMode.HalfDown : RoundingMode.HalfUp,
            RoundingRule.HalfTowardZero => RoundingMode.HalfDown,
            RoundingRule.HalfAwayFromZero => RoundingMode.HalfUp,
            RoundingRule.HalfToEven => RoundingMode.HalfEven,
            _ => Signum >= 0 ? RoundingMode.HalfUp : RoundingMode.HalfDown,
        };
        return new BigDecimalValue(_value.SetScale(scale, mode).StripTrailingZeros());
    }

    /// <inheritdoc/>
    public override int Signum => _value.Signum;

    /// <inheritdoc/>
    public override bool IsWholeNumber =>
        _value.Scale == 0 || _value.CompareTo(_value.SetScale(0, RoundingMode.Down)) == 0;

    /// <inheritdoc/>
    public override int AsSubscript() =>
        IsWholeNumber && _value.CompareTo(BigDecimal.Zero) > 0 && _value.CompareTo(MaxInt) <= 0 ? (int)ToLong() : -1;

    /// <inheritdoc/>
    public override NumericValue Abs() => _value.Signum > 0 ? this : new BigDecimalValue(_value.Negate());

    /// <inheritdoc/>
    public override int CompareTo(IXPathComparable? other)
    {
        switch (other)
        {
            case IntegerValue i:
                return _value.CompareTo(i.ToBigDecimal());
            case BigDecimalValue d:
                return _value.CompareTo(d._value);
            case FloatValue f:
                return -f.CompareTo(this);
            case NumericValue:
                return base.CompareTo(other);
            default:
                throw new InvalidCastException("Cannot compare xs:decimal to " + other);
        }
    }

    /// <inheritdoc/>
    public override int TransitiveCompareTo(NumericValue other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other is DecimalValue)
        {
            return _value.CompareTo(other.ToBigDecimal());
        }
        var dbl = other.ToDouble();
        if (double.IsInfinity(dbl))
        {
            return JavaNumbers.Compare(0.0e0, dbl);
        }
        return _value.CompareTo(BigDecimal.FromDouble(dbl));
    }

    /// <inheritdoc/>
    public override int CompareTo(long other) =>
        other == 0 ? _value.Signum : _value.CompareTo(BigDecimal.ValueOf(other));

    /// <inheritdoc/>
    public override IAtomicMatchKey AsMapKey(int specVersion)
    {
        if (IsWholeNumber && _value.CompareTo(MinInt) >= 0 && _value.CompareTo(MaxInt) <= 0)
        {
            return new Int32MapKey((int)ToLong());
        }
        return new BigDecimalMapKey(_value);
    }

    /// <summary>
    /// Whether the other value is the same decimal, ignoring the type annotation.
    /// </summary>
    public override bool IsIdentical(AtomicValue v) => v is DecimalValue && Equals(v);
}
