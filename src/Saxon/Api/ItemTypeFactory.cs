// Ported from net/sf/saxon/s9api/ItemTypeFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Pattern.QName;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Sagain.Api;

/// <summary>Makes item types: from their XPath syntax, by name, or from their parts.</summary>
/// <remarks>
/// Saxon-HE has no schemas, so there's no constructor taking an <c>XsdSchema</c>, and the
/// methods that need one (<see cref="GetSchemaElementTest"/>, <see cref="GetSchemaAttributeTest"/>,
/// a user-defined atomic type, or an element or attribute test with a type) throw a
/// <see cref="SaxonApiException"/> as the Java's do without one. External object types are
/// of .NET types, not Java classes. The deprecated <c>newMap</c> isn't ported.
/// </remarks>
public class ItemTypeFactory
{
    private readonly Configuration _config;

    /// <summary>A factory for a processor.</summary>
    /// <param name="processor">The processor.</param>
    public ItemTypeFactory(Processor processor)
    {
        _config = (processor ?? throw new ArgumentNullException(nameof(processor))).Implementation;
    }

    /// <summary>An item type from its XPath syntax, such as <c>xs:integer</c> or <c>element(foo)</c>.</summary>
    /// <param name="typeDesignation">The item type, with no occurrence indicator; the prefix <c>xs</c> is declared.</param>
    /// <exception cref="SaxonApiException">The syntax isn't valid.</exception>
    public XdmItemType ParseItemType(string typeDesignation)
    {
        try
        {
            var env = new IndependentContext(_config);
            var parser = new XPathParser(env);
            env.SetXPathLanguageLevel(_config.DefaultStaticQueryContext.LanguageVersion == 40 ? 40 : 31);
            env.DeclareNamespace("xs", NamespaceUri.Schema);
            var st = parser.ParseSequenceType(typeDesignation, env);
            if (st.Cardinality != StaticProperty.ExactlyOne)
            {
                parser.Grumble("No occurrence indicator is allowed");
            }
            return new ConstructedItemType(st.PrimaryType, _config);
        }
        catch (XPathException err)
        {
            throw new SaxonApiException(err);
        }
    }

    /// <summary>A sequence type from its XPath syntax, such as <c>xs:integer*</c>.</summary>
    /// <param name="typeDesignation">The sequence type; the prefix <c>xs</c> is declared.</param>
    /// <exception cref="SaxonApiException">The syntax isn't valid.</exception>
    public XdmSequenceType ParseSequenceType(string typeDesignation)
    {
        try
        {
            var env = new IndependentContext(_config);
            var parser = new XPathParser(env);
            env.SetXPathLanguageLevel(_config.DefaultStaticQueryContext.LanguageVersion == 40 ? 40 : 31);
            env.DeclareNamespace("xs", NamespaceUri.Schema);
            var st = parser.ParseSequenceType(typeDesignation, env);
            return XdmSequenceType.MakeSequenceType(ExposeSpecificItemType(st.PrimaryType),
                Cardinality.GetOccurrenceIndicatorForCardinality(st.Cardinality));
        }
        catch (XPathException err)
        {
            throw new SaxonApiException(err);
        }
    }

    /// <summary>An atomic type by name.</summary>
    /// <param name="name">The type's name.</param>
    /// <exception cref="SaxonApiException">There's no such type.</exception>
    public XdmAtomicType GetAtomicType(QName name) =>
        GetAtomicType((name ?? throw new ArgumentNullException(nameof(name))).StructuredQName);

    private XdmAtomicType GetAtomicType(StructuredQName name)
    {
        if (!name.HasUri(NamespaceUri.Schema))
        {
            throw RequireSchema();
        }
        var fp = StandardNames.GetFingerprint(NamespaceUri.Schema, name.LocalPart);
        var builtIn = GetBuiltInAtomicType(fp);
        // The port reads XML 1.0 only.
        return _config.XsdVersion == Configuration.Xsd10
            ? builtIn
            : XdmAtomicType.MakeVariant(builtIn, _config.ConversionRules);
    }

