// Ported from net/sf/saxon/type/BuiltInAtomicType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type.Coercion;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>
/// A built-in atomic type: the primitive types of XML Schema, the types derived from them
/// (xs:integer, xs:token and so on), xs:untypedAtomic and xs:anyAtomicType. There is one
/// instance of each.
/// </summary>
/// <remarks>
/// Not yet ported: the cached sequence types (<c>one()</c> and friends), <c>asChoiceItemType</c>,
/// <c>getCoercionPlan</c>, <c>atomize(NodeInfo)</c>, <c>analyzeContentExpression</c> and
/// <c>getLabel</c>, which need <c>SequenceType</c>, <c>type.coercion</c>, <c>om</c>,
/// <c>expr</c> and <c>ma</c>. <see cref="HasSubType"/> uses <see cref="SaxonType.IsSubType"/>
/// for user-defined types until <c>Subsumption</c> is ported.
/// </remarks>
public sealed class BuiltInAtomicType : IAtomicType, IItemTypeWithSequenceTypeCache
{
    private SequenceTypeCache? _sequenceTypes;

    // Declared before the types, which register themselves here as they're made.
    private static readonly Dictionary<string, BuiltInAtomicType> ByAlphaCode = new(60);

    private readonly int _baseFingerprint;
    private readonly int _primitiveFingerprint;
    private readonly bool _ordered;

    private BuiltInAtomicType(int fp, int baseFp, int primFp, string code, bool ordered)
    {
        Fingerprint = fp;
        _baseFingerprint = baseFp;
        _primitiveFingerprint = primFp;
        UType = UType.FromTypeCode(primFp);
        _ordered = ordered;
        BasicAlphaCode = code;
        BuiltInType.Register(fp, this);
        ByAlphaCode[code] = this;
    }

    /// <summary>The type xs:anyAtomicType.</summary>
    public static readonly BuiltInAtomicType AnyAtomic = new(StandardNames.XsAnyAtomicType, StandardNames.XsAnySimpleType, StandardNames.XsAnyAtomicType, "A", true);

    /// <summary>The type xs:string.</summary>
    public static readonly BuiltInAtomicType String = new(StandardNames.XsString, StandardNames.XsAnyAtomicType, StandardNames.XsString, "AS", true);

    /// <summary>The type xs:boolean.</summary>
    public static readonly BuiltInAtomicType Boolean = new(StandardNames.XsBoolean, StandardNames.XsAnyAtomicType, StandardNames.XsBoolean, "AB", true);

    /// <summary>The type xs:duration.</summary>
    public static readonly BuiltInAtomicType Duration = new(StandardNames.XsDuration, StandardNames.XsAnyAtomicType, StandardNames.XsDuration, "AR", false);

    /// <summary>The type xs:dateTime.</summary>
    public static readonly BuiltInAtomicType DateTime = new(StandardNames.XsDateTime, StandardNames.XsAnyAtomicType, StandardNames.XsDateTime, "AM", true);

    /// <summary>The type xs:date.</summary>
    public static readonly BuiltInAtomicType Date = new(StandardNames.XsDate, StandardNames.XsAnyAtomicType, StandardNames.XsDate, "AA", true);

    /// <summary>The type xs:time.</summary>
    public static readonly BuiltInAtomicType Time = new(StandardNames.XsTime, StandardNames.XsAnyAtomicType, StandardNames.XsTime, "AT", true);

    /// <summary>The type xs:gYearMonth.</summary>
    public static readonly BuiltInAtomicType GYearMonth = new(StandardNames.XsGYearMonth, StandardNames.XsAnyAtomicType, StandardNames.XsGYearMonth, "AH", false);

    /// <summary>The type xs:gMonth.</summary>
    public static readonly BuiltInAtomicType GMonth = new(StandardNames.XsGMonth, StandardNames.XsAnyAtomicType, StandardNames.XsGMonth, "AI", false);

    /// <summary>The type xs:gMonthDay.</summary>
    public static readonly BuiltInAtomicType GMonthDay = new(StandardNames.XsGMonthDay, StandardNames.XsAnyAtomicType, StandardNames.XsGMonthDay, "AJ", false);

