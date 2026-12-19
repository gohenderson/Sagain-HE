// Ported from net/sf/saxon/type/Converter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// Converts atomic values from one type to another, implementing the casting rules for a pair of
/// source and target types.
/// </summary>
/// <remarks>
/// <para>Converters whose rules don't depend on the version of XSD or XPath are static instances,
/// such as <see cref="BooleanToDouble.Instance"/>; the others come from the factory methods of
/// <see cref="ConversionRules"/>. Every converter from xs:string is a <see cref="StringConverter"/>.</para>
/// <para>Java's <c>UnfailingConverter</c> narrows the return type of <c>convert</c> to
/// <c>AtomicValue</c>; .NET Framework has no covariant return types, so here an unfailing converter
/// implements <see cref="UnfailingConverter.ConvertValue"/>, which returns the value, and
/// <see cref="Convert(AtomicValue)"/> calls it.</para>
/// </remarks>
#pragma warning disable CA1034 // Nested types keep Java's structure: Converter.NumericToFloat and so on.
internal abstract class Converter
{
    /// <summary>
    /// Converts a value to a type. It's quicker to get a converter once and reuse it.
    /// </summary>
    /// <exception cref="ValidationException">The value can't be converted (FORG0001).</exception>
    public static AtomicValue Convert(AtomicValue value, IAtomicType targetType, ConversionRules rules)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        var converter = rules.GetConverter(value.PrimitiveType, targetType);
        if (converter is null)
        {
            throw new ValidationFailure("Cannot convert value from " + value.PrimitiveType + " to " + targetType, "FORG0001")
                .MakeException();
        }
        return converter.Convert(value).AsAtomic();
    }

    /// <summary>Creates a converter.</summary>
    protected Converter()
    {
    }

    /// <summary>Creates a converter with the given conversion rules.</summary>
    protected Converter(ConversionRules? rules)
    {
        ConversionRules = rules;
    }

    /// <summary>
    /// Converts a value of the source type to the target type. The result is undefined for a
    /// value of the wrong type: it may seem to work, or throw <see cref="InvalidCastException"/>.
    /// </summary>
    /// <returns>
    /// The converted value, or a <see cref="ValidationFailure"/> (not an exception, since failure
    /// doesn't always mean an error) if it can't be converted.
    /// </returns>
    public abstract IConversionResult Convert(AtomicValue input);

    /// <summary>The conversion rules this converter uses, if it needs them.</summary>
    public ConversionRules? ConversionRules { get; set; }

    /// <summary>Whether this converter always succeeds.</summary>
    public virtual bool IsAlwaysSuccessful => false;

    /// <summary>Whether this converter implements promotion rules.</summary>
    public virtual bool IsPromoter => false;

    /// <summary>
    /// A converter that uses the namespace resolver, for namespace-sensitive types such as QName
    /// and NOTATION; other converters return themselves unchanged.
    /// </summary>
    public virtual Converter SetNamespaceResolver(INamespaceResolver resolver) => this;

    /// <summary>The namespace resolver, if one has been supplied.</summary>
    public virtual INamespaceResolver? NamespaceResolver => null;

    /// <summary>A converter that always succeeds.</summary>
    public abstract class UnfailingConverter : Converter
    {
        /// <summary>Converts a value of the source type, which always succeeds (Java <c>convert</c>, which narrows the return type).</summary>
        public abstract AtomicValue ConvertValue(AtomicValue input);

        /// <inheritdoc/>
        public sealed override IConversionResult Convert(AtomicValue input) => ConvertValue(input);

        /// <summary>True.</summary>
        public sealed override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Returns the value unchanged.</summary>
    public class IdentityConverter : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly IdentityConverter Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) => input;

        /// <summary>True.</summary>
        public override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Converts to xs:error, which always fails.</summary>
    public class ConverterToError : Converter
    {
        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            new ValidationFailure("Conversion to xs:error always fails");
    }

    /// <summary>
    /// Changes only the type annotation. The caller makes sure the value is in the new type's value
    /// space.
    /// </summary>
    public class UpCastingConverter : UnfailingConverter
    {
        private readonly IAtomicType _newTypeAnnotation;

        /// <summary>Creates a converter to the given type.</summary>
        public UpCastingConverter(IAtomicType annotation)
        {
            _newTypeAnnotation = annotation ?? throw new ArgumentNullException(nameof(annotation));
        }

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            (input ?? throw new ArgumentNullException(nameof(input))).WithMetadata(_newTypeAnnotation);
    }

    /// <summary>Checks that a value of a supertype is valid for a subtype, and labels it with the subtype.</summary>
    public class DownCastingConverter : Converter
    {
        private readonly IAtomicType _newType;

        /// <summary>Creates a converter to the given subtype.</summary>
        public DownCastingConverter(IAtomicType annotation, ConversionRules rules)
            : base(rules)
        {
            _newType = annotation ?? throw new ArgumentNullException(nameof(annotation));
        }

        /// <summary>The subtype.</summary>
        public IAtomicType TargetType => _newType;

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            Convert(input, (input ?? throw new ArgumentNullException(nameof(input))).CanonicalLexicalRepresentation);

        /// <summary>Converts a value, given its lexical form for checking lexical facets such as pattern.</summary>
        public IConversionResult Convert(AtomicValue input, Str.UnicodeString lexicalForm)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            if (SaxonType.IsSubType(input.ItemType, _newType))
            {
                return input;
            }
            if (!input.UType.Equals(_newType.UType))
            {
                return new ValidationFailure("Cannot convert " + input.ToShortString() + " to " + _newType.DisplayName);
            }
            var f = _newType.Validate(input, lexicalForm, ConversionRules!);
            return f ?? (IConversionResult)input.WithMetadata(_newType);
        }

        /// <summary>Checks a value against the subtype without converting it.</summary>
        public ValidationFailure? Validate(AtomicValue input, Str.UnicodeString lexicalForm) =>
            _newType.Validate(input, lexicalForm, ConversionRules!);
    }

    /// <summary>Converts in two steps, by way of an intermediate type.</summary>
    public class TwoPhaseConverter : Converter
    {
        private readonly Converter _phaseOne;
        private readonly Converter _phaseTwo;

        /// <summary>Creates a converter from the two steps.</summary>
        public TwoPhaseConverter(Converter phaseOne, Converter phaseTwo)
        {
            _phaseOne = phaseOne ?? throw new ArgumentNullException(nameof(phaseOne));
            _phaseTwo = phaseTwo ?? throw new ArgumentNullException(nameof(phaseTwo));
        }

        /// <summary>A converter from the input type to the output type by way of the given type.</summary>
        /// <exception cref="ArgumentException">Either step isn't a possible conversion.</exception>
        public static TwoPhaseConverter MakeTwoPhaseConverter(
            IAtomicType inputType, IAtomicType viaType, IAtomicType outputType, ConversionRules rules)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            return new TwoPhaseConverter(
                rules.GetConverter(inputType, viaType) ?? throw new ArgumentException("No conversion to " + viaType, nameof(viaType)),
                rules.GetConverter(viaType, outputType) ?? throw new ArgumentException("No conversion to " + outputType, nameof(outputType)));
        }

        /// <inheritdoc/>
        public override Converter SetNamespaceResolver(INamespaceResolver resolver) =>
            new TwoPhaseConverter(_phaseOne.SetNamespaceResolver(resolver), _phaseTwo.SetNamespaceResolver(resolver));

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            var temp = _phaseOne.Convert(input);
            if (temp is ValidationFailure)
            {
                return temp;
            }
            var aTemp = (AtomicValue)temp;
            return _phaseTwo is DownCastingConverter d
                ? d.Convert(aTemp, aTemp.CanonicalLexicalRepresentation)
                : _phaseTwo.Convert(aTemp);
        }
    }

    /// <summary>Converts any value to xs:untypedAtomic.</summary>
    public class ToUntypedAtomicConverter : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly ToUntypedAtomicConverter Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            StringValue.MakeUntypedAtomic((input ?? throw new ArgumentNullException(nameof(input))).UnicodeStringValue);
    }

    /// <summary>Converts any value to xs:string.</summary>
    public class ToStringConverter : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly ToStringConverter Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new StringValue((input ?? throw new ArgumentNullException(nameof(input))).UnicodeStringValue.Tidy());
    }

    /// <summary>Converts any numeric value to xs:float.</summary>
    public class NumericToFloat : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly NumericToFloat Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) => new FloatValue(((NumericValue)input).ToFloat());
    }

    /// <summary>Converts xs:boolean to xs:float.</summary>
    public class BooleanToFloat : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly BooleanToFloat Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new FloatValue(((BooleanValue)input).BoolValue ? 1.0f : 0.0f);
    }

    /// <summary>Converts any numeric value to xs:double.</summary>
    public class NumericToDouble : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly NumericToDouble Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            input as DoubleValue ?? new DoubleValue(((NumericValue)input).ToDouble());
    }

    /// <summary>Converts xs:boolean to xs:double.</summary>
    public class BooleanToDouble : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly BooleanToDouble Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new DoubleValue(((BooleanValue)input).BoolValue ? 1.0e0 : 0.0e0);
    }

    /// <summary>Converts xs:double to xs:decimal (exactly); fails for NaN and infinity.</summary>
    public class DoubleToDecimal : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly DoubleToDecimal Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            try
            {
                return new BigDecimalValue(((DoubleValue)input).ToDouble());
            }
            catch (ValidationException e)
            {
                return e.ValidationFailure;
            }
        }
    }

    /// <summary>Converts xs:float to xs:decimal (exactly); fails for NaN and infinity.</summary>
    public class FloatToDecimal : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly FloatToDecimal Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            try
            {
                return new BigDecimalValue((double)((FloatValue)input).ToFloat());
            }
            catch (ValidationException e)
            {
                return e.ValidationFailure;
            }
        }
    }

    /// <summary>Converts xs:integer to xs:decimal.</summary>
    public class IntegerToDecimal : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly IntegerToDecimal Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            input is Int64Value i ? new BigDecimalValue(i.ToLong()) : new BigDecimalValue(((BigIntegerValue)input).AsDecimal());
    }

    /// <summary>Converts any numeric value to xs:decimal; fails for NaN and infinity.</summary>
    public class NumericToDecimal : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly NumericToDecimal Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            try
            {
                return new BigDecimalValue(((NumericValue)input).ToBigDecimal());
            }
            catch (ValidationException e)
            {
                return e.ValidationFailure;
            }
        }
    }

    /// <summary>Converts xs:boolean to xs:decimal.</summary>
    public class BooleanToDecimal : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly BooleanToDecimal Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            ((BooleanValue)input).BoolValue ? BigDecimalValue.One : BigDecimalValue.Zero;
    }

    /// <summary>Converts xs:double to xs:integer, truncating; fails for NaN and infinity.</summary>
    public class DoubleToInteger : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly DoubleToInteger Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            IntegerValue.FromDouble(((DoubleValue)input).ToDouble());
    }

    /// <summary>Converts xs:float to xs:integer, truncating; fails for NaN and infinity.</summary>
    public class FloatToInteger : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly FloatToInteger Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            // Saxon bug 7070.
            var f = (FloatValue)input;
            var value = f.ToFloat();
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return new ValidationFailure("Cannot convert " + Numerics.JavaNumbers.FloatToString(value) + " to integer", "FOCA0002");
            }
            if (value >= long.MinValue && value <= long.MaxValue)
            {
                return new Int64Value(f.Round(0, RoundingRule.TowardZero).ToLong());
            }
            // A float outside the range of a long has no fractional part.
            var bits = Numerics.JavaNumbers.FloatToIntBits(value);
            var mantissa = (bits & 0x007fffff) | 0x800000;
            var unbiasedExponent = ((bits & 0x7f800000) >> 23) - 127;
            var result = new BigInteger(mantissa) << (unbiasedExponent - 23);
            if (value < 0)
            {
                result = -result;
            }
            return new BigIntegerValue(result);
        }
    }

    /// <summary>
    /// Converts xs:decimal to xs:integer, truncating. An xs:integer is an xs:decimal, so this
    /// accepts integers too.
    /// </summary>
    public class DecimalToInteger : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DecimalToInteger Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            input as IntegerValue ?? IntegerValue.MakeIntegerValue(((DecimalValue)input).ToBigDecimal().ToBigInteger());
    }

    /// <summary>Converts any numeric value to xs:integer, truncating; fails for NaN and infinity.</summary>
    public class NumericToInteger : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly NumericToInteger Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            try
            {
                return input switch
                {
                    IntegerValue i => i,
                    DoubleValue d => DoubleToInteger.Instance.Convert(d),
                    FloatValue f => FloatToInteger.Instance.Convert(f),
                    _ => IntegerValue.MakeIntegerValue(((NumericValue)input).ToBigDecimal().ToBigInteger()),
                };
            }
            catch (ValidationException e)
            {
                return e.ValidationFailure;
            }
        }
    }

    /// <summary>Converts xs:boolean to xs:integer.</summary>
    public class BooleanToInteger : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly BooleanToInteger Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            ((BooleanValue)input).BoolValue ? Int64Value.PlusOne : Int64Value.Zero;
    }

    /// <summary>Converts a numeric value to xs:boolean (its effective boolean value).</summary>
    public class NumericToBoolean : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly NumericToBoolean Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            BooleanValue.Get(((NumericValue)input).EffectiveBooleanValue());
    }

    /// <summary>Converts xs:base64Binary to xs:hexBinary.</summary>
    public class Base64BinaryToHexBinary : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly Base64BinaryToHexBinary Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new HexBinaryValue(((Base64BinaryValue)input).Bytes.ToArray());
    }

    /// <summary>Converts xs:hexBinary to xs:base64Binary.</summary>
    public class HexBinaryToBase64Binary : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly HexBinaryToBase64Binary Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new Base64BinaryValue(((HexBinaryValue)input).Bytes.ToArray());
    }

    /// <summary>Implements the promotion rules to a required type of xs:double.</summary>
    public class PromoterToDouble : Converter
    {
        private StringConverter? _stringToDouble;

        /// <summary>Creates a promoter with the given conversion rules.</summary>
        public PromoterToDouble(ConversionRules rules)
            : base(rules)
        {
        }

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            switch (input)
            {
                case DoubleValue:
                    return input;
                case NumericValue n:
                    return new DoubleValue(n.ToDouble());
                case { IsUntypedAtomic: true }:
                    _stringToDouble ??= BuiltInAtomicType.Double.GetStringConverter(ConversionRules!);
                    return _stringToDouble.Convert(input);
                default:
                    return new ValidationFailure("Cannot promote non-numeric value to xs:double", "XPTY0004");
            }
        }

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Implements the promotion rules to a required type of xs:float.</summary>
    public class PromoterToFloat : Converter
    {
        private StringConverter? _stringToFloat;

        /// <summary>Creates a promoter with the given conversion rules.</summary>
        public PromoterToFloat(ConversionRules rules)
            : base(rules)
        {
        }

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            switch (input)
            {
                case FloatValue:
                    return input;
                case DoubleValue:
                    return new ValidationFailure("Cannot promote from xs:double to xs:float", "XPTY0004");
                case NumericValue n:
                    return new FloatValue((float)n.ToDouble());
                case { IsUntypedAtomic: true }:
                    _stringToFloat ??= BuiltInAtomicType.Float.GetStringConverter(ConversionRules!);
                    return _stringToFloat.Convert(input);
                default:
                    // Java's message says xs:double here too.
                    return new ValidationFailure("Cannot promote non-numeric value to xs:double", "XPTY0004");
            }
        }

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Implements the promotion rules from xs:anyURI (and xs:untypedAtomic) to xs:string.</summary>
    public class PromoterToString : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly PromoterToString Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            (input ?? throw new ArgumentNullException(nameof(input))).PrimitiveType.Fingerprint switch
            {
                StandardNames.XsString => input,
                StandardNames.XsAnyUri or StandardNames.XsUntypedAtomic => new StringValue(input.UnicodeStringValue),
                _ => new ValidationFailure("Required type is xs:string; supplied value is " + Err.Depict(input), "XPTY0004"),
            };

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Implements the promotion rules from xs:string (and xs:untypedAtomic) to xs:anyURI.</summary>
    /// <remarks>Java's name is <c>PromoterToAnyURI</c>.</remarks>
    public class PromoterToAnyUri : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly PromoterToAnyUri Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            (input ?? throw new ArgumentNullException(nameof(input))).PrimitiveType.Fingerprint switch
            {
                StandardNames.XsAnyUri => input,
                StandardNames.XsString or StandardNames.XsUntypedAtomic => new AnyUriValue(input.UnicodeStringValue),
                _ => new ValidationFailure("Required type is xs:anyURI; supplied value is " + Err.Depict(input), "XPTY0004"),
            };

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Implements the promotion rules from xs:base64Binary (and xs:untypedAtomic) to xs:hexBinary.</summary>
    public class PromoterToHexBinary : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly PromoterToHexBinary Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            (input ?? throw new ArgumentNullException(nameof(input))).PrimitiveType.Fingerprint switch
            {
                StandardNames.XsHexBinary => input,
                StandardNames.XsBase64Binary => new HexBinaryValue(((Base64BinaryValue)input).Bytes.ToArray()),
                StandardNames.XsUntypedAtomic => StringConverter.StringToHexBinary.Instance.ConvertString(input.UnicodeStringValue),
                _ => new ValidationFailure("Required type is xs:hexBinary; supplied value is " + Err.Depict(input), "XPTY0004"),
            };

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Implements the promotion rules from xs:hexBinary (and xs:untypedAtomic) to xs:base64Binary.</summary>
    public class PromoterToBase64Binary : Converter
    {
        /// <summary>The instance.</summary>
        public static readonly PromoterToBase64Binary Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            (input ?? throw new ArgumentNullException(nameof(input))).PrimitiveType.Fingerprint switch
            {
                StandardNames.XsBase64Binary => input,
                StandardNames.XsHexBinary => new Base64BinaryValue(((HexBinaryValue)input).Bytes.ToArray()),
                StandardNames.XsUntypedAtomic => StringConverter.StringToBase64Binary.Instance.ConvertString(input.UnicodeStringValue),
                _ => new ValidationFailure("Required type is xs:base64Binary; supplied value is " + Err.Depict(input), "XPTY0004"),
            };

        /// <summary>True.</summary>
        public override bool IsPromoter => true;
    }

    /// <summary>Converts xs:duration to xs:dayTimeDuration, keeping only the days and time.</summary>
    public class DurationToDayTimeDuration : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DurationToDayTimeDuration Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new DayTimeDurationValue(((DurationValue)(input ?? throw new ArgumentNullException(nameof(input)))).TotalSeconds);
    }

    /// <summary>Converts xs:duration to xs:yearMonthDuration, keeping only the years and months.</summary>
    public class DurationToYearMonthDuration : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DurationToYearMonthDuration Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            YearMonthDurationValue.FromMonths(((DurationValue)(input ?? throw new ArgumentNullException(nameof(input)))).TotalMonths);
    }

    /// <summary>Converts xs:dateTime to xs:date, keeping the timezone.</summary>
    public class DateTimeToDate : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToDate Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            DateFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:gDay.</summary>
    public class DateTimeToGDay : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToGDay Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            GDayFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:gMonth.</summary>
    public class DateTimeToGMonth : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToGMonth Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            GMonthFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:gMonthDay.</summary>
    public class DateTimeToGMonthDay : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToGMonthDay Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            GMonthDayFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:gYear.</summary>
    public class DateTimeToGYear : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToGYear Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            GYearFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:gYearMonth.</summary>
    public class DateTimeToGYearMonth : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToGYearMonth Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            GYearMonthFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:dateTime to xs:time, keeping the timezone.</summary>
    public class DateTimeToTime : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateTimeToTime Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            TimeFrom((DateTimeValue)(input ?? throw new ArgumentNullException(nameof(input))));
    }

    /// <summary>Converts xs:date to xs:dateTime: midnight at the start of the day.</summary>
    public class DateToDateTime : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly DateToDateTime Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            ((DateValue)(input ?? throw new ArgumentNullException(nameof(input)))).ToDateTime();
    }

    /// <summary>Converts xs:NOTATION to xs:QName.</summary>
    public class NotationToQName : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly NotationToQName Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new QNameValue(((NotationValue)(input ?? throw new ArgumentNullException(nameof(input)))).StructuredQName, BuiltInAtomicType.QName);
    }

    /// <summary>Converts xs:QName to xs:NOTATION.</summary>
    public class QNameToNotation : UnfailingConverter
    {
        /// <summary>The instance.</summary>
        public static readonly QNameToNotation Instance = new();

        /// <inheritdoc/>
        public override AtomicValue ConvertValue(AtomicValue input) =>
            new NotationValue(((QNameValue)(input ?? throw new ArgumentNullException(nameof(input)))).StructuredQName, BuiltInAtomicType.Notation);
    }

    private static DateValue DateFrom(DateTimeValue dt) => new(dt.Year, dt.Month, dt.Day, dt.TimezoneInMinutes);

    private static GDayValue GDayFrom(DateTimeValue dt) => new(dt.Day, dt.TimezoneInMinutes);

    private static GMonthValue GMonthFrom(DateTimeValue dt) => new(dt.Month, dt.TimezoneInMinutes);

    private static GMonthDayValue GMonthDayFrom(DateTimeValue dt) => new(dt.Month, dt.Day, dt.TimezoneInMinutes);

    private static GYearValue GYearFrom(DateTimeValue dt) => new(dt.Year, dt.TimezoneInMinutes);

    private static GYearMonthValue GYearMonthFrom(DateTimeValue dt) => new(dt.Year, dt.Month, dt.TimezoneInMinutes);

    private static TimeValue TimeFrom(DateTimeValue dt) => new(dt.Hour, dt.Minute, dt.Second, dt.TimezoneInMinutes, BuiltInAtomicType.Time);
}
#pragma warning restore CA1034
