// Ported from net/sf/saxon/s9api/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// An item type, as used in sequence types. The built-in types are the instances of
/// <see cref="XdmAtomicType"/>, <see cref="XdmNodeKind"/>, <see cref="XdmAnyItemType"/>,
/// <see cref="XdmAnyNodeType"/>, <see cref="XdmAnyFunctionType"/>, <see cref="XdmAnyMapType"/>
/// and <see cref="XdmAnyArrayType"/>, and <see cref="ItemTypeFactory"/> makes others.
/// </summary>
/// <remarks>
/// The Java's <c>s9api.ItemType</c>, named and arranged as in SaxonCS's published API (the
/// Java's constants are instances of the subclasses: <c>ANY_ITEM</c> is
/// <see cref="XdmAnyItemType.Instance"/>, <c>ELEMENT_NODE</c> is <see cref="XdmNodeKind.Element"/>,
/// <c>DATE_TIME</c> is <see cref="XdmAtomicType.DateTime"/>, and so on). Its <c>Predicate</c>
/// interface is <see cref="Matches"/>.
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

    private protected static readonly ConversionRules DefaultConversionRules = new()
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

    /// <summary>The item type that no item matches (<c>xs:error</c>).</summary>
#pragma warning disable CA1720 // The name of the type
    public static readonly XdmItemType Error = new SimpleItemType(ErrorType.Instance,
        _ => false,
        other => other.UnderlyingItemType is ErrorType);
#pragma warning restore CA1720

    /// <summary><c>xs:numeric</c>.</summary>
    public static readonly XdmItemType Numeric = new SimpleItemType(NumericType.Instance,
        item => item.UnderlyingValue is NumericValue,
        other => XdmAtomicType.Decimal.Subsumes(other) || XdmAtomicType.Double.Subsumes(other)
            || XdmAtomicType.Float.Subsumes(other));

    /// <summary>An item type given by its tests.</summary>
    private protected sealed class SimpleItemType(IItemType type, Func<XdmItem, bool> matches, Func<XdmItemType, bool> subsumes)
        : XdmItemType(type)
    {
        public override bool Matches(XdmItem item) => matches(item);

        public override bool Subsumes(XdmItemType other) => subsumes(other);
    }

    /// <summary>A sequence type of this item type with an occurrence indicator.</summary>
    /// <param name="indicator">
    /// The occurrence indicator, one of <see cref="XdmSequenceType.ONE"/>, <c>'?'</c>,
    /// <c>'*'</c>, <c>'+'</c> or <see cref="XdmSequenceType.ZERO"/>.
    /// </param>
    /// <exception cref="ArgumentException">The indicator isn't one of those.</exception>
    public XdmSequenceType Occurs(char indicator) => new(this, indicator);

    /// <summary>The most specific item type that an item is an instance of.</summary>
    /// <param name="item">The item.</param>
    /// <param name="processor">The processor.</param>
    public static XdmItemType ForItem(XdmItem item, Processor processor) =>
        new ItemTypeFactory(processor ?? throw new ArgumentNullException(nameof(processor)))
            .GetItemType(item ?? throw new ArgumentNullException(nameof(item)));

    /// <summary>The rules for converting strings to values of this type.</summary>
    internal virtual ConversionRules ConversionRules => DefaultConversionRules;

    /// <summary>Whether an item matches this type.</summary>
    /// <param name="item">The item.</param>
    public abstract bool Matches(XdmItem item);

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
    internal virtual IItemType UnderlyingItemType => underlyingType;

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
                    return "Q{" + Sagain.Lib.NamespaceConstant.Schema + "}anyType";
                }
                st = @base;
            }
        }
        return type.ToString()!;
    }
}