    /// <summary>The type xs:gYear.</summary>
    public static readonly BuiltInAtomicType GYear = new(StandardNames.XsGYear, StandardNames.XsAnyAtomicType, StandardNames.XsGYear, "AG", false);

    /// <summary>The type xs:gDay.</summary>
    public static readonly BuiltInAtomicType GDay = new(StandardNames.XsGDay, StandardNames.XsAnyAtomicType, StandardNames.XsGDay, "AK", false);

    /// <summary>The type xs:hexBinary.</summary>
    public static readonly BuiltInAtomicType HexBinary = new(StandardNames.XsHexBinary, StandardNames.XsAnyAtomicType, StandardNames.XsHexBinary, "AX", true);

    /// <summary>The type xs:base64Binary.</summary>
    public static readonly BuiltInAtomicType Base64Binary = new(StandardNames.XsBase64Binary, StandardNames.XsAnyAtomicType, StandardNames.XsBase64Binary, "A2", true);

    /// <summary>The type xs:anyURI.</summary>
    public static readonly BuiltInAtomicType AnyUri = new(StandardNames.XsAnyUri, StandardNames.XsAnyAtomicType, StandardNames.XsAnyUri, "AU", true);

    /// <summary>The type xs:QName.</summary>
    public static readonly BuiltInAtomicType QName = new(StandardNames.XsQName, StandardNames.XsAnyAtomicType, StandardNames.XsQName, "AQ", false);

    /// <summary>The type xs:NOTATION.</summary>
    public static readonly BuiltInAtomicType Notation = new(StandardNames.XsNotation, StandardNames.XsAnyAtomicType, StandardNames.XsNotation, "AN", false);

    /// <summary>The type xs:untypedAtomic.</summary>
    public static readonly BuiltInAtomicType UntypedAtomic = new(StandardNames.XsUntypedAtomic, StandardNames.XsAnyAtomicType, StandardNames.XsUntypedAtomic, "AZ", true);

    /// <summary>The type xs:decimal.</summary>
    public static readonly BuiltInAtomicType Decimal = new(StandardNames.XsDecimal, StandardNames.XsAnyAtomicType, StandardNames.XsDecimal, "AD", true);

    /// <summary>The type xs:float.</summary>
    public static readonly BuiltInAtomicType Float = new(StandardNames.XsFloat, StandardNames.XsAnyAtomicType, StandardNames.XsFloat, "AF", true);

    /// <summary>The type xs:double.</summary>
    public static readonly BuiltInAtomicType Double = new(StandardNames.XsDouble, StandardNames.XsAnyAtomicType, StandardNames.XsDouble, "AO", true);

    /// <summary>The type xs:integer.</summary>
    public static readonly BuiltInAtomicType Integer = new(StandardNames.XsInteger, StandardNames.XsDecimal, StandardNames.XsInteger, "ADI", true);

    /// <summary>The type xs:nonPositiveInteger.</summary>
    public static readonly BuiltInAtomicType NonPositiveInteger = new(StandardNames.XsNonPositiveInteger, StandardNames.XsInteger, StandardNames.XsInteger, "ADIN", true);

    /// <summary>The type xs:negativeInteger.</summary>
    public static readonly BuiltInAtomicType NegativeInteger = new(StandardNames.XsNegativeInteger, StandardNames.XsNonPositiveInteger, StandardNames.XsInteger, "ADINN", true);

    /// <summary>The type xs:long.</summary>
    public static readonly BuiltInAtomicType Long = new(StandardNames.XsLong, StandardNames.XsInteger, StandardNames.XsInteger, "ADIL", true);

    /// <summary>The type xs:int.</summary>
    public static readonly BuiltInAtomicType Int = new(StandardNames.XsInt, StandardNames.XsLong, StandardNames.XsInteger, "ADILI", true);

    /// <summary>The type xs:short.</summary>
    public static readonly BuiltInAtomicType Short = new(StandardNames.XsShort, StandardNames.XsInt, StandardNames.XsInteger, "ADILIS", true);

    /// <summary>The type xs:byte.</summary>
    public static readonly BuiltInAtomicType Byte = new(StandardNames.XsByte, StandardNames.XsShort, StandardNames.XsInteger, "ADILISB", true);