    private XdmAtomicType GetBuiltInAtomicType(int fp) => fp switch
    {
        StandardNames.XsAnyAtomicType => XdmAtomicType.Instance,
        StandardNames.XsString => XdmAtomicType.String,
        StandardNames.XsBoolean => XdmAtomicType.Boolean,
        StandardNames.XsDuration => XdmAtomicType.Duration,
        StandardNames.XsDateTime => XdmAtomicType.DateTime,
        StandardNames.XsDate => XdmAtomicType.Date,
        StandardNames.XsTime => XdmAtomicType.Time,
        StandardNames.XsGYearMonth => XdmAtomicType.GYearMonth,
        StandardNames.XsGMonth => XdmAtomicType.GMonth,
        StandardNames.XsGMonthDay => XdmAtomicType.GMonthDay,
        StandardNames.XsGYear => XdmAtomicType.GYear,
        StandardNames.XsGDay => XdmAtomicType.GDay,
        StandardNames.XsHexBinary => XdmAtomicType.HexBinary,
        StandardNames.XsBase64Binary => XdmAtomicType.Base64Binary,
        StandardNames.XsAnyUri => XdmAtomicType.AnyUri,
        StandardNames.XsQName => XdmAtomicType.QName,
        StandardNames.XsNotation => XdmAtomicType.Notation,
        StandardNames.XsUntypedAtomic => XdmAtomicType.UntypedAtomic,
        StandardNames.XsDecimal => XdmAtomicType.Decimal,
        StandardNames.XsFloat => XdmAtomicType.Float,
        StandardNames.XsDouble => XdmAtomicType.Double,
        StandardNames.XsInteger => XdmAtomicType.Integer,
        StandardNames.XsNonPositiveInteger => XdmAtomicType.NonPositiveInteger,
        StandardNames.XsNegativeInteger => XdmAtomicType.NegativeInteger,
        StandardNames.XsLong => XdmAtomicType.Long,
        StandardNames.XsInt => XdmAtomicType.Int,
        StandardNames.XsShort => XdmAtomicType.Short,
        StandardNames.XsByte => XdmAtomicType.Byte,
        StandardNames.XsNonNegativeInteger => XdmAtomicType.NonNegativeInteger,
        StandardNames.XsPositiveInteger => XdmAtomicType.PositiveInteger,
        StandardNames.XsUnsignedLong => XdmAtomicType.UnsignedLong,
        StandardNames.XsUnsignedInt => XdmAtomicType.UnsignedInt,
        StandardNames.XsUnsignedShort => XdmAtomicType.UnsignedShort,
        StandardNames.XsUnsignedByte => XdmAtomicType.UnsignedByte,
        StandardNames.XsYearMonthDuration => XdmAtomicType.YearMonthDuration,
        StandardNames.XsDayTimeDuration => XdmAtomicType.DayTimeDuration,
        StandardNames.XsNormalizedString => XdmAtomicType.NormalizedString,
        StandardNames.XsToken => XdmAtomicType.Token,
        StandardNames.XsLanguage => XdmAtomicType.Language,
        StandardNames.XsName => XdmAtomicType.Name,
        StandardNames.XsNmtoken => XdmAtomicType.NMToken,
        StandardNames.XsNCName => XdmAtomicType.NCName,
        StandardNames.XsId => XdmAtomicType.Id,
        StandardNames.XsIdref => XdmAtomicType.IdRef,
        StandardNames.XsEntity => XdmAtomicType.Entity,
        StandardNames.XsDateTimeStamp => XdmAtomicType.DateTimeStamp,
        _ => throw new SaxonApiException("Unknown atomic type " + _config.NamePool.GetClarkName(fp)),
    };

#pragma warning disable CA1822 // An instance member, as in the Java
    /// <summary>The item type for a kind of node, such as <c>element()</c>.</summary>
    /// <param name="kind">The kind of node.</param>
    public XdmItemType GetNodeKindTest(XdmNodeKind kind) => kind ?? throw new ArgumentNullException(nameof(kind));
#pragma warning restore CA1822

    /// <summary>The item type for elements, attributes or processing instructions with a name.</summary>
    /// <param name="kind">The kind of node: element, attribute or processing instruction.</param>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException">Another kind of node, or a processing instruction name in a namespace.</exception>
    /// <remarks>
    /// The Java tests that a processing instruction's name is in no namespace the wrong way
    /// round, rejecting every name in no namespace (bug 89, SAXON-BUGS.md); the port rejects a
    /// name in a namespace.
    /// </remarks>
    public XdmItemType GetItemType(XdmNodeKind kind, QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var k = GetNodeKindNumber(kind);
        if (k == SaxonType.Element || k == SaxonType.Attribute || k == SaxonType.ProcessingInstruction)
        {
            if (k == SaxonType.ProcessingInstruction && !name.NamespaceUri.IsEmpty)
            {
                throw new ArgumentException("The name of a processing instruction must not be in a namespace");
            }
            var t = new NamedXNodeType(k, name.StructuredQName, _config);
            return new ConstructedItemType(t, _config);
        }
        throw new ArgumentException("Node kind must be element, attribute, or processing-instruction");
    }

