// Ported from net/sf/saxon/s9api/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Api;

/// <summary>A built-in atomic type, such as <c>xs:integer</c>.</summary>
/// <remarks>
/// The Java's built-in atomic <c>ItemType</c> constants, as a class of their own as in SaxonCS's
/// published API. <see cref="Instance"/> is <c>xs:anyAtomicType</c>.
/// </remarks>
public sealed class XdmAtomicType : XdmItemType
{
    private readonly ConversionRules _conversionRules;

    private XdmAtomicType(Type.BuiltInAtomicType underlyingType, ConversionRules conversionRules)
        : base(underlyingType)
    {
        _conversionRules = conversionRules;
    }

#pragma warning disable CS1591, CA1720 // The built-in atomic types, named as in XML Schema
    public static readonly XdmAtomicType AnyUri = new(Type.BuiltInAtomicType.AnyUri, DefaultConversionRules);
    public static readonly XdmAtomicType Base64Binary = new(Type.BuiltInAtomicType.Base64Binary, DefaultConversionRules);
    public static readonly XdmAtomicType Boolean = new(Type.BuiltInAtomicType.Boolean, DefaultConversionRules);
    public static readonly XdmAtomicType Byte = new(Type.BuiltInAtomicType.Byte, DefaultConversionRules);
    public static readonly XdmAtomicType Date = new(Type.BuiltInAtomicType.Date, DefaultConversionRules);
    public static readonly XdmAtomicType DateTime = new(Type.BuiltInAtomicType.DateTime, DefaultConversionRules);
    public static readonly XdmAtomicType DateTimeStamp = new(Type.BuiltInAtomicType.DateTimeStamp, DefaultConversionRules);
    public static readonly XdmAtomicType DayTimeDuration = new(Type.BuiltInAtomicType.DayTimeDuration, DefaultConversionRules);
    public static readonly XdmAtomicType Decimal = new(Type.BuiltInAtomicType.Decimal, DefaultConversionRules);
    public static readonly XdmAtomicType Double = new(Type.BuiltInAtomicType.Double, DefaultConversionRules);
    public static readonly XdmAtomicType Duration = new(Type.BuiltInAtomicType.Duration, DefaultConversionRules);
    public static readonly XdmAtomicType Entity = new(Type.BuiltInAtomicType.Entity, DefaultConversionRules);
    public static readonly XdmAtomicType Float = new(Type.BuiltInAtomicType.Float, DefaultConversionRules);
    public static readonly XdmAtomicType GDay = new(Type.BuiltInAtomicType.GDay, DefaultConversionRules);
    public static readonly XdmAtomicType GMonth = new(Type.BuiltInAtomicType.GMonth, DefaultConversionRules);
    public static readonly XdmAtomicType GMonthDay = new(Type.BuiltInAtomicType.GMonthDay, DefaultConversionRules);
    public static readonly XdmAtomicType GYear = new(Type.BuiltInAtomicType.GYear, DefaultConversionRules);
    public static readonly XdmAtomicType GYearMonth = new(Type.BuiltInAtomicType.GYearMonth, DefaultConversionRules);
    public static readonly XdmAtomicType HexBinary = new(Type.BuiltInAtomicType.HexBinary, DefaultConversionRules);
    public static readonly XdmAtomicType Id = new(Type.BuiltInAtomicType.Id, DefaultConversionRules);
    public static readonly XdmAtomicType IdRef = new(Type.BuiltInAtomicType.IdRef, DefaultConversionRules);
    public static readonly XdmAtomicType Instance = new(Type.BuiltInAtomicType.AnyAtomic, DefaultConversionRules);
    public static readonly XdmAtomicType Int = new(Type.BuiltInAtomicType.Int, DefaultConversionRules);
    public static readonly XdmAtomicType Integer = new(Type.BuiltInAtomicType.Integer, DefaultConversionRules);
    public static readonly XdmAtomicType Language = new(Type.BuiltInAtomicType.Language, DefaultConversionRules);
    public static readonly XdmAtomicType Long = new(Type.BuiltInAtomicType.Long, DefaultConversionRules);
    public static readonly XdmAtomicType Name = new(Type.BuiltInAtomicType.Name, DefaultConversionRules);
    public static readonly XdmAtomicType NCName = new(Type.BuiltInAtomicType.NCName, DefaultConversionRules);
    public static readonly XdmAtomicType NegativeInteger = new(Type.BuiltInAtomicType.NegativeInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NMToken = new(Type.BuiltInAtomicType.Nmtoken, DefaultConversionRules);
    public static readonly XdmAtomicType NonNegativeInteger = new(Type.BuiltInAtomicType.NonNegativeInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NonPositiveInteger = new(Type.BuiltInAtomicType.NonPositiveInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NormalizedString = new(Type.BuiltInAtomicType.NormalizedString, DefaultConversionRules);
    public static readonly XdmAtomicType Notation = new(Type.BuiltInAtomicType.Notation, DefaultConversionRules);
    public static readonly XdmAtomicType PositiveInteger = new(Type.BuiltInAtomicType.PositiveInteger, DefaultConversionRules);
    public static readonly XdmAtomicType QName = new(Type.BuiltInAtomicType.QName, DefaultConversionRules);
    public static readonly XdmAtomicType Short = new(Type.BuiltInAtomicType.Short, DefaultConversionRules);
    public static readonly XdmAtomicType String = new(Type.BuiltInAtomicType.String, DefaultConversionRules);
    public static readonly XdmAtomicType Time = new(Type.BuiltInAtomicType.Time, DefaultConversionRules);
    public static readonly XdmAtomicType Token = new(Type.BuiltInAtomicType.Token, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedByte = new(Type.BuiltInAtomicType.UnsignedByte, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedInt = new(Type.BuiltInAtomicType.UnsignedInt, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedLong = new(Type.BuiltInAtomicType.UnsignedLong, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedShort = new(Type.BuiltInAtomicType.UnsignedShort, DefaultConversionRules);
    public static readonly XdmAtomicType UntypedAtomic = new(Type.BuiltInAtomicType.UntypedAtomic, DefaultConversionRules);
    public static readonly XdmAtomicType YearMonthDuration = new(Type.BuiltInAtomicType.YearMonthDuration, DefaultConversionRules);
#pragma warning restore CS1591, CA1720

    /// <summary>A built-in atomic type by name, or null if there's none.</summary>
    /// <param name="name">The type's name, such as <c>xs:integer</c>.</param>
    public static XdmAtomicType? BuiltInAtomicType(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (!name.NamespaceUri.Equals(NamespaceUri.Schema))
        {
            return null;
        }
        var fp = StandardNames.GetFingerprint(NamespaceUri.Schema, name.LocalName);
        return fp == -1 ? null : ForFingerprint(fp);
    }

    /// <summary>The built-in atomic type with a fingerprint, or null.</summary>
    internal static XdmAtomicType? ForFingerprint(int fp) =>
        BuiltInType.GetSchemaType(fp) is Type.BuiltInAtomicType type ? ForType(type) : null;

    /// <summary>The instance for a built-in atomic type, or a new one for a type that hasn't got one.</summary>
    internal static XdmAtomicType ForType(Type.BuiltInAtomicType type)
    {
        foreach (var t in All)
        {
            if (((Type.BuiltInAtomicType)t.underlyingType).IsSameType(type))
            {
                return t;
            }
        }
        return new XdmAtomicType(type, DefaultConversionRules);
    }

    private static XdmAtomicType[]? _all;

    private static XdmAtomicType[] All => _all ??= [AnyUri, Base64Binary, Boolean, Byte, Date, DateTime, DateTimeStamp, DayTimeDuration, Decimal, Double, Duration, Entity, Float, GDay, GMonth, GMonthDay, GYear, GYearMonth, HexBinary, Id, IdRef, Instance, Int, Integer, Language, Long, Name, NCName, NegativeInteger, NMToken, NonNegativeInteger, NonPositiveInteger, NormalizedString, Notation, PositiveInteger, QName, Short, String, Time, Token, UnsignedByte, UnsignedInt, UnsignedLong, UnsignedShort, UntypedAtomic, YearMonthDuration];

    /// <summary>A built-in atomic type with other conversion rules.</summary>
    internal static XdmAtomicType MakeVariant(XdmAtomicType type, ConversionRules conversionRules) =>
        new((Type.BuiltInAtomicType)type.underlyingType, conversionRules);

    /// <inheritdoc/>
    public override ConversionRules ConversionRules => _conversionRules;

    /// <inheritdoc/>
    public override bool Matches(XdmItem item) =>
        item?.UnderlyingValue is AtomicValue value && SubsumesUnderlyingType(value.ItemType);

    /// <inheritdoc/>
    public override bool Subsumes(XdmItemType other)
    {
        var otherType = (other ?? throw new ArgumentNullException(nameof(other))).UnderlyingItemType;
        return otherType.IsPlainType && SubsumesUnderlyingType((IAtomicType)otherType);
    }

    private bool SubsumesUnderlyingType(IAtomicType type)
    {
        var builtIn = type as Type.BuiltInAtomicType ?? (Type.BuiltInAtomicType)type.BuiltInBaseType!;
        while (true)
        {
            if (builtIn.IsSameType((IAtomicType)underlyingType))
            {
                return true;
            }
            if (builtIn.BaseType is not Type.BuiltInAtomicType @base)
            {
                return false;
            }
            builtIn = @base;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "xs:" + ((Type.BuiltInAtomicType)underlyingType).StructuredQName!.LocalPart;
}