    /// <summary>The type xs:nonNegativeInteger.</summary>
    public static readonly BuiltInAtomicType NonNegativeInteger = new(StandardNames.XsNonNegativeInteger, StandardNames.XsInteger, StandardNames.XsInteger, "ADIP", true);

    /// <summary>The type xs:positiveInteger.</summary>
    public static readonly BuiltInAtomicType PositiveInteger = new(StandardNames.XsPositiveInteger, StandardNames.XsNonNegativeInteger, StandardNames.XsInteger, "ADIPP", true);

    /// <summary>The type xs:unsignedLong.</summary>
    public static readonly BuiltInAtomicType UnsignedLong = new(StandardNames.XsUnsignedLong, StandardNames.XsNonNegativeInteger, StandardNames.XsInteger, "ADIPL", true);

    /// <summary>The type xs:unsignedInt.</summary>
    public static readonly BuiltInAtomicType UnsignedInt = new(StandardNames.XsUnsignedInt, StandardNames.XsUnsignedLong, StandardNames.XsInteger, "ADIPLI", true);

    /// <summary>The type xs:unsignedShort.</summary>
    public static readonly BuiltInAtomicType UnsignedShort = new(StandardNames.XsUnsignedShort, StandardNames.XsUnsignedInt, StandardNames.XsInteger, "ADIPLIS", true);

    /// <summary>The type xs:unsignedByte.</summary>
    public static readonly BuiltInAtomicType UnsignedByte = new(StandardNames.XsUnsignedByte, StandardNames.XsUnsignedShort, StandardNames.XsInteger, "ADIPLISB", true);

    /// <summary>The type xs:yearMonthDuration.</summary>
    public static readonly BuiltInAtomicType YearMonthDuration = new(StandardNames.XsYearMonthDuration, StandardNames.XsDuration, StandardNames.XsYearMonthDuration, "ARY", true);

    /// <summary>The type xs:dayTimeDuration.</summary>
    public static readonly BuiltInAtomicType DayTimeDuration = new(StandardNames.XsDayTimeDuration, StandardNames.XsDuration, StandardNames.XsDayTimeDuration, "ARD", true);

    /// <summary>The type xs:normalizedString.</summary>
    public static readonly BuiltInAtomicType NormalizedString = new(StandardNames.XsNormalizedString, StandardNames.XsString, StandardNames.XsString, "ASN", true);

    /// <summary>The type xs:token.</summary>
    public static readonly BuiltInAtomicType Token = new(StandardNames.XsToken, StandardNames.XsNormalizedString, StandardNames.XsString, "ASNT", true);

    /// <summary>The type xs:language.</summary>
    public static readonly BuiltInAtomicType Language = new(StandardNames.XsLanguage, StandardNames.XsToken, StandardNames.XsString, "ASNTL", true);

    /// <summary>The type xs:Name.</summary>
    public static readonly BuiltInAtomicType Name = new(StandardNames.XsName, StandardNames.XsToken, StandardNames.XsString, "ASNTN", true);

    /// <summary>The type xs:NMTOKEN.</summary>
    public static readonly BuiltInAtomicType Nmtoken = new(StandardNames.XsNmtoken, StandardNames.XsToken, StandardNames.XsString, "ASNTK", true);

    /// <summary>The type xs:NCName.</summary>
    public static readonly BuiltInAtomicType NCName = new(StandardNames.XsNCName, StandardNames.XsName, StandardNames.XsString, "ASNTNC", true);

    /// <summary>The type xs:ID.</summary>
    public static readonly BuiltInAtomicType Id = new(StandardNames.XsId, StandardNames.XsNCName, StandardNames.XsString, "ASNTNCI", true);

    /// <summary>The type xs:IDREF.</summary>
    public static readonly BuiltInAtomicType IdRef = new(StandardNames.XsIdref, StandardNames.XsNCName, StandardNames.XsString, "ASNTNCR", true);

    /// <summary>The type xs:ENTITY.</summary>
    public static readonly BuiltInAtomicType Entity = new(StandardNames.XsEntity, StandardNames.XsNCName, StandardNames.XsString, "ASNTNCE", true);

    /// <summary>The type xs:dateTimeStamp.</summary>
    public static readonly BuiltInAtomicType DateTimeStamp = new(StandardNames.XsDateTimeStamp, StandardNames.XsDateTime, StandardNames.XsDateTime, "AMP", true);

