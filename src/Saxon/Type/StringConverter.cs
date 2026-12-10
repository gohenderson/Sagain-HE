// Ported from net/sf/saxon/type/StringConverter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>
/// A <see cref="Converter"/> from xs:string (or xs:untypedAtomic, which converts the same way),
/// taking the string directly rather than wrapped in a <see cref="StringValue"/>. Every converter
/// from xs:string is one of these. It can also check that a string is valid for the target type
/// without converting it.
/// </summary>
#pragma warning disable CA1034 // Nested types keep Java's structure: StringConverter.StringToDecimal and so on.
public abstract class StringConverter : Converter
{
    /// <summary>Creates a string converter.</summary>
    protected StringConverter()
    {
    }

    /// <summary>Creates a string converter with the given conversion rules.</summary>
    protected StringConverter(ConversionRules? rules)
        : base(rules)
    {
    }

    /// <summary>Converts a string to the target type.</summary>
    /// <returns>The value, or a <see cref="ValidationFailure"/> if the string isn't valid.</returns>
    public abstract IConversionResult ConvertString(UnicodeString input);

    /// <summary>Checks a string against the target type without converting it.</summary>
    /// <returns>Null if the string is valid, otherwise the failure.</returns>
    public virtual ValidationFailure? Validate(UnicodeString input) => ConvertString(input) as ValidationFailure;

    /// <inheritdoc/>
    public override IConversionResult Convert(AtomicValue input) =>
        ConvertString((input ?? throw new ArgumentNullException(nameof(input))).UnicodeStringValue);

    /// <summary>
    /// Converts to a type derived from a type other than xs:string, keeping the original string for
    /// checking lexical facets such as pattern.
    /// </summary>
    public class StringToNonStringDerivedType : StringConverter
    {
        private readonly StringConverter _phaseOne;
        private readonly DownCastingConverter _phaseTwo;

        /// <summary>Creates a converter from the conversion to the base type and the check against the derived type.</summary>
        public StringToNonStringDerivedType(StringConverter phaseOne, DownCastingConverter phaseTwo)
        {
            _phaseOne = phaseOne ?? throw new ArgumentNullException(nameof(phaseOne));
            _phaseTwo = phaseTwo ?? throw new ArgumentNullException(nameof(phaseTwo));
        }

        /// <inheritdoc/>
        public override Converter SetNamespaceResolver(INamespaceResolver resolver) =>
            new StringToNonStringDerivedType(
                (StringConverter)_phaseOne.SetNamespaceResolver(resolver),
                (DownCastingConverter)_phaseTwo.SetNamespaceResolver(resolver));

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            try
            {
                input = _phaseTwo.TargetType.Preprocess(input);
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
            var temp = _phaseOne.ConvertString(input);
            if (temp is ValidationFailure)
            {
                return temp;
            }
            return _phaseTwo.Convert((AtomicValue)temp, input);
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input)
        {
            try
            {
                input = _phaseTwo.TargetType.Preprocess(input);
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
            var temp = _phaseOne.ConvertString(input);
            if (temp is ValidationFailure f)
            {
                return f;
            }
            return _phaseTwo.Validate((AtomicValue)temp, input);
        }
    }

    /// <summary>Converts to xs:string.</summary>
    public class StringToString : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToString Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            new StringValue((input ?? throw new ArgumentNullException(nameof(input))).UnicodeStringValue.Tidy());

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            new StringValue((input ?? throw new ArgumentNullException(nameof(input))).Tidy());

        /// <summary>Null: every string is valid.</summary>
        public override ValidationFailure? Validate(UnicodeString input) => null;

        /// <summary>True.</summary>
        public override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Converts to xs:untypedAtomic.</summary>
    public class StringToUntypedAtomic : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToUntypedAtomic Instance = new();

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input) =>
            StringValue.MakeUntypedAtomic((input ?? throw new ArgumentNullException(nameof(input))).UnicodeStringValue);

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => StringValue.MakeUntypedAtomic(input);

        /// <summary>Null: every string is valid.</summary>
        public override ValidationFailure? Validate(UnicodeString input) => null;

