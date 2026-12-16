// Ported from net/sf/saxon/s9api/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Sagain.Api;

/// <summary>A built-in atomic type, such as <c>xs:integer</c>.</summary>
/// <remarks>
/// The Java's built-in atomic <c>ItemType</c> constants, as a class of their own as in SaxonCS's
/// published API. <see cref="Instance"/> is <c>xs:anyAtomicType</c>.
/// </remarks>
public sealed class XdmAtomicType : XdmItemType
{
    private readonly ConversionRules _conversionRules;

    private XdmAtomicType(Saxon.Type.BuiltInAtomicType underlyingType, ConversionRules conversionRules)
        : base(underlyingType)
    {
        _conversionRules = conversionRules;
    }

#pragma warning disable CS1591, CA1720 // The built-in atomic types, named as in XML Schema
    public static readonly XdmAtomicType AnyUri = new(Saxon.Type.BuiltInAtomicType.AnyUri, DefaultConversionRules);
    public static readonly XdmAtomicType Base64Binary = new(Saxon.Type.BuiltInAtomicType.Base64Binary, DefaultConversionRules);
    public static readonly XdmAtomicType Boolean = new(Saxon.Type.BuiltInAtomicType.Boolean, DefaultConversionRules);
    public static readonly XdmAtomicType Byte = new(Saxon.Type.BuiltInAtomicType.Byte, DefaultConversionRules);
    public static readonly XdmAtomicType Date = new(Saxon.Type.BuiltInAtomicType.Date, DefaultConversionRules);
    public static readonly XdmAtomicType DateTime = new(Saxon.Type.BuiltInAtomicType.DateTime, DefaultConversionRules);
    public static readonly XdmAtomicType DateTimeStamp = new(Saxon.Type.BuiltInAtomicType.DateTimeStamp, DefaultConversionRules);
    public static readonly XdmAtomicType DayTimeDuration = new(Saxon.Type.BuiltInAtomicType.DayTimeDuration, DefaultConversionRules);
    public static readonly XdmAtomicType Decimal = new(Saxon.Type.BuiltInAtomicType.Decimal, DefaultConversionRules);
    public static readonly XdmAtomicType Double = new(Saxon.Type.BuiltInAtomicType.Double, DefaultConversionRules);
    public static readonly XdmAtomicType Duration = new(Saxon.Type.BuiltInAtomicType.Duration, DefaultConversionRules);
    public static readonly XdmAtomicType Entity = new(Saxon.Type.BuiltInAtomicType.Entity, DefaultConversionRules);
    public static readonly XdmAtomicType Float = new(Saxon.Type.BuiltInAtomicType.Float, DefaultConversionRules);
    public static readonly XdmAtomicType GDay = new(Saxon.Type.BuiltInAtomicType.GDay, DefaultConversionRules);
    public static readonly XdmAtomicType GMonth = new(Saxon.Type.BuiltInAtomicType.GMonth, DefaultConversionRules);
    public static readonly XdmAtomicType GMonthDay = new(Saxon.Type.BuiltInAtomicType.GMonthDay, DefaultConversionRules);
    public static readonly XdmAtomicType GYear = new(Saxon.Type.BuiltInAtomicType.GYear, DefaultConversionRules);
    public static readonly XdmAtomicType GYearMonth = new(Saxon.Type.BuiltInAtomicType.GYearMonth, DefaultConversionRules);
    public static readonly XdmAtomicType HexBinary = new(Saxon.Type.BuiltInAtomicType.HexBinary, DefaultConversionRules);
    public static readonly XdmAtomicType Id = new(Saxon.Type.BuiltInAtomicType.Id, DefaultConversionRules);
    public static readonly XdmAtomicType IdRef = new(Saxon.Type.BuiltInAtomicType.IdRef, DefaultConversionRules);
    public static readonly XdmAtomicType Instance = new(Saxon.Type.BuiltInAtomicType.AnyAtomic, DefaultConversionRules);
    public static readonly XdmAtomicType Int = new(Saxon.Type.BuiltInAtomicType.Int, DefaultConversionRules);
    public static readonly XdmAtomicType Integer = new(Saxon.Type.BuiltInAtomicType.Integer, DefaultConversionRules);
    public static readonly XdmAtomicType Language = new(Saxon.Type.BuiltInAtomicType.Language, DefaultConversionRules);
    public static readonly XdmAtomicType Long = new(Saxon.Type.BuiltInAtomicType.Long, DefaultConversionRules);
    public static readonly XdmAtomicType Name = new(Saxon.Type.BuiltInAtomicType.Name, DefaultConversionRules);
    public static readonly XdmAtomicType NCName = new(Saxon.Type.BuiltInAtomicType.NCName, DefaultConversionRules);
    public static readonly XdmAtomicType NegativeInteger = new(Saxon.Type.BuiltInAtomicType.NegativeInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NMToken = new(Saxon.Type.BuiltInAtomicType.Nmtoken, DefaultConversionRules);
    public static readonly XdmAtomicType NonNegativeInteger = new(Saxon.Type.BuiltInAtomicType.NonNegativeInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NonPositiveInteger = new(Saxon.Type.BuiltInAtomicType.NonPositiveInteger, DefaultConversionRules);
    public static readonly XdmAtomicType NormalizedString = new(Saxon.Type.BuiltInAtomicType.NormalizedString, DefaultConversionRules);
    public static readonly XdmAtomicType Notation = new(Saxon.Type.BuiltInAtomicType.Notation, DefaultConversionRules);
    public static readonly XdmAtomicType PositiveInteger = new(Saxon.Type.BuiltInAtomicType.PositiveInteger, DefaultConversionRules);
    public static readonly XdmAtomicType QName = new(Saxon.Type.BuiltInAtomicType.QName, DefaultConversionRules);
    public static readonly XdmAtomicType Short = new(Saxon.Type.BuiltInAtomicType.Short, DefaultConversionRules);
    public static readonly XdmAtomicType String = new(Saxon.Type.BuiltInAtomicType.String, DefaultConversionRules);
    public static readonly XdmAtomicType Time = new(Saxon.Type.BuiltInAtomicType.Time, DefaultConversionRules);
    public static readonly XdmAtomicType Token = new(Saxon.Type.BuiltInAtomicType.Token, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedByte = new(Saxon.Type.BuiltInAtomicType.UnsignedByte, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedInt = new(Saxon.Type.BuiltInAtomicType.UnsignedInt, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedLong = new(Saxon.Type.BuiltInAtomicType.UnsignedLong, DefaultConversionRules);
    public static readonly XdmAtomicType UnsignedShort = new(Saxon.Type.BuiltInAtomicType.UnsignedShort, DefaultConversionRules);
    public static readonly XdmAtomicType UntypedAtomic = new(Saxon.Type.BuiltInAtomicType.UntypedAtomic, DefaultConversionRules);
    public static readonly XdmAtomicType YearMonthDuration = new(Saxon.Type.BuiltInAtomicType.YearMonthDuration, DefaultConversionRules);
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
        BuiltInType.GetSchemaType(fp) is Saxon.Type.BuiltInAtomicType type ? ForType(type) : null;

    /// <summary>The instance for a built-in atomic type, or a new one for a type that hasn't got one.</summary>
    internal static XdmAtomicType ForType(Saxon.Type.BuiltInAtomicType type)
    {
        foreach (var t in All)
        {
            if (((Saxon.Type.BuiltInAtomicType)t.underlyingType).IsSameType(type))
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
        new((Saxon.Type.BuiltInAtomicType)type.underlyingType, conversionRules);

    /// <inheritdoc/>
    internal override ConversionRules ConversionRules => _conversionRules;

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
        var builtIn = type as Saxon.Type.BuiltInAtomicType ?? (Saxon.Type.BuiltInAtomicType)type.BuiltInBaseType!;
        while (true)
        {
            if (builtIn.IsSameType((IAtomicType)underlyingType))
            {
                return true;
            }
            if (builtIn.BaseType is not Saxon.Type.BuiltInAtomicType @base)
            {
                return false;
            }
            builtIn = @base;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "xs:" + ((Saxon.Type.BuiltInAtomicType)underlyingType).StructuredQName!.LocalPart;
}