    // Makes sure the types above have been made and registered with BuiltInType.
    internal static void EnsureRegistered()
    {
        _ = AnyAtomic;
    }

    /// <summary>The built-in atomic type with an alphacode ("AS" for xs:string and so on), or null.</summary>
    public static BuiltInAtomicType? FromAlphaCode(string code) =>
        ByAlphaCode.TryGetValue(code, out var t) ? t : null;

    /// <summary>Whether an item type's primitive type is xs:string, xs:anyURI or xs:untypedAtomic.</summary>
    public static bool IsStringLike(IItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var fp = type.PrimitiveType;
        return fp == StandardNames.XsString || fp == StandardNames.XsAnyUri || fp == StandardNames.XsUntypedAtomic;
    }

    /// <summary>The local name of the type.</summary>
    /// <remarks>
    /// An explicit implementation of <see cref="ISchemaType.Name"/>, because the static field
    /// <see cref="Name"/> (xs:Name) has the same name.
    /// </remarks>
    string ISchemaType.Name => StandardNames.GetLocalName(Fingerprint);

    /// <inheritdoc/>
    public UType UType { get; }

    /// <inheritdoc/>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public string EQName => "Q{" + NamespaceUri.Schema + "}" + ((ISchemaType)this).Name;

    /// <inheritdoc/>
    public bool IsAbstract => Fingerprint is StandardNames.XsNotation or StandardNames.XsAnyAtomicType
        or StandardNames.XsNumeric or StandardNames.XsAnySimpleType;

    /// <inheritdoc/>
    public bool IsBuiltInType => true;

    /// <inheritdoc/>
    public StructuredQName TypeName =>
        new(StandardNames.GetPrefix(Fingerprint), StandardNames.GetUri(Fingerprint), StandardNames.GetLocalName(Fingerprint));

    /// <inheritdoc/>
    public string BasicAlphaCode { get; }

