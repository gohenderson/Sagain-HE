// Ported from net/sf/saxon/s9api/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Api;

/// <summary>
/// An item type, as used in sequence types: the built-in atomic types and node kinds are
/// constants here, and <see cref="ItemTypeFactory"/> makes others.
/// </summary>
/// <remarks>
/// The Java's <c>s9api.ItemType</c> (named <c>XdmItemType</c> here, as in Saxonica's .NET API,
/// so that it doesn't clash with the internal item types); its <c>Predicate</c> interface is
/// <see cref="Matches"/>. The constants have .NET names (<c>ANY_ITEM</c> is
/// <see cref="AnyItem"/>, <c>DATE_TIME</c> is <see cref="DateTime"/>, and so on).
/// </remarks>
public abstract class XdmItemType : IEquatable<XdmItemType>
{
    /// <summary>The underlying item type.</summary>
    private protected readonly IItemType underlyingType;

    /// <summary>An item type over an underlying one.</summary>
    /// <param name="underlyingType">The underlying type.</param>
    private protected XdmItemType(IItemType underlyingType)
    {
        this.underlyingType = underlyingType;
    }

    private static readonly ConversionRules DefaultConversionRules = new()
    {
        StringToDoubleConverter = StringToDouble.Instance,
        UriChecker = StandardUriChecker.Instance,
    };

    /// <summary>Whether this is an atomic type.</summary>
    public bool IsAtomic => UnderlyingItemType.IsAtomicType;

    /// <summary>A sequence type of this item type with an occurrence indicator.</summary>
    /// <param name="occurrenceIndicator">The occurrence indicator.</param>
    public XdmSequenceType With(OccurrenceIndicator occurrenceIndicator) =>
        XdmSequenceType.MakeSequenceType(this, occurrenceIndicator);

    /// <summary>A sequence type of exactly one item of this type.</summary>
    public XdmSequenceType One => XdmSequenceType.MakeSequenceType(this, OccurrenceIndicator.One);

    /// <summary>A sequence type of one or more items of this type.</summary>
    public XdmSequenceType OneOrMore => XdmSequenceType.MakeSequenceType(this, OccurrenceIndicator.OneOrMore);

    /// <summary>A sequence type of any number of items of this type.</summary>
    public XdmSequenceType ZeroOrMore => XdmSequenceType.MakeSequenceType(this, OccurrenceIndicator.ZeroOrMore);

    /// <summary>A sequence type of zero or one item of this type.</summary>
    public XdmSequenceType ZeroOrOne => XdmSequenceType.MakeSequenceType(this, OccurrenceIndicator.ZeroOrOne);

    private sealed class SimpleItemType(IItemType type, Func<XdmItem, bool> matches, Func<XdmItemType, bool> subsumes)
        : XdmItemType(type)
    {
        public override bool Matches(XdmItem item) => matches(item);

        public override bool Subsumes(XdmItemType other) => subsumes(other);
    }

    private static SimpleItemType NodeKind(NodeKindType type, int kind, UType uType) => new SimpleItemType(type,
        item => item.UnderlyingValue is INodeInfo node && node.NodeKind == kind,
        other => other.UnderlyingItemType.UType.Equals(uType));

#pragma warning disable CA1720 // The names of the types
    /// <summary><c>item()</c>.</summary>
    public static readonly XdmItemType AnyItem = new SimpleItemType(AnyItemType.Instance, _ => true, _ => true);

    /// <summary><c>function(*)</c>.</summary>
    public static readonly XdmItemType AnyFunction = new SimpleItemType(AnyFunctionType.Instance,
        item => item.UnderlyingValue is IFunctionItem,
        other => other.UnderlyingItemType is IFunctionItemType);

    /// <summary><c>node()</c>.</summary>
    public static readonly XdmItemType AnyNode = new SimpleItemType(AnyXNodeType.Instance,
        item => item.UnderlyingValue is INodeInfo,
        other => other.UnderlyingItemType is INodeTest);

    /// <summary><c>attribute()</c>.</summary>
    public static readonly XdmItemType AttributeNode = NodeKind(NodeKindType.Attribute, SaxonType.Attribute, UType.Attribute);

    /// <summary><c>comment()</c>.</summary>
    public static readonly XdmItemType CommentNode = NodeKind(NodeKindType.Comment, SaxonType.Comment, UType.Comment);