    private static int GetNodeKindNumber(XdmNodeKind kind) => (kind ?? throw new ArgumentNullException(nameof(kind))).Kind;

#pragma warning disable CA1822 // An instance member, as in the Java
    /// <summary><c>schema-element(name)</c>: needs a schema, which Saxon-HE doesn't have.</summary>
    /// <param name="name">The element's name.</param>
    /// <exception cref="SaxonApiException">Always.</exception>
    public XdmItemType GetSchemaElementTest(QName name) => throw RequireSchema();
#pragma warning restore CA1822

    /// <summary><c>element(name, type)</c>, or <c>element(*)</c> for a null name.</summary>
    /// <param name="name">The element's name, or null for any.</param>
    /// <param name="schemaType">The type, or null for any (a type needs a schema, which Saxon-HE doesn't have).</param>
    /// <param name="nillable">Whether the element may be nilled.</param>
    /// <exception cref="SaxonApiException">A type is given.</exception>
    public XdmItemType GetElementTest(QName? name, QName? schemaType, bool nillable) =>
        GetElementOrAttributeTest(SaxonType.Element, name, schemaType, nillable);

#pragma warning disable CA1822 // An instance member, as in the Java
    /// <summary><c>schema-attribute(name)</c>: needs a schema, which Saxon-HE doesn't have.</summary>
    /// <param name="name">The attribute's name.</param>
    /// <exception cref="SaxonApiException">Always.</exception>
    public XdmItemType GetSchemaAttributeTest(QName name) => throw RequireSchema();
#pragma warning restore CA1822

    /// <summary><c>attribute(name, type)</c>, or <c>attribute(*)</c> for a null name.</summary>
    /// <param name="name">The attribute's name, or null for any.</param>
    /// <param name="schemaType">The type, or null for any (a type needs a schema, which Saxon-HE doesn't have).</param>
    /// <exception cref="SaxonApiException">A type is given.</exception>
    public XdmItemType GetAttributeTest(QName? name, QName? schemaType) =>
        GetElementOrAttributeTest(SaxonType.Attribute, name, schemaType, true);

    private ConstructedItemType GetElementOrAttributeTest(int nodeKind, QName? name, QName? schemaType, bool nillable)
    {
        IQNameTest namePredicate = AnyQNameTest.Instance;
        ISchemaType contentType = AnyType.Instance;
        if (schemaType is not null)
        {
            throw RequireSchema();
        }
        if (name is not null)
        {
            var elementFp = _config.NamePool.AllocateFingerprint(name.NamespaceUri, name.LocalName);
            namePredicate = new SpecificQNameTest(_config.NamePool, elementFp);
        }
        var resultType = new NamedXNodeType(nodeKind, namePredicate, contentType, nillable, _config);
        return new ConstructedItemType(resultType, _config);
    }

    /// <summary><c>document-node(E)</c> for an element test E.</summary>
    /// <param name="elementTest">The element test.</param>
    /// <exception cref="ArgumentException">The type isn't an element test.</exception>
    public XdmItemType GetDocumentTest(XdmItemType elementTest)
    {
        var test = (elementTest ?? throw new ArgumentNullException(nameof(elementTest))).UnderlyingItemType;
        if (test is not XNodeType xTest || test.PrimitiveType != SaxonType.Element)
        {
            throw new ArgumentException("Supplied itemType is not an element test");
        }
        return new ConstructedItemType(new DocumentNodeType(xTest), _config);
    }

    /// <summary><c>map(K, V)</c>.</summary>
    /// <param name="keyType">The key type, which must be atomic.</param>
    /// <param name="valueType">The value type.</param>
    /// <exception cref="ArgumentException">The key type isn't atomic.</exception>
    public XdmItemType GetMapType(XdmItemType keyType, XdmSequenceType valueType)
    {
        if (keyType?.UnderlyingItemType is not IAtomicType atomic)
        {
            throw new ArgumentException("Map key must be atomic");
        }
        return new ConstructedItemType(
            new MapType(atomic, (valueType ?? throw new ArgumentNullException(nameof(valueType))).UnderlyingSequenceType),
            _config);
    }