    /// <summary>Whether another item type is this type or derived from it.</summary>
    public bool HasSubType(IItemType other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }
        if (other is BuiltInAtomicType bat && bat.BasicAlphaCode.StartsWith(BasicAlphaCode, StringComparison.Ordinal))
        {
            return true;
        }
        if (ReferenceEquals(other, ErrorType.Instance))
        {
            return true;
        }
        return other is IAtomicType at && SaxonType.IsSubType(at, this);
    }

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <inheritdoc/>
    public bool IsOrdered(bool optimistic) =>
        _ordered || (optimistic && (ReferenceEquals(this, Duration) || ReferenceEquals(this, AnyAtomic)));

    /// <inheritdoc/>
    public string? SystemId => null;

    /// <summary>Whether this is xs:integer, xs:decimal, xs:double or xs:float.</summary>
    public bool IsPrimitiveNumeric => Fingerprint is StandardNames.XsInteger or StandardNames.XsDecimal
        or StandardNames.XsDouble or StandardNames.XsFloat;

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <inheritdoc/>
    public int Block => 0;

    /// <inheritdoc/>
    public int DerivationMethod => Derivation.DerivationRestriction;

    /// <inheritdoc/>
    public bool AllowsDerivation(int derivation) => true;

    /// <inheritdoc/>
    public int FinalProhibitions => 0;

    /// <inheritdoc/>
    public int Fingerprint { get; }

    /// <inheritdoc/>
    public StructuredQName StructuredQName => new("xs", NamespaceUri.Schema, StandardNames.GetLocalName(Fingerprint));

    /// <inheritdoc/>
    public string DisplayName => StandardNames.GetDisplayName(Fingerprint);

    /// <inheritdoc/>
    public bool IsPrimitiveType => SaxonType.IsPrimitiveAtomicType(Fingerprint);

    /// <inheritdoc/>
    public bool IsComplexType => false;

    /// <inheritdoc/>
    public bool IsAnonymousType => false;

    /// <inheritdoc/>
    public bool IsPlainType => true;

    /// <inheritdoc/>
    public ISchemaType? BaseType => _baseFingerprint == -1 ? null : BuiltInType.GetSchemaType(_baseFingerprint);

    /// <inheritdoc/>
    public bool Matches(IItem item) => item is AtomicValue av && SaxonType.IsSubType(av.ItemType, this);

    /// <summary>The primitive type this type is derived from (itself if it's primitive).</summary>
    public BuiltInAtomicType PrimitiveItemType
    {
        get
        {
            if (IsPrimitiveType)
            {
                return this;
            }
            var s = (IItemType)BaseType!;
            return s.IsPlainType ? (BuiltInAtomicType)s.PrimitiveItemType : this;
        }
    }

    IItemType IItemType.PrimitiveItemType => PrimitiveItemType;

    /// <summary>True: atomic values atomize to themselves.</summary>
    public bool IsAtomizable => true;

    /// <summary>Why an item isn't of this type: it's of another type, or not atomic.</summary>
    /// <param name="item">The item.</param>
    public string? ExplainMismatch(IItem item) => item switch
    {
        null => throw new ArgumentNullException(nameof(item)),
        AtomicValue av => "The supplied value is of type " + av.ItemType,
        _ => "The supplied value is " + Err.DescribeGenre(item.Genre),
    };

    /// <inheritdoc/>
    public CoercionPlan? GetCoercionPlan(int version)
    {
        if (version >= 40)
        {
            return Fingerprint switch
            {
                StandardNames.XsAnyAtomicType => AtomicCoercionPlan.Instance,
                StandardNames.XsString => StringCoercionPlan.Instance,
                StandardNames.XsAnyUri => AnyUriCoercionPlan.Instance,
                StandardNames.XsDecimal => DecimalCoercionPlan.Instance,
                StandardNames.XsDuration => AtomicCoercionPlan.Instance,
                StandardNames.XsGYear => AtomicCoercionPlan.Instance,
                StandardNames.XsGYearMonth => AtomicCoercionPlan.Instance,
                StandardNames.XsGMonth => AtomicCoercionPlan.Instance,
                StandardNames.XsGMonthDay => AtomicCoercionPlan.Instance,
                StandardNames.XsGDay => AtomicCoercionPlan.Instance,
                StandardNames.XsTime => AtomicCoercionPlan.Instance,
                StandardNames.XsDate => AtomicCoercionPlan.Instance,
                StandardNames.XsDateTime => AtomicCoercionPlan.Instance,
                StandardNames.XsDateTimeStamp => AtomicCoercionPlan.Instance,
                StandardNames.XsBoolean => AtomicCoercionPlan.Instance,
                StandardNames.XsDouble => DoubleCoercionPlan.Instance,
                StandardNames.XsFloat => FloatCoercionPlan.GetInstance(version),
                StandardNames.XsHexBinary => HexBinaryCoercionPlan.Instance,
                StandardNames.XsBase64Binary => Base64BinaryCoercionPlan.Instance,
                StandardNames.XsQName => QNameCoercionPlan.Instance,
                StandardNames.XsNotation => QNameCoercionPlan.Instance,
                StandardNames.XsUntypedAtomic => AtomicCoercionPlan.Instance,
                _ => DerivedAtomicCoercionPlan.Instance,
            };
        }
        return Fingerprint switch
        {
            StandardNames.XsString => StringCoercionPlan.Instance,
            StandardNames.XsAnyUri => AnyUriCoercionPlan.Instance,
            StandardNames.XsDecimal => DecimalCoercionPlan.Instance,
            StandardNames.XsDouble => DoubleCoercionPlan.Instance,
            StandardNames.XsFloat => FloatCoercionPlan.GetInstance(version),
            StandardNames.XsQName => QNameCoercionPlan.Instance,
            StandardNames.XsNotation => QNameCoercionPlan.Instance,
            _ => AtomicCoercionPlan.Instance,
        };
    }

    /// <inheritdoc/>
    public Value.SequenceType One() => (_sequenceTypes ??= new SequenceTypeCache(this)).One;

    /// <inheritdoc/>
    public Value.SequenceType ZeroOrOne() => (_sequenceTypes ??= new SequenceTypeCache(this)).ZeroOrOne;

    /// <inheritdoc/>
    public Value.SequenceType OneOrMore() => (_sequenceTypes ??= new SequenceTypeCache(this)).OneOrMore;

    /// <inheritdoc/>
    public Value.SequenceType ZeroOrMore() => (_sequenceTypes ??= new SequenceTypeCache(this)).ZeroOrMore;

    IAtomicType IPlainType.PrimitiveItemType => PrimitiveItemType;

    /// <inheritdoc/>
    public BuiltInAtomicType PrimitiveAtomicType => PrimitiveItemType;

    /// <inheritdoc/>
    public int PrimitiveType => _primitiveFingerprint;

    /// <summary>Whether the type is allowed in XSD 1.0 (all but xs:dateTimeStamp).</summary>
    public bool IsAllowedInXsd10 => Fingerprint != StandardNames.XsDateTimeStamp;

    /// <summary>The display name, <c>xs:integer</c> and so on.</summary>
    public override string ToString() => DisplayName;

    /// <inheritdoc/>
    public IPlainType AtomizedItemType => this;

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return other.Fingerprint == Fingerprint;
    }

    /// <inheritdoc/>
    public string Description => DisplayName;

    /// <inheritdoc/>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
        if (ReferenceEquals(baseType, AnySimpleType.Instance) || IsSameType(baseType))
        {
            return;
        }
        var b = BaseType;
        if (b is null)
        {
            throw new SchemaException("The type " + Description + " is not validly derived from the type " + baseType.Description);
        }
        try
        {
            b.CheckTypeDerivationIsOk(baseType, block);
        }
        catch (SchemaException)
        {
            throw new SchemaException("The type " + Description + " is not validly derived from the type " + baseType.Description);
        }
    }

    /// <inheritdoc/>
    public bool IsSimpleType => true;

    /// <inheritdoc/>
    public bool IsAtomicType => true;

    /// <inheritdoc/>
    public bool IsIdType => Fingerprint == StandardNames.XsId;

    /// <inheritdoc/>
    public bool IsIdRefType => Fingerprint == StandardNames.XsIdref;

    /// <summary>
    /// The typed value of a node annotated with this type: its string value converted to
    /// this type, with the namespaces in scope on the node (or its parent) for QNames.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <exception cref="ValidationException">The string value isn't valid for the type.</exception>
    public IAtomicSequence Atomize(INodeInfo node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        // Fast path for common cases
        var stringValue = node.UnicodeStringValue;
        if (stringValue.IsEmpty && node.IsNilled)
        {
            return AtomicArray.EmptyAtomicArray;
        }
        if (Fingerprint == StandardNames.XsString)
        {
            return new StringValue(stringValue.Tidy());
        }
        else if (Fingerprint == StandardNames.XsUntypedAtomic)
        {
            return StringValue.MakeUntypedAtomic(stringValue);
        }
        var converter = GetStringConverter(node.Configuration.ConversionRules);
        if (IsNamespaceSensitive)
        {
            var container = node.NodeKind == SaxonType.Element ? node : (INodeInfo)node.Parent!;
            converter = (StringConverter)converter.SetNamespaceResolver(container.AllNamespaces!);
        }
        return converter.ConvertString(stringValue).AsAtomic();
    }

    /// <inheritdoc/>
    public bool IsListType => false;

    /// <inheritdoc/>
    public bool IsUnionType => false;

    /// <inheritdoc/>
    public int WhitespaceAction => Fingerprint switch
    {
        StandardNames.XsString => Whitespace.Preserve,
        StandardNames.XsNormalizedString => Whitespace.Replace,
        _ => Whitespace.Collapse,
    };

    /// <inheritdoc/>
    public ISchemaType? BuiltInBaseType
    {
        get
        {
            var b = this;
            while (b is not null && b.Fingerprint > 1023)
            {
                b = (BuiltInAtomicType?)b.BaseType;
            }
            return b;
        }
    }

    /// <inheritdoc/>
    public bool IsNamespaceSensitive
    {
        get
        {
            var b = this;
            var fp = b.Fingerprint;
            while (fp > 1023)
            {
                b = (BuiltInAtomicType)b.BaseType!;
                fp = b.Fingerprint;
            }
            return fp is StandardNames.XsQName or StandardNames.XsNotation;
        }
    }

    /// <inheritdoc/>
    public ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules)
    {
        var f = Fingerprint;
        if (f is StandardNames.XsString or StandardNames.XsAnySimpleType or StandardNames.XsUntypedAtomic
            or StandardNames.XsAnyAtomicType)
        {
            return null;
        }
        var converter = GetStringConverter(rules);
        if (IsNamespaceSensitive)
        {
            if (nsResolver is null)
            {
                throw new NotSupportedException("Cannot validate a QName without a namespace resolver");
            }
            converter = (StringConverter)converter.SetNamespaceResolver(nsResolver);
            return converter.ConvertString(value) as ValidationFailure;
        }
        return converter.Validate(value);
    }

    /// <inheritdoc/>
    public StringConverter GetStringConverter(ConversionRules rules)
    {
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        return rules.GetConverterFromString(this);
    }

    /// <inheritdoc/>
    public IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (Fingerprint == StandardNames.XsString)
        {
            return new StringValue(value.Tidy());
        }
        if (Fingerprint == StandardNames.XsUntypedAtomic)
        {
            return StringValue.MakeUntypedAtomic(value);
        }
        var converter = GetStringConverter(rules);
        if (IsNamespaceSensitive)
        {
            converter = (StringConverter)converter.SetNamespaceResolver(resolver!);
        }
        return converter.ConvertString(value).AsAtomic();
    }

    /// <summary>Whether two built-in types have the same fingerprint.</summary>
    public override bool Equals(object? obj) => obj is BuiltInAtomicType t && Fingerprint == t.Fingerprint;

    /// <summary>The fingerprint.</summary>
    public override int GetHashCode() => Fingerprint;

    /// <inheritdoc/>
    public ValidationFailure? Validate(AtomicValue primValue, UnicodeString? lexicalValue, ConversionRules rules)
    {
        if (primValue is null)
        {
            throw new ArgumentNullException(nameof(primValue));
        }
        switch (Fingerprint)
        {
            case StandardNames.XsNumeric:
            case StandardNames.XsString:
            case StandardNames.XsBoolean:
            case StandardNames.XsDuration:
            case StandardNames.XsDateTime:
            case StandardNames.XsDate:
            case StandardNames.XsTime:
            case StandardNames.XsGYearMonth:
            case StandardNames.XsGMonth:
            case StandardNames.XsGMonthDay:
            case StandardNames.XsGYear:
            case StandardNames.XsGDay:
            case StandardNames.XsHexBinary:
            case StandardNames.XsBase64Binary:
            case StandardNames.XsAnyUri:
            case StandardNames.XsQName:
            case StandardNames.XsNotation:
            case StandardNames.XsUntypedAtomic:
            case StandardNames.XsDecimal:
            case StandardNames.XsFloat:
            case StandardNames.XsDouble:
                return null;
            case StandardNames.XsInteger:
                if (ReferenceEquals(primValue.ItemType, Decimal))
                {
                    return ((DecimalValue)primValue).IsWholeNumber
                        ? null
                        : new ValidationFailure("xs:decimal value " + primValue.ToShortString() + " cannot be used where xs:integer is required");
                }
                return null;
            case StandardNames.XsNonPositiveInteger:
            case StandardNames.XsNegativeInteger:
            case StandardNames.XsLong:
            case StandardNames.XsInt:
            case StandardNames.XsShort:
            case StandardNames.XsByte:
            case StandardNames.XsNonNegativeInteger:
            case StandardNames.XsPositiveInteger:
            case StandardNames.XsUnsignedLong:
            case StandardNames.XsUnsignedInt:
            case StandardNames.XsUnsignedShort:
            case StandardNames.XsUnsignedByte:
                if (primValue is BigDecimalValue bdv && bdv.IsWholeNumber)
                {
                    primValue = IntegerValue.MakeIntegerValue(bdv.ToBigDecimal().ToBigInteger());
                }
                if (primValue is IntegerValue iv)
                {
                    return iv.ValidateAgainstSubType(this);
                }
                return new ValidationFailure("xs:decimal value " + primValue.ToShortString()
                    + " cannot be used where integer subtype " + this + " is required");
            case StandardNames.XsYearMonthDuration:
            case StandardNames.XsDayTimeDuration:
                return null; // treated as primitive
            case StandardNames.XsDateTimeStamp:
                return ((CalendarValue)primValue).TimezoneInMinutes == CalendarValue.NoTimezone
                    ? new ValidationFailure("xs:dateTimeStamp value must have a timezone")
                    : null;
            case StandardNames.XsNormalizedString:
            case StandardNames.XsToken:
            case StandardNames.XsLanguage:
            case StandardNames.XsName:
            case StandardNames.XsNmtoken:
            case StandardNames.XsNCName:
            case StandardNames.XsId:
            case StandardNames.XsIdref:
            case StandardNames.XsEntity:
                return GetStringConverter(rules).Validate(primValue.UnicodeStringValue);
            default:
                throw new ArgumentException("Unknown built-in type " + this);
        }
    }

    /// <summary>The primitive type of this type as a <see cref="Saxon.Type.PrimitiveUType"/>.</summary>
    /// <exception cref="ArgumentException">The type has no primitive UType (xs:anyAtomicType).</exception>
    public PrimitiveUType PrimitiveUType => PrimitiveType switch
    {
        StandardNames.XsString => PrimitiveUType.String,
        StandardNames.XsAnyUri => PrimitiveUType.AnyUri,
        StandardNames.XsDecimal => PrimitiveUType.Decimal,
        StandardNames.XsDuration => PrimitiveUType.Duration,
        StandardNames.XsGYear => PrimitiveUType.GYear,
        StandardNames.XsGYearMonth => PrimitiveUType.GYearMonth,
        StandardNames.XsGMonth => PrimitiveUType.GMonth,
        StandardNames.XsGMonthDay => PrimitiveUType.GMonthDay,
        StandardNames.XsGDay => PrimitiveUType.GDay,
        StandardNames.XsTime => PrimitiveUType.Time,
        StandardNames.XsDate => PrimitiveUType.Date,
        StandardNames.XsDateTime => PrimitiveUType.DateTime,
        StandardNames.XsBoolean => PrimitiveUType.Boolean,
        StandardNames.XsDouble => PrimitiveUType.Double,
        StandardNames.XsFloat => PrimitiveUType.Float,
        StandardNames.XsHexBinary => PrimitiveUType.HexBinary,
        StandardNames.XsBase64Binary => PrimitiveUType.Base64Binary,
        StandardNames.XsQName => PrimitiveUType.QName,
        StandardNames.XsNotation => PrimitiveUType.Notation,
        StandardNames.XsUntypedAtomic => PrimitiveUType.UntypedAtomic,
        StandardNames.XsInteger => PrimitiveUType.Decimal,
        StandardNames.XsDayTimeDuration => PrimitiveUType.Duration,
        StandardNames.XsYearMonthDuration => PrimitiveUType.Duration,
        _ => throw new ArgumentException("No primitive UType for " + this),
    };

    /// <inheritdoc/>
    public UnicodeString Preprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public UnicodeString Postprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public bool IsZeroLength => false;

    /// <inheritdoc/>
    public IReadOnlyList<IPlainType> PlainMemberTypes => [this];

    /// <summary>Whether this is a numeric type: xs:decimal, xs:double, xs:float or derived from them.</summary>
    public bool IsNumericType
    {
        get
        {
            var p = PrimitiveItemType;
            return ReferenceEquals(p, Decimal) || ReferenceEquals(p, Double) || ReferenceEquals(p, Float)
                   || ReferenceEquals(p, Integer);
        }
    }

    /// <summary>Whether this is xs:duration, xs:dayTimeDuration or xs:yearMonthDuration.</summary>
    public bool IsDurationType =>
        ReferenceEquals(this, Duration) || ReferenceEquals(this, DayTimeDuration) || ReferenceEquals(this, YearMonthDuration);

    /// <inheritdoc/>
    public IAtomicType Type => this;

    /// <inheritdoc/>
    public Genre Genre => Genre.Atomic;

    /// <inheritdoc/>
    public double DefaultPriority
    {
        get
        {
            if (BasicAlphaCode == "A")
            {
                return -0.5;
            }
            double factor = 1;
            ISchemaType at = this;
            do
            {
                factor *= 0.5;
                at = at.BaseType!;
            }
            while (!ReferenceEquals(at, AnyAtomic));
            return 0.5 - factor;
        }
    }

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public string ToExportString() => ToString();

    /// <inheritdoc/>
    public IItemType NormalizeItemType() => this;
}
