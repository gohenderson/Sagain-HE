// Ported from net/sf/saxon/lib/ConversionRules.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Lib;

/// <summary>
/// Rules for converting between atomic types, covering the differences between versions of the
/// W3C specifications: name syntax in XML 1.0 and 1.1, "+INF" as an xs:double in XSD 1.1, and so
/// on.
/// </summary>
/// <remarks>
/// <para>Java's getters and setters are properties here: <see cref="StringToDoubleConverter"/>,
/// <see cref="UriChecker"/> (Java <c>setURIChecker</c>, which has no getter) and
/// <see cref="AllowYearZero"/> (Java <c>isAllowYearZero</c>).</para>
/// <para>Conversions to and from the types whose values aren't ported yet (durations, dates,
/// times, the g* types, xs:QName and xs:NOTATION) throw <see cref="NotSupportedException"/>.</para>
/// </remarks>
public class ConversionRules
{
    /// <summary>
    /// The default rules, which since Saxon 9.9 are XSD 1.1's (year zero allowed in dates, "+INF"
    /// allowed as an xs:double). Changing them is inadvisable.
    /// </summary>
    public static readonly ConversionRules Default = new();

    /// <summary>Creates rules with the defaults.</summary>
    public ConversionRules()
    {
    }

    /// <summary>A copy of these rules.</summary>
    public ConversionRules Copy()
    {
        var cr = new ConversionRules();
        CopyTo(cr);
        return cr;
    }

    /// <summary>Copies these rules to another rules object.</summary>
    public void CopyTo(ConversionRules cr)
    {
        if (cr is null)
        {
            throw new ArgumentNullException(nameof(cr));
        }
        cr.StringToDoubleConverter = StringToDoubleConverter;
        cr.UriChecker = UriChecker;
        cr.AllowYearZero = AllowYearZero;
    }

    /// <summary>
    /// The converter from strings to doubles and floats. The XSD 1.0 and 1.1 versions differ only
    /// in whether "+INF" means positive infinity.
    /// </summary>
    public StringToDouble StringToDoubleConverter { get; set; } = StringToDouble11.Instance;

    /// <summary>The checker for xs:anyURI values; null (the default) for no checking.</summary>
    public IUriChecker? UriChecker { get; set; }

    /// <summary>Whether a string is a valid xs:anyURI by the URI checker.</summary>
    public bool IsValidUri(string str) => UriChecker is null || UriChecker.IsValidUri(str);

    /// <summary>Whether year zero is allowed in dates: not in XSD 1.0, but in XSD 1.1 (the default).</summary>
    public bool AllowYearZero { get; set; } = true;

    /// <summary>
    /// A converter between two atomic types (primitive, derived or user-defined), implementing
    /// the casting rules.
    /// </summary>
    /// <returns>The converter, or null if the conversion isn't allowed.</returns>
    /// <exception cref="NotSupportedException">The conversion involves a type not ported yet.</exception>
    public Converter? GetConverter(IAtomicType source, IAtomicType target)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        // Common cases first.
        if (ReferenceEquals(source, target))
        {
            return Converter.IdentityConverter.Instance;
        }
        if (ReferenceEquals(source, BuiltInAtomicType.String) || ReferenceEquals(source, BuiltInAtomicType.UntypedAtomic))
        {
            return target.GetStringConverter(this);
        }
        if (ReferenceEquals(target, BuiltInAtomicType.String))
        {
            return Converter.ToStringConverter.Instance;
        }
        if (ReferenceEquals(target, BuiltInAtomicType.UntypedAtomic))
        {
            return Converter.ToUntypedAtomicConverter.Instance;
        }

        var tt = target.Fingerprint;
        var tp = target.PrimitiveType;
        var st = source.PrimitiveType;
        if (st is StandardNames.XsString or StandardNames.XsUntypedAtomic
            && tp is StandardNames.XsString or StandardNames.XsUntypedAtomic)
        {
            return MakeStringConverter(target);
        }