    /// <summary><c>text()</c>.</summary>
    public static readonly XdmItemType TextNode = NodeKind(NodeKindType.Text, SaxonType.Text, UType.Text);

    /// <summary><c>element()</c>.</summary>
    public static readonly XdmItemType ElementNode = NodeKind(NodeKindType.Element, SaxonType.Element, UType.Element);

    /// <summary><c>document-node()</c>.</summary>
    public static readonly XdmItemType DocumentNode = NodeKind(NodeKindType.Document, SaxonType.Document, UType.Document);

    /// <summary><c>namespace-node()</c>.</summary>
    public static readonly XdmItemType NamespaceNode = NodeKind(NodeKindType.Namespace, SaxonType.Namespace, UType.Namespace);

    /// <summary><c>processing-instruction()</c>.</summary>
    public static readonly XdmItemType ProcessingInstructionNode =
        NodeKind(NodeKindType.ProcessingInstruction, SaxonType.ProcessingInstruction, UType.Pi);

    /// <summary><c>map(*)</c>.</summary>
    public static readonly XdmItemType AnyMap = new SimpleItemType(MapType.AnyMapType,
        item => item.UnderlyingValue is MapItem,
        other => other.UnderlyingItemType is MapType);

    /// <summary><c>array(*)</c>.</summary>
    public static readonly XdmItemType AnyArray = new SimpleItemType(ArrayItemType.AnyArrayType,
        item => item.UnderlyingValue is ArrayItem,
        other => other.UnderlyingItemType is ArrayItemType);

    /// <summary><c>xs:anyAtomicType</c>.</summary>
    public static readonly XdmItemType AnyAtomicValue = Atomic(Type.BuiltInAtomicType.AnyAtomic, DefaultConversionRules);

    /// <summary>The type that no item matches (<c>xs:error</c>).</summary>
    public static readonly XdmItemType Error = new SimpleItemType(ErrorType.Instance,
        _ => false,
        other => other.UnderlyingItemType is ErrorType);
#pragma warning restore CA1720

    /// <summary>A built-in atomic type.</summary>
    private protected sealed class BuiltInAtomicItemType : XdmItemType
    {
        private readonly ConversionRules _conversionRules;

        public BuiltInAtomicItemType(Type.BuiltInAtomicType underlyingType, ConversionRules conversionRules)
            : base(underlyingType)
        {
            _conversionRules = conversionRules;
        }

        public static BuiltInAtomicItemType MakeVariant(BuiltInAtomicItemType type, ConversionRules conversionRules) =>
            new((Type.BuiltInAtomicType)type.underlyingType, conversionRules);

        public override ConversionRules ConversionRules => _conversionRules;

        public override bool Matches(XdmItem item) =>
            item.UnderlyingValue is AtomicValue value && SubsumesUnderlyingType(value.ItemType);