    /// <summary><c>function(A1, A2, ...) as R</c>.</summary>
    /// <param name="returnType">The result type.</param>
    /// <param name="argumentTypes">The argument types.</param>
    public XdmItemType GetFunctionType(XdmSequenceType returnType, params XdmSequenceType[] argumentTypes)
    {
        if (returnType is null)
        {
            throw new ArgumentNullException(nameof(returnType));
        }
        argumentTypes ??= [];
        var basicArgTypes = new SequenceType[argumentTypes.Length];
        for (var i = 0; i < basicArgTypes.Length; i++)
        {
            basicArgTypes[i] = argumentTypes[i].UnderlyingSequenceType;
        }
        return new ConstructedItemType(new SpecificFunctionType(basicArgTypes, returnType.UnderlyingSequenceType), _config);
    }

    /// <summary><c>array(M)</c>.</summary>
    /// <param name="memberType">The member type.</param>
    public XdmItemType GetArrayType(XdmSequenceType memberType) =>
        new ConstructedItemType(
            new ArrayItemType((memberType ?? throw new ArgumentNullException(nameof(memberType))).UnderlyingSequenceType),
            _config);

    /// <summary>The most specific item type of an item.</summary>
    /// <param name="item">The item.</param>
    public XdmItemType GetItemType(XdmItem item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (item.IsAtomic())
        {
            var value = (Saxon.Value.AtomicValue)item.UnderlyingValue;
            return new ConstructedItemType(value.ItemType, _config);
        }
        if (item.IsNode())
        {
            var node = (INodeInfo)item.UnderlyingValue;
            var kind = node.NodeKind;
            if (node.LocalPart.Length == 0)
            {
                return new ConstructedItemType(NodeKindType.MakeNodeKindTest(kind), _config);
            }
            return new ConstructedItemType(
                new NamedXNodeType(node.NodeKind,
                    new SpecificQNameTest(node.QName, _config.NamePool),
                    node.SchemaType!,
                    true,
                    _config), _config);
        }
        var it = item.UnderlyingValue;
        if (it is MapItem)
        {
            return XdmAnyMapType.Instance;
        }
        if (it is ArrayItem)
        {
            return XdmAnyArrayType.Instance;
        }
        if (it.Genre == Genre.External)
        {
            return new ConstructedItemType(AnyExternalObjectType.Instance, _config);
        }
        var fit = ((IFunctionItem)it).FunctionItemType;
        return new ConstructedItemType(new SpecificFunctionType(fit.ArgumentTypes!, fit.ResultType), _config);
    }

    /// <summary>The item type of external objects wrapping .NET objects of a type.</summary>
    /// <param name="externalType">The .NET type.</param>
    public XdmItemType GetExternalObjectType(System.Type externalType)
    {
        DotNetExternalObjectType result;
        lock (_config)
        {
            result = DotNetExternalObjectType.Of(externalType ?? throw new ArgumentNullException(nameof(externalType)));
        }
        return new ConstructedItemType(result, _config);
    }

    /// <summary>Wraps a .NET object as an external object, which can be passed as a parameter
    /// to a stylesheet or query, for extension functions.</summary>
    /// <param name="value">The object; not null.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method of the factory, as in the Java.")]
    public XdmItem GetExternalObject(object value) =>
        (XdmItem)XdmValue.Wrap(new ObjectValue<object>(value ?? throw new ArgumentNullException(nameof(value))));

    /// <summary>Wraps an underlying item type.</summary>
    /// <param name="it">The underlying type.</param>
    internal XdmItemType ExposeItemType(IItemType it) => new ConstructedItemType(it, _config);

    /// <summary>
    /// An item type as the most specific API class: the shared instance for a built-in atomic
    /// type, a node kind, or any item, node, function, map or array; otherwise as
    /// <see cref="ExposeItemType"/>. (New in the port, for SaxonCS's <c>Processor.ParseItemType</c>.)
    /// </summary>
    internal XdmItemType ExposeSpecificItemType(IItemType it) => it switch
    {
        BuiltInAtomicType t => XdmAtomicType.ForType(t),
        NodeKindType k => XdmNodeKind.ForKind(k.NodeKind),
        _ when it == AnyItemType.Instance => XdmAnyItemType.Instance,
        _ when it == AnyXNodeType.Instance => XdmAnyNodeType.Instance,
        _ when it == AnyFunctionType.Instance => XdmAnyFunctionType.Instance,
        _ when it == MapType.AnyMapType => XdmAnyMapType.Instance,
        _ when it == ArrayItemType.AnyArrayType => XdmAnyArrayType.Instance,
        _ => ExposeItemType(it),
    };

    private static SaxonApiException RequireSchema() =>
        new("To obtain a user-defined type, the ItemTypeFactory must be associated with a specific XsdSchema");
}