        if (!target.IsPrimitiveType)
        {
            var primTarget = (IAtomicType)target.PrimitiveItemType;
            if (ReferenceEquals(source, primTarget))
            {
                return new Converter.DownCastingConverter(target, this);
            }
            if (st is StandardNames.XsString or StandardNames.XsUntypedAtomic)
            {
                return MakeStringConverter(target);
            }
            if (tt == StandardNames.XsError)
            {
                return new Converter.ConverterToError();
            }
            var stageOne = GetConverter(source, primTarget);
            if (stageOne is null)
            {
                return null;
            }
            var stageTwo = new Converter.DownCastingConverter(target, this);
            return new Converter.TwoPhaseConverter(stageOne, stageTwo);
        }

        if (st == tt)
        {
            // Casting between subtypes of the same primitive type.
            if (DerivesFrom(source, target))
            {
                return new Converter.UpCastingConverter(target);
            }
            var upcast = new Converter.UpCastingConverter((IAtomicType)source.PrimitiveItemType);
            var downcast = new Converter.DownCastingConverter(target, this);
            return new Converter.TwoPhaseConverter(upcast, downcast);
        }

        return tt switch
        {
            StandardNames.XsUntypedAtomic => Converter.ToUntypedAtomicConverter.Instance,
            StandardNames.XsString => Converter.ToStringConverter.Instance,
            StandardNames.XsFloat => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => new StringConverter.StringToFloat(this),
                StandardNames.XsDouble or StandardNames.XsDecimal or StandardNames.XsInteger or StandardNames.XsNumeric =>
                    Converter.NumericToFloat.Instance,
                StandardNames.XsBoolean => Converter.BooleanToFloat.Instance,
                _ => null,
            },
            StandardNames.XsDouble or StandardNames.XsNumeric => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringToDoubleConverter,
                StandardNames.XsFloat or StandardNames.XsDecimal or StandardNames.XsInteger or StandardNames.XsNumeric =>
                    Converter.NumericToDouble.Instance,
                StandardNames.XsBoolean => Converter.BooleanToDouble.Instance,
                _ => null,
            },
            StandardNames.XsDecimal => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringConverter.StringToDecimal.Instance,
                StandardNames.XsFloat => Converter.FloatToDecimal.Instance,
                StandardNames.XsDouble => Converter.DoubleToDecimal.Instance,
                StandardNames.XsInteger => Converter.IntegerToDecimal.Instance,
                StandardNames.XsNumeric => Converter.NumericToDecimal.Instance,
                StandardNames.XsBoolean => Converter.BooleanToDecimal.Instance,
                _ => null,
            },
            StandardNames.XsInteger => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringConverter.StringToInteger.Instance,
                StandardNames.XsFloat => Converter.FloatToInteger.Instance,
                StandardNames.XsDouble => Converter.DoubleToInteger.Instance,
                StandardNames.XsDecimal => Converter.DecimalToInteger.Instance,
                StandardNames.XsNumeric => Converter.NumericToInteger.Instance,
                StandardNames.XsBoolean => Converter.BooleanToInteger.Instance,
                _ => null,
            },
            StandardNames.XsDuration => st switch
            {
                StandardNames.XsDayTimeDuration or StandardNames.XsYearMonthDuration =>
                    new Converter.UpCastingConverter(BuiltInAtomicType.Duration),
                StandardNames.XsUntypedAtomic or StandardNames.XsString => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsYearMonthDuration => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString
                    or StandardNames.XsDuration or StandardNames.XsDayTimeDuration => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsDayTimeDuration => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString
                    or StandardNames.XsDuration or StandardNames.XsYearMonthDuration => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsDateTime => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString or StandardNames.XsDate => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsTime or StandardNames.XsDate => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString or StandardNames.XsDateTime => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsGYearMonth or StandardNames.XsGYear or StandardNames.XsGMonthDay
                or StandardNames.XsGDay or StandardNames.XsGMonth => st switch
                {
                    StandardNames.XsUntypedAtomic or StandardNames.XsString
                        or StandardNames.XsDate or StandardNames.XsDateTime => throw NotPorted(target),
                    _ => null,
                },
            StandardNames.XsBoolean => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringConverter.StringToBoolean.Instance,
                StandardNames.XsFloat or StandardNames.XsDouble or StandardNames.XsDecimal
                    or StandardNames.XsInteger or StandardNames.XsNumeric => Converter.NumericToBoolean.Instance,
                _ => null,
            },
            StandardNames.XsBase64Binary => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringConverter.StringToBase64Binary.Instance,
                StandardNames.XsHexBinary => Converter.HexBinaryToBase64Binary.Instance,
                _ => null,
            },
            StandardNames.XsHexBinary => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => StringConverter.StringToHexBinary.Instance,
                StandardNames.XsBase64Binary => Converter.Base64BinaryToHexBinary.Instance,
                _ => null,
            },
            StandardNames.XsAnyUri => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString => new StringConverter.StringToAnyUri(this),
                _ => null,
            },
            StandardNames.XsQName => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString or StandardNames.XsNotation => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsNotation => st switch
            {
                StandardNames.XsUntypedAtomic or StandardNames.XsString or StandardNames.XsQName => throw NotPorted(target),
                _ => null,
            },
            StandardNames.XsAnyAtomicType => Converter.IdentityConverter.Instance,
            _ => throw new ArgumentException("Unknown primitive type " + tt, nameof(target)),
        };
    }

    // Java Subsumption.derivesFrom (Subsumption isn't ported yet): whether t1 is t2 or derived from it.
    private static bool DerivesFrom(IAtomicType t1, IAtomicType t2)
    {
        ISchemaType? t = t1;
        do
        {
            if (t.Fingerprint == t2.Fingerprint)
            {
                return true;
            }
            t = t.BaseType;
        }
        while (t is IAtomicType);
        return false;
    }

    private static NotSupportedException NotPorted(ISchemaType target) =>
        new("Conversion to " + target.DisplayName + " isn't ported yet");

    /// <summary>A converter from xs:string to a built-in atomic type.</summary>
    /// <exception cref="NotSupportedException">The type isn't ported yet, or has no conversion from a string.</exception>
    public StringConverter GetConverterFromString(BuiltInAtomicType target)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        return target.Fingerprint switch
        {
            StandardNames.XsAnyAtomicType or StandardNames.XsString => StringConverter.StringToString.Instance,
            StandardNames.XsDecimal => StringConverter.StringToDecimal.Instance,
            StandardNames.XsBoolean => StringConverter.StringToBoolean.Instance,
            StandardNames.XsHexBinary => StringConverter.StringToHexBinary.Instance,
            StandardNames.XsBase64Binary => StringConverter.StringToBase64Binary.Instance,
            StandardNames.XsAnyUri => new StringConverter.StringToAnyUri(this),
            StandardNames.XsDouble => StringToDoubleConverter,
            StandardNames.XsFloat => new StringConverter.StringToFloat(this),
            StandardNames.XsUntypedAtomic => StringConverter.StringToUntypedAtomic.Instance,
            StandardNames.XsLanguage => StringConverter.StringToLanguage.Instance,
            StandardNames.XsNormalizedString => StringConverter.StringToNormalizedString.Instance,
            StandardNames.XsToken => StringConverter.StringToToken.Instance,
            StandardNames.XsNCName => StringConverter.StringToNCName.ToNCName,
            StandardNames.XsName => StringConverter.StringToName.Instance,
            StandardNames.XsNmtoken => StringConverter.StringToNmtoken.Instance,
            StandardNames.XsId => StringConverter.StringToNCName.ToId,
            StandardNames.XsIdref => StringConverter.StringToNCName.ToIdref,
            StandardNames.XsEntity => StringConverter.StringToNCName.ToEntity,
            StandardNames.XsInteger => StringConverter.StringToInteger.Instance,
            StandardNames.XsNonPositiveInteger or StandardNames.XsNegativeInteger or StandardNames.XsLong
                or StandardNames.XsInt or StandardNames.XsShort or StandardNames.XsByte
                or StandardNames.XsNonNegativeInteger or StandardNames.XsPositiveInteger
                or StandardNames.XsUnsignedLong or StandardNames.XsUnsignedInt
                or StandardNames.XsUnsignedShort or StandardNames.XsUnsignedByte =>
                new StringConverter.StringToIntegerSubtype(target),
            StandardNames.XsDuration or StandardNames.XsGMonth or StandardNames.XsGMonthDay
                or StandardNames.XsGDay or StandardNames.XsTime or StandardNames.XsQName
                or StandardNames.XsNotation or StandardNames.XsDayTimeDuration
                or StandardNames.XsYearMonthDuration or StandardNames.XsGYear
                or StandardNames.XsGYearMonth or StandardNames.XsDate or StandardNames.XsDateTime
                or StandardNames.XsDateTimeStamp => throw NotPorted(target),
            _ => throw new NotSupportedException("No conversion from a string to " + target.DisplayName),
        };
    }

    /// <summary>A converter from xs:string to an atomic type, which can also check strings against the type.</summary>
    /// <exception cref="NotSupportedException">The type isn't ported yet.</exception>
    public StringConverter MakeStringConverter(IAtomicType targetType)
    {
        if (targetType is null)
        {
            throw new ArgumentNullException(nameof(targetType));
        }
        var tt = targetType.PrimitiveType;
        if (targetType.IsBuiltInType)
        {
            if (tt == StandardNames.XsString)
            {
                return targetType.Fingerprint switch
                {
                    StandardNames.XsString => StringConverter.StringToString.Instance,
                    StandardNames.XsNormalizedString => StringConverter.StringToNormalizedString.Instance,
                    StandardNames.XsToken => StringConverter.StringToToken.Instance,
                    StandardNames.XsLanguage => StringConverter.StringToLanguage.Instance,
                    StandardNames.XsName => StringConverter.StringToName.Instance,
                    StandardNames.XsNCName => StringConverter.StringToNCName.ToNCName,
                    StandardNames.XsId => StringConverter.StringToNCName.ToId,
                    StandardNames.XsIdref => StringConverter.StringToNCName.ToIdref,
                    StandardNames.XsEntity => StringConverter.StringToNCName.ToEntity,
                    StandardNames.XsNmtoken => StringConverter.StringToNmtoken.Instance,
                    _ => throw new InvalidOperationException("Unknown built-in subtype of xs:string"),
                };
            }
            if (tt == StandardNames.XsUntypedAtomic)
            {
                return StringConverter.StringToUntypedAtomic.Instance;
            }
            if (targetType.IsPrimitiveType)
            {
                // Built-in types unrelated to xs:string.
                return (StringConverter)GetConverter(BuiltInAtomicType.String, targetType)!;
            }
            if (tt == StandardNames.XsInteger)
            {
                return new StringConverter.StringToIntegerSubtype((BuiltInAtomicType)targetType);
            }
            return targetType.Fingerprint switch
            {
                StandardNames.XsDayTimeDuration or StandardNames.XsYearMonthDuration
                    or StandardNames.XsDateTimeStamp => throw NotPorted(targetType),
                _ => throw new InvalidOperationException("Unknown built in type " + targetType),
            };
        }
        if (tt == StandardNames.XsString)
        {
            // User-defined subtypes of xs:string, and of built-in subtypes of it.
            return ReferenceEquals(targetType.BuiltInBaseType, BuiltInAtomicType.String)
                ? new StringConverter.StringToStringSubtype(this, targetType)
                : new StringConverter.StringToDerivedStringSubtype(this, targetType);
        }
        // User-defined types derived from types other than xs:string.
        var first = ((IAtomicType)targetType.PrimitiveItemType).GetStringConverter(this);
        var second = new Converter.DownCastingConverter(targetType, this);
        return new StringConverter.StringToNonStringDerivedType(first, second);
    }
}