        public override bool Subsumes(XdmItemType other)
        {
            var otherType = other.UnderlyingItemType;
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

        public override string ToString() => "xs:" + ((Type.BuiltInAtomicType)underlyingType).StructuredQName!.LocalPart;
    }

#pragma warning disable CS1591, CA1720 // The built-in atomic types, named as in XML Schema
    public static readonly XdmItemType String = Atomic(Type.BuiltInAtomicType.String, DefaultConversionRules);
    public static readonly XdmItemType Boolean = Atomic(Type.BuiltInAtomicType.Boolean, DefaultConversionRules);
    public static readonly XdmItemType Duration = Atomic(Type.BuiltInAtomicType.Duration, DefaultConversionRules);
    public static readonly XdmItemType DateTime = Atomic(Type.BuiltInAtomicType.DateTime, DefaultConversionRules);
    public static readonly XdmItemType Date = Atomic(Type.BuiltInAtomicType.Date, DefaultConversionRules);
    public static readonly XdmItemType Time = Atomic(Type.BuiltInAtomicType.Time, DefaultConversionRules);
    public static readonly XdmItemType GYearMonth = Atomic(Type.BuiltInAtomicType.GYearMonth, DefaultConversionRules);
    public static readonly XdmItemType GMonth = Atomic(Type.BuiltInAtomicType.GMonth, DefaultConversionRules);
    public static readonly XdmItemType GMonthDay = Atomic(Type.BuiltInAtomicType.GMonthDay, DefaultConversionRules);
    public static readonly XdmItemType GYear = Atomic(Type.BuiltInAtomicType.GYear, DefaultConversionRules);
    public static readonly XdmItemType GDay = Atomic(Type.BuiltInAtomicType.GDay, DefaultConversionRules);
    public static readonly XdmItemType HexBinary = Atomic(Type.BuiltInAtomicType.HexBinary, DefaultConversionRules);
    public static readonly XdmItemType Base64Binary = Atomic(Type.BuiltInAtomicType.Base64Binary, DefaultConversionRules);
    public static readonly XdmItemType AnyUri = Atomic(Type.BuiltInAtomicType.AnyUri, DefaultConversionRules);
    public static readonly XdmItemType QName = Atomic(Type.BuiltInAtomicType.QName, DefaultConversionRules);
    public static readonly XdmItemType Notation = Atomic(Type.BuiltInAtomicType.Notation, DefaultConversionRules);
    public static readonly XdmItemType UntypedAtomic = Atomic(Type.BuiltInAtomicType.UntypedAtomic, DefaultConversionRules);
    public static readonly XdmItemType Decimal = Atomic(Type.BuiltInAtomicType.Decimal, DefaultConversionRules);
    public static readonly XdmItemType Float = Atomic(Type.BuiltInAtomicType.Float, DefaultConversionRules);
    public static readonly XdmItemType Double = Atomic(Type.BuiltInAtomicType.Double, DefaultConversionRules);
    public static readonly XdmItemType Integer = Atomic(Type.BuiltInAtomicType.Integer, DefaultConversionRules);
    public static readonly XdmItemType NonPositiveInteger = Atomic(Type.BuiltInAtomicType.NonPositiveInteger, DefaultConversionRules);
    public static readonly XdmItemType NegativeInteger = Atomic(Type.BuiltInAtomicType.NegativeInteger, DefaultConversionRules);
    public static readonly XdmItemType Long = Atomic(Type.BuiltInAtomicType.Long, DefaultConversionRules);
    public static readonly XdmItemType Int = Atomic(Type.BuiltInAtomicType.Int, DefaultConversionRules);
    public static readonly XdmItemType Short = Atomic(Type.BuiltInAtomicType.Short, DefaultConversionRules);
    public static readonly XdmItemType Byte = Atomic(Type.BuiltInAtomicType.Byte, DefaultConversionRules);
    public static readonly XdmItemType NonNegativeInteger = Atomic(Type.BuiltInAtomicType.NonNegativeInteger, DefaultConversionRules);
    public static readonly XdmItemType PositiveInteger = Atomic(Type.BuiltInAtomicType.PositiveInteger, DefaultConversionRules);
    public static readonly XdmItemType UnsignedLong = Atomic(Type.BuiltInAtomicType.UnsignedLong, DefaultConversionRules);
    public static readonly XdmItemType UnsignedInt = Atomic(Type.BuiltInAtomicType.UnsignedInt, DefaultConversionRules);
    public static readonly XdmItemType UnsignedShort = Atomic(Type.BuiltInAtomicType.UnsignedShort, DefaultConversionRules);
    public static readonly XdmItemType UnsignedByte = Atomic(Type.BuiltInAtomicType.UnsignedByte, DefaultConversionRules);
    public static readonly XdmItemType YearMonthDuration = Atomic(Type.BuiltInAtomicType.YearMonthDuration, DefaultConversionRules);
    public static readonly XdmItemType DayTimeDuration = Atomic(Type.BuiltInAtomicType.DayTimeDuration, DefaultConversionRules);
    public static readonly XdmItemType NormalizedString = Atomic(Type.BuiltInAtomicType.NormalizedString, DefaultConversionRules);
    public static readonly XdmItemType Token = Atomic(Type.BuiltInAtomicType.Token, DefaultConversionRules);
    public static readonly XdmItemType Language = Atomic(Type.BuiltInAtomicType.Language, DefaultConversionRules);
    public static readonly XdmItemType Name = Atomic(Type.BuiltInAtomicType.Name, DefaultConversionRules);
    public static readonly XdmItemType Nmtoken = Atomic(Type.BuiltInAtomicType.Nmtoken, DefaultConversionRules);
    public static readonly XdmItemType NCName = Atomic(Type.BuiltInAtomicType.NCName, DefaultConversionRules);
    public static readonly XdmItemType Id = Atomic(Type.BuiltInAtomicType.Id, DefaultConversionRules);
    public static readonly XdmItemType IdRef = Atomic(Type.BuiltInAtomicType.IdRef, DefaultConversionRules);
    public static readonly XdmItemType Entity = Atomic(Type.BuiltInAtomicType.Entity, DefaultConversionRules);
    public static readonly XdmItemType DateTimeStamp = Atomic(Type.BuiltInAtomicType.DateTimeStamp, DefaultConversionRules);
#pragma warning restore CS1591, CA1720