        /// <summary>True.</summary>
        public override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Converts to xs:normalizedString.</summary>
    public class StringToNormalizedString : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToNormalizedString Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            new StringValue(Whitespace.NormalizeWhitespace(input).Tidy(), BuiltInAtomicType.NormalizedString);

        /// <summary>Null: every string is valid.</summary>
        public override ValidationFailure? Validate(UnicodeString input) => null;

        /// <summary>True.</summary>
        public override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Converts to xs:token.</summary>
    public class StringToToken : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToToken Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            new StringValue(Whitespace.CollapseWhitespace(input).Tidy(), BuiltInAtomicType.Token);

        /// <summary>Null: every string is valid.</summary>
        public override ValidationFailure? Validate(UnicodeString input) => null;

        /// <summary>True.</summary>
        public override bool IsAlwaysSuccessful => true;
    }

    /// <summary>Converts to xs:language.</summary>
    /// <remarks>
    /// Java matches the pattern <c>[a-zA-Z]{1,8}(-[a-zA-Z0-9]{1,8})*</c> (erratum E2-25 to XML
    /// Schema Part 2) with Saxon's regular expression engine, which isn't ported yet; this checks
    /// the same pattern by hand.
    /// </remarks>
    public class StringToLanguage : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToLanguage Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var trimmed = Whitespace.Trim(input);
            if (!IsLanguage(trimmed))
            {
                return new ValidationFailure("The value '" + input + "' is not a valid xs:language");
            }
            return new StringValue(trimmed, BuiltInAtomicType.Language);
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) =>
            IsLanguage(Whitespace.Trim(input)) ? null : new ValidationFailure("The value '" + input + "' is not a valid xs:language");

        private static bool IsLanguage(UnicodeString s)
        {
            var length = 0;
            var first = true;
            foreach (var c in s.CodePoints())
            {
                if (c == '-')
                {
                    if (length == 0)
                    {
                        return false;
                    }
                    first = false;
                    length = 0;
                }
                else if (c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') || (!first && c is >= '0' and <= '9'))
                {
                    if (++length > 8)
                    {
                        return false;
                    }
                }
                else
                {
                    return false;
                }
            }
            return length > 0;
        }
    }

    /// <summary>Converts to xs:NCName, xs:ID, xs:IDREF or xs:ENTITY.</summary>
    public class StringToNCName : StringConverter
    {
        /// <summary>The converter to xs:ID.</summary>
        public static readonly StringToNCName ToId = new(BuiltInAtomicType.Id);

        /// <summary>The converter to xs:ENTITY.</summary>
        public static readonly StringToNCName ToEntity = new(BuiltInAtomicType.Entity);

        /// <summary>The converter to xs:NCName.</summary>
        public static readonly StringToNCName ToNCName = new(BuiltInAtomicType.NCName);

        /// <summary>The converter to xs:IDREF.</summary>
        public static readonly StringToNCName ToIdref = new(BuiltInAtomicType.IdRef);

        /// <summary>Creates a converter to the given type.</summary>
        public StringToNCName(IAtomicType targetType)
        {
            TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        }

        /// <summary>The target type.</summary>
        protected IAtomicType TargetType { get; }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var trimmed = Whitespace.Trim(input);
            if (NameChecker.IsValidNCName(trimmed.CodePoints()))
            {
                return new StringValue(trimmed, TargetType);
            }
            return new ValidationFailure("The value '" + input + "' is not a valid " + TargetType.DisplayName);
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) =>
            NameChecker.IsValidNCName(Whitespace.Trim(input).CodePoints())
                ? null
                : new ValidationFailure("The value '" + input + "' is not a valid " + TargetType.DisplayName);
    }

    /// <summary>Converts to xs:NMTOKEN.</summary>
    /// <remarks>Java's name is <c>StringToNMTOKEN</c>.</remarks>
    public class StringToNmtoken : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToNmtoken Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var trimmed = Whitespace.Trim(input);
            if (NameChecker.IsValidNmtoken(trimmed))
            {
                return new StringValue(trimmed, BuiltInAtomicType.Nmtoken);
            }
            return new ValidationFailure("The value '" + input + "' is not a valid xs:NMTOKEN");
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) =>
            NameChecker.IsValidNmtoken(Whitespace.Trim(input))
                ? null
                : new ValidationFailure("The value '" + input + "' is not a valid xs:NMTOKEN");
    }

    /// <summary>Converts to xs:Name.</summary>
    public class StringToName : StringToNCName
    {
        /// <summary>The instance.</summary>
        public static readonly StringToName Instance = new();

        /// <summary>Creates the converter.</summary>
        public StringToName()
            : base(BuiltInAtomicType.Name)
        {
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var vf = Validate(input);
            return vf ?? (IConversionResult)new StringValue(Whitespace.Trim(input), BuiltInAtomicType.Name);
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input)
        {
            // Valid if it's an NCName, or if it is one with any colons replaced by underscores.
            var trimmed = Whitespace.Trim(input);
            if (NameChecker.IsValidNCName(trimmed.CodePoints()))
            {
                return null;
            }
            if (NameChecker.IsValidNCName(trimmed.ToString().Replace(':', '_')))
            {
                return null;
            }
            return new ValidationFailure("The value '" + trimmed + "' is not a valid xs:Name");
        }
    }

    /// <summary>Converts to a user-defined type derived directly from xs:string.</summary>
    public class StringToStringSubtype : StringConverter
    {
        private readonly IAtomicType _targetType;
        private readonly int _whitespaceAction;

        /// <summary>Creates a converter to the given type.</summary>
        public StringToStringSubtype(ConversionRules rules, IAtomicType targetType)
            : base(rules)
        {
            _targetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
            _whitespaceAction = targetType.WhitespaceAction;
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var cs = Whitespace.ApplyWhitespaceNormalization(_whitespaceAction, input);
            try
            {
                cs = _targetType.Preprocess(cs);
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
            var f = _targetType.Validate(new StringValue(cs), cs, ConversionRules!);
            return f ?? (IConversionResult)new StringValue(cs, _targetType);
        }

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input)
        {
            var cs = Whitespace.ApplyWhitespaceNormalization(_whitespaceAction, input);
            try
            {
                cs = _targetType.Preprocess(cs);
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
            return _targetType.Validate(new StringValue(cs), cs, ConversionRules!);
        }
    }

    /// <summary>Converts to a user-defined type derived from a built-in subtype of xs:string.</summary>
    public class StringToDerivedStringSubtype : StringConverter
    {
        private readonly IAtomicType _targetType;
        private readonly StringConverter _builtInValidator;
        private readonly int _whitespaceAction;

        /// <summary>Creates a converter to the given type.</summary>
        public StringToDerivedStringSubtype(ConversionRules rules, IAtomicType targetType)
            : base(rules)
        {
            _targetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
            _whitespaceAction = targetType.WhitespaceAction;
            _builtInValidator = ((IAtomicType)targetType.BuiltInBaseType!).GetStringConverter(rules);
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var cs = Whitespace.ApplyWhitespaceNormalization(_whitespaceAction, input);
            var f = _builtInValidator.Validate(cs);
            if (f is not null)
            {
                return f;
            }
            try
            {
                cs = _targetType.Preprocess(cs);
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
            f = _targetType.Validate(new StringValue(cs), cs, ConversionRules!);
            return f ?? (IConversionResult)new StringValue(cs, _targetType);
        }
    }

    /// <summary>Converts to xs:float.</summary>
    /// <remarks>
    /// As in the Java, the string is converted to a double and then to a float, so a value can be
    /// rounded twice.
    /// </remarks>
    public class StringToFloat : StringConverter
    {
        /// <summary>Creates a converter with the given conversion rules.</summary>
        public StringToFloat(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            try
            {
                var flt = (float)ConversionRules!.StringToDoubleConverter.StringToNumber(input);
                return new FloatValue(flt);
            }
            catch (FormatException)
            {
                return new ValidationFailure("Cannot convert string to float: " + input, "FORG0001");
            }
        }
    }

    /// <summary>Converts to xs:decimal.</summary>
    public class StringToDecimal : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToDecimal Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            BigDecimalValue.MakeDecimalValue((input ?? throw new ArgumentNullException(nameof(input))).ToString(), true);

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) =>
            BigDecimalValue.CastableAsDecimal((input ?? throw new ArgumentNullException(nameof(input))).ToString())
                ? null
                : new ValidationFailure("Cannot convert string to decimal: " + input);
    }

    /// <summary>Converts to xs:integer.</summary>
    public class StringToInteger : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToInteger Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            IntegerValue.StringToInteger((input ?? throw new ArgumentNullException(nameof(input))).ToString());

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) => IntegerValue.CastableAsInteger(input);
    }

    /// <summary>Converts to a built-in subtype of xs:integer.</summary>
    public class StringToIntegerSubtype : StringConverter
    {
        private readonly BuiltInAtomicType _targetType;

        /// <summary>Creates a converter to the given subtype.</summary>
        public StringToIntegerSubtype(BuiltInAtomicType targetType)
        {
            _targetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var iv = IntegerValue.StringToInteger((input ?? throw new ArgumentNullException(nameof(input))).ToString());
            switch (iv)
            {
                case Int64Value i:
                    return IntegerValue.CheckRange(i.ToLong(), _targetType)
                        ? i.WithMetadata(_targetType)
                        : new ValidationFailure("Integer value is out of range for type " + _targetType);
                case BigIntegerValue b:
                    return IntegerValue.CheckBigRange(b.AsBigInteger(), _targetType)
                        ? b.WithMetadata(_targetType)
                        : new ValidationFailure("Integer value is out of range for type " + _targetType);
                default:
                    return iv;
            }
        }
    }

    /// <summary>Converts to xs:boolean.</summary>
    public class StringToBoolean : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToBoolean Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => BooleanValue.FromString(input);
    }

    /// <summary>Converts to xs:hexBinary.</summary>
    public class StringToHexBinary : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToHexBinary Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            try
            {
                return new HexBinaryValue(input);
            }
            catch (XPathException e)
            {
                return ValidationFailure.FromException(e);
            }
        }
    }

    /// <summary>Converts to xs:base64Binary.</summary>
    public class StringToBase64Binary : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToBase64Binary Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            try
            {
                return new Base64BinaryValue(input);
            }
            catch (XPathException e)
            {
                return ValidationFailure.FromException(e);
            }
        }
    }

    /// <summary>Converts to xs:anyURI, checking it with the conversion rules' URI checker.</summary>
    /// <remarks>Java's name is <c>StringToAnyURI</c>.</remarks>
    public class StringToAnyUri : StringConverter
    {
        /// <summary>Creates a converter with the given conversion rules.</summary>
        public StringToAnyUri(ConversionRules rules)
            : base(rules)
        {
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) =>
            ConversionRules!.IsValidUri((input ?? throw new ArgumentNullException(nameof(input))).ToString())
                ? new AnyUriValue(input)
                : new ValidationFailure("Invalid URI: " + input);

        /// <inheritdoc/>
        public override ValidationFailure? Validate(UnicodeString input) =>
            ConversionRules!.IsValidUri((input ?? throw new ArgumentNullException(nameof(input))).ToString())
                ? null
                : new ValidationFailure("Invalid URI: " + input);
    }

    /// <summary>Converts to xs:duration.</summary>
    public class StringToDuration : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToDuration Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => DurationValue.MakeDuration(input);
    }

    /// <summary>Converts to xs:dayTimeDuration.</summary>
    public class StringToDayTimeDuration : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToDayTimeDuration Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => DayTimeDurationValue.MakeDayTimeDurationValue(input);
    }

    /// <summary>Converts to xs:yearMonthDuration.</summary>
    public class StringToYearMonthDuration : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToYearMonthDuration Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => YearMonthDurationValue.MakeYearMonthDurationValue(input);
    }

    /// <summary>Converts to xs:gMonth.</summary>
    public class StringToGMonth : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToGMonth Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => GMonthValue.MakeGMonthValue(input);
    }

    /// <summary>Converts to xs:gMonthDay.</summary>
    public class StringToGMonthDay : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToGMonthDay Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => GMonthDayValue.MakeGMonthDayValue(input);
    }

    /// <summary>Converts to xs:gDay.</summary>
    public class StringToGDay : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToGDay Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => GDayValue.MakeGDayValue(input);
    }

    /// <summary>Converts to xs:time.</summary>
    public class StringToTime : StringConverter
    {
        /// <summary>The instance.</summary>
        public static readonly StringToTime Instance = new();

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => TimeValue.MakeTimeValue(input);
    }

    /// <summary>Converts to xs:dateTime, by the given conversion rules (which say whether year zero is allowed).</summary>
    public class StringToDateTime : StringConverter
    {
        /// <summary>A converter using the given rules.</summary>
        public StringToDateTime(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        private ConversionRules Rules => ConversionRules!;

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => DateTimeValue.MakeDateTimeValue(input, Rules);
    }

    /// <summary>Converts to xs:date, by the given conversion rules (which say whether year zero is allowed).</summary>
    public class StringToDate : StringConverter
    {
        /// <summary>A converter using the given rules.</summary>
        public StringToDate(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        private ConversionRules Rules => ConversionRules!;

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => DateValue.TryParseDate((input ?? throw new ArgumentNullException(nameof(input))).ToString(), Rules.AllowYearZero);
    }

    /// <summary>Converts to xs:gYearMonth, by the given conversion rules (which say whether year zero is allowed).</summary>
    public class StringToGYearMonth : StringConverter
    {
        /// <summary>A converter using the given rules.</summary>
        public StringToGYearMonth(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        private ConversionRules Rules => ConversionRules!;

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => GYearMonthValue.MakeGYearMonthValue(input, Rules);
    }

    /// <summary>Converts to xs:gYear, by the given conversion rules (which say whether year zero is allowed).</summary>
    public class StringToGYear : StringConverter
    {
        /// <summary>A converter using the given rules.</summary>
        public StringToGYear(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        private ConversionRules Rules => ConversionRules!;

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input) => GYearValue.MakeGYearValue(input, Rules);
    }

    /// <summary>Converts to xs:dateTimeStamp: an xs:dateTime that must have a timezone.</summary>
    public class StringToDateTimeStamp : StringConverter
    {
        /// <summary>A converter using the given rules.</summary>
        public StringToDateTimeStamp(ConversionRules rules)
            : base(rules ?? throw new ArgumentNullException(nameof(rules)))
        {
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            var val = DateTimeValue.MakeDateTimeValue(input, ConversionRules!);
            if (val is DateTimeValue dtv)
            {
                if (!dtv.HasTimezone)
                {
                    return new ValidationFailure("Supplied DateTimeStamp value " + input + " has no time zone");
                }
                val = dtv.WithMetadata(BuiltInAtomicType.DateTimeStamp);
            }
            return val;
        }
    }

    /// <summary>
    /// Converts to xs:QName, resolving the prefix with a namespace resolver (which
    /// <see cref="SetNamespaceResolver"/> supplies).
    /// </summary>
    public class StringToQName : StringConverter
    {
        private INamespaceResolver? _nsResolver;

        /// <summary>A converter using the given rules, with no namespace resolver yet.</summary>
        public StringToQName(ConversionRules rules)
            : base(rules)
        {
        }

        /// <summary>A copy of this converter that resolves prefixes with the given resolver.</summary>
        public override Converter SetNamespaceResolver(INamespaceResolver resolver) =>
            new StringToQName(ConversionRules!) { _nsResolver = resolver };

        /// <inheritdoc/>
        public override INamespaceResolver? NamespaceResolver => _nsResolver;

        /// <inheritdoc/>
        /// <exception cref="NotSupportedException">There is no namespace resolver.</exception>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            if (_nsResolver is null)
            {
                throw new NotSupportedException("Cannot validate a QName without a namespace resolver");
            }
            try
            {
                var parts = NameChecker.GetQNameParts(Whitespace.Trim((input ?? throw new ArgumentNullException(nameof(input))).ToString()));
                var uri = _nsResolver.GetUriForPrefix(parts[0], true);
                if (uri is null)
                {
                    return new ValidationFailure("Namespace prefix " + Err.Wrap(parts[0]) + " has not been declared", "FONS0004");
                }
                return new QNameValue(parts[0], uri, parts[1], BuiltInAtomicType.QName, false);
            }
            catch (QNameException)
            {
                return new ValidationFailure("Invalid lexical QName " + Err.Wrap(input));
            }
            catch (XPathException err)
            {
                return new ValidationFailure(err.Message);
            }
        }
    }

    /// <summary>
    /// Converts to xs:NOTATION, resolving the prefix with a namespace resolver (which
    /// <see cref="SetNamespaceResolver"/> supplies).
    /// </summary>
    public class StringToNotation : StringConverter
    {
        private INamespaceResolver? _nsResolver;

        /// <summary>A converter using the given rules, with no namespace resolver yet.</summary>
        public StringToNotation(ConversionRules rules)
            : base(rules)
        {
        }

        /// <summary>A copy of this converter that resolves prefixes with the given resolver.</summary>
        public override Converter SetNamespaceResolver(INamespaceResolver resolver) =>
            new StringToNotation(ConversionRules!) { _nsResolver = resolver };

        /// <inheritdoc/>
        public override INamespaceResolver? NamespaceResolver => _nsResolver;

        /// <inheritdoc/>
        /// <exception cref="NotSupportedException">There is no namespace resolver.</exception>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            if (_nsResolver is null)
            {
                throw new NotSupportedException("Cannot validate a NOTATION without a namespace resolver");
            }
            try
            {
                var parts = NameChecker.GetQNameParts(Whitespace.Trim((input ?? throw new ArgumentNullException(nameof(input))).ToString()));
                var uri = _nsResolver.GetUriForPrefix(parts[0], true);
                if (uri is null)
                {
                    return new ValidationFailure("Namespace prefix " + Err.Wrap(parts[0]) + " has not been declared");
                }
                // As in the Java, there is no check that the notation is declared: only the
                // enumeration facet of a type derived from xs:NOTATION needs that, and the schema
                // compiler handles it.
                return new NotationValue(parts[0], uri, parts[1], false);
            }
            catch (QNameException)
            {
                return new ValidationFailure("Invalid lexical QName " + Err.Wrap(input));
            }
            catch (XPathException err)
            {
                return new ValidationFailure(err.Message);
            }
        }
    }

    /// <summary>Converts a string to a plain union type, such as <c>xs:numeric</c>.</summary>
    public class StringToUnionConverter : StringConverter
    {
        private readonly IPlainType _targetType;
        private readonly ConversionRules _rules;

        /// <summary>Creates the converter.</summary>
        /// <param name="targetType">The union type: a plain type that isn't namespace-sensitive.</param>
        /// <param name="rules">The conversion rules.</param>
        /// <exception cref="ArgumentException">The type isn't plain, or is namespace-sensitive.</exception>
        public StringToUnionConverter(IPlainType targetType, ConversionRules rules)
        {
            if (targetType is null)
            {
                throw new ArgumentNullException(nameof(targetType));
            }
            if (!targetType.IsPlainType)
            {
                throw new ArgumentException("Not a plain type", nameof(targetType));
            }
            if (targetType.IsNamespaceSensitive)
            {
                throw new ArgumentException("A namespace-sensitive type", nameof(targetType));
            }
            _targetType = targetType;
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        /// <inheritdoc/>
        public override IConversionResult ConvertString(UnicodeString input)
        {
            try
            {
                return ((IUnionType)_targetType).GetTypedValue(input, null, _rules).Head()!;
            }
            catch (ValidationException err)
            {
                return err.ValidationFailure;
            }
        }
    }
}
#pragma warning restore CA1034