    /// <summary>A built-in atomic type with other conversion rules.</summary>
    internal static XdmItemType MakeVariant(XdmItemType type, ConversionRules conversionRules) =>
        BuiltInAtomicItemType.MakeVariant((BuiltInAtomicItemType)type, conversionRules);

    private static BuiltInAtomicItemType Atomic(Type.BuiltInAtomicType underlyingType, ConversionRules conversionRules) =>
        new BuiltInAtomicItemType(underlyingType, conversionRules);

    /// <summary><c>xs:numeric</c>.</summary>
    public static readonly XdmItemType Numeric = new SimpleItemType(NumericType.Instance,
        item => item.UnderlyingValue is NumericValue,
        other => Decimal.Subsumes(other) || Double.Subsumes(other) || Float.Subsumes(other));

    /// <summary>The rules for converting strings to values of this type.</summary>
    public virtual ConversionRules ConversionRules => DefaultConversionRules;

    /// <summary>Whether an item matches this type.</summary>
    /// <param name="item">The item.</param>
    public abstract bool Matches(XdmItem item);

    /// <summary>A built-in atomic type by its local name in the XML Schema namespace, or null.</summary>
    /// <param name="localName">The local name, such as <c>integer</c>.</param>
    public static XdmItemType? BuiltInAtomicType(string localName)
    {
        var fp = StandardNames.GetFingerprint(NamespaceUri.Schema, localName);
        if (fp == -1)
        {
            return null;
        }
        return BuiltInType.GetSchemaType(fp) is Type.BuiltInAtomicType type ? Atomic(type, DefaultConversionRules) : null;
    }

    /// <summary>Validates a string against this atomic type, giving the value.</summary>
    /// <param name="value">The string.</param>
    /// <exception cref="NotSupportedException">The type isn't atomic.</exception>
    /// <exception cref="SaxonApiException">The string isn't valid for the type.</exception>
    public XdmAtomicValue ValidateAtomic(string value)
    {
        if (!IsAtomic)
        {
            throw new NotSupportedException("Item type " + this + " is not atomic");
        }
        var aType = (IAtomicType)UnderlyingItemType;
        var converter = aType.GetStringConverter(ConversionRules);
        var str = StringView.Of(value);
        var result = converter.ConvertString(str);
        try
        {
            return new XdmAtomicValue(result.AsAtomic());
        }
        catch (ValidationException ve)
        {
            throw new SaxonApiException(ve);
        }
    }

    /// <summary>Whether every item of another type is of this type.</summary>
    /// <param name="other">The other type.</param>
    public abstract bool Subsumes(XdmItemType other);

    /// <summary>The underlying item type.</summary>
    public virtual IItemType UnderlyingItemType => underlyingType;

    /// <summary>The type's name, if it's a named schema type; otherwise null.</summary>
    public Api.QName? TypeName =>
        UnderlyingItemType is ISchemaType { StructuredQName: { } name } ? new Api.QName(name) : null;

    /// <summary>Whether two item types have the same underlying type.</summary>
    public sealed override bool Equals(object? obj) => Equals(obj as XdmItemType);

    /// <summary>Whether two item types have the same underlying type.</summary>
    public bool Equals(XdmItemType? other) => other is not null && UnderlyingItemType.Equals(other.UnderlyingItemType);

    /// <inheritdoc/>
    public sealed override int GetHashCode() => UnderlyingItemType.GetHashCode();

    /// <summary>
    /// The type as an EQName for a schema type (preceded by "&lt;" for an anonymous type,
    /// naming its nearest named base type), or else as in XPath.
    /// </summary>
    public override string ToString()
    {
        var type = UnderlyingItemType;
        if (type is ISchemaType st)
        {
            var marker = "";
            while (true)
            {
                var name = st.StructuredQName;
                if (name is not null)
                {
                    return marker + name.EQName;
                }
                marker = "<";
                var @base = st.BaseType;
                if (@base is null)
                {
                    return "Q{" + NamespaceConstant.Schema + "}anyType";
                }
                st = @base;
            }
        }
        return type.ToString()!;
    }
}
