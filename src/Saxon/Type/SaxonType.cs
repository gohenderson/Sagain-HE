// Ported from net/sf/saxon/type/Type.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// Codes for the kinds of node and other item types, and helpers about types. Java
/// <c>Type</c>, renamed so it doesn't clash with <c>System.Type</c> or the
/// <c>Sagain.Type</c> namespace.
/// </summary>
/// <remarks>
/// Node kind codes are DOM's; the codes for built-in atomic types are fingerprints from
/// <see cref="StandardNames"/>.
/// </remarks>
internal static class SaxonType
{
    /// <summary>An element node: <c>element()</c>.</summary>
    public const short Element = 1;

    /// <summary>An attribute node: <c>attribute()</c>.</summary>
    public const short Attribute = 2;

    /// <summary>A text node: <c>text()</c>.</summary>
    public const short Text = 3;

    /// <summary>A text node stored in the tiny tree as compressed whitespace.</summary>
    public const short WhitespaceText = 4;

    /// <summary>A processing-instruction node.</summary>
    public const short ProcessingInstruction = 7;

    /// <summary>A comment node.</summary>
    public const short Comment = 8;

    /// <summary>A document node.</summary>
    public const short Document = 9;

    /// <summary>A namespace node.</summary>
    public const short Namespace = 13;

    /// <summary>Dummy node kind used in the tiny tree to mark the end of the tree.</summary>
    public const short Stopper = 11;

    /// <summary>Dummy node kind used in the tiny tree to contain a parent pointer.</summary>
    public const short ParentPointer = 12;

    /// <summary>Node kind used in the tiny tree for an element with only text content (<c>kind &amp; 0x0f</c> is <see cref="Element"/>).</summary>
    public const short TextualElement = 17;

    /// <summary>Any XML node.</summary>
    public const short XNode = 0;

    /// <summary>The item type of any XML node, <c>node()</c>. (Java <c>XNODE_TYPE</c>.)</summary>
    public static IItemType XNodeType => Sagain.Type.GNode.AnyXNodeType.Instance;

    /// <summary>Any node: an XML node or a JNode.</summary>
    public const int GNode = 22;

    /// <summary>Any JNode.</summary>
    public const int JNode = 23;

    /// <summary>Any item.</summary>
    public const short Item = 88;

    /// <summary>The item type of any item, <c>item()</c>. (Java <c>ITEM_TYPE</c>.)</summary>
    public static IItemType ItemType => AnyItemType.Instance;

    /// <summary>Any function item.</summary>
    public const short Function = 99;

    /// <summary>The type of an item, for error messages.</summary>
    /// <remarks>Any item the Java doesn't name gives its .NET type name.</remarks>
    public static string DisplayTypeName(IItem item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (item is INodeInfo node)
        {
            switch (node.NodeKind)
            {
                case Document:
                    return "document-node()";
                case Element:
                    {
                        var annotation = node.SchemaType!;
                        return annotation.IsAnonymousType
                            ? "element(" + node.DisplayName + ")"
                            : "element(" + node.DisplayName + ", " + annotation.DisplayName + ")";
                    }
                case Attribute:
                    {
                        var annotation2 = node.SchemaType!;
                        return annotation2.IsAnonymousType
                            ? "attribute(" + node.DisplayName + ")"
                            : "attribute(" + node.DisplayName + ", " + annotation2.DisplayName + ")";
                    }
                case Text:
                    return "text()";
                case Comment:
                    return "comment()";
                case ProcessingInstruction:
                    return "processing-instruction()";
                case Namespace:
                    return "namespace()";
                default:
                    return "";
            }
        }
        if (item.Genre == Genre.External)
        {
            return ObjectValue.DisplayTypeName(((IAnyExternalObject)item).WrappedObject);
        }
        if (item is AtomicValue av)
        {
            return av.ItemType.ToString()!;
        }
        if (item is IFunctionItem)
        {
            return "function(*)";
        }
        return item.GetType().ToString();
    }

    /// <summary>The built-in item type with a name, or null if there's none.</summary>
    public static IItemType? GetBuiltInItemType(NamespaceUri ns, string localName) =>
        BuiltInType.GetSchemaType(StandardNames.GetFingerprint(ns, localName)) as IItemType;

    /// <summary>The built-in simple type with a name, or null if there's none.</summary>
    public static ISimpleType? GetBuiltInSimpleType(NamespaceUri ns, string localName) =>
        BuiltInType.GetSchemaType(StandardNames.GetFingerprint(ns, localName)) is ISimpleType { IsBuiltInType: true } t ? t : null;

    /// <summary>Whether one atomic type is the same as another or derived from it.</summary>
    /// <exception cref="XPathException">Two different types have the same name (XTSE0220): the schema was loaded twice.</exception>
    public static bool IsSubType(IAtomicType one, IAtomicType two)
    {
        if (one is null)
        {
            throw new ArgumentNullException(nameof(one));
        }
        if (two is null)
        {
            throw new ArgumentNullException(nameof(two));
        }
        while (true)
        {
            if (one.Fingerprint == two.Fingerprint)
            {
                if (!ReferenceEquals(one, two) && !one.IsBuiltInType && !two.IsBuiltInType)
                {
                    throw new XPathException("There are two different types with the same name " + one.EQName
                        + "; this probably means the schema has been loaded twice, once to validate a source document, "
                        + "and once as a static schema import.", "XTSE0220");
                }
                return true;
            }
            if (one.BaseType is IAtomicType s)
            {
                one = s;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Whether a fingerprint is a primitive atomic type, counting xs:integer, the two duration
    /// subtypes, xs:untypedAtomic, xs:anyAtomicType, xs:numeric and xs:anySimpleType as primitive.
    /// </summary>
    public static bool IsPrimitiveAtomicType(int fingerprint) =>
        fingerprint >= 0 && (fingerprint <= StandardNames.XsInteger
                             || fingerprint == StandardNames.XsNumeric
                             || fingerprint == StandardNames.XsUntypedAtomic
                             || fingerprint == StandardNames.XsAnyAtomicType
                             || fingerprint == StandardNames.XsDayTimeDuration
                             || fingerprint == StandardNames.XsYearMonthDuration
                             || fingerprint == StandardNames.XsAnySimpleType);

    /// <summary>Whether a fingerprint is a primitive atomic type in the sense of UTypes.</summary>
    public static bool IsPrimitiveAtomicUType(int fingerprint) =>
        fingerprint >= 0 && fingerprint <= StandardNames.XsInteger;

    /// <summary>Whether values of two primitive types can always be compared (<c>eq</c>, or <c>lt</c> if <paramref name="ordered"/>).</summary>
    public static bool IsGuaranteedComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (ReferenceEquals(t1, t2))
        {
            return true; // short cut
        }
        if (t1.IsPrimitiveNumeric)
        {
            return t2.IsPrimitiveNumeric;
        }
        if (t1.Equals(BuiltInAtomicType.UntypedAtomic) || t1.Equals(BuiltInAtomicType.AnyUri))
        {
            t1 = BuiltInAtomicType.String;
        }
        if (t2.Equals(BuiltInAtomicType.UntypedAtomic) || t2.Equals(BuiltInAtomicType.AnyUri))
        {
            t2 = BuiltInAtomicType.String;
        }
        if (!ordered)
        {
            if (t1.Equals(BuiltInAtomicType.DayTimeDuration))
            {
                t1 = BuiltInAtomicType.Duration;
            }
            if (t2.Equals(BuiltInAtomicType.DayTimeDuration))
            {
                t2 = BuiltInAtomicType.Duration;
            }
            if (t1.Equals(BuiltInAtomicType.YearMonthDuration))
            {
                t1 = BuiltInAtomicType.Duration;
            }
            if (t2.Equals(BuiltInAtomicType.YearMonthDuration))
            {
                t2 = BuiltInAtomicType.Duration;
            }
        }
        return ReferenceEquals(t1, t2);
    }

    /// <summary>Whether values of two primitive types might be comparable (<c>eq</c>, or <c>lt</c> if <paramref name="ordered"/>).</summary>
    public static bool IsPossiblyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered, bool allow40)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (ReferenceEquals(t1, t2))
        {
            return true; // shortcut
        }
        if (t1.Equals(BuiltInAtomicType.AnyAtomic) || t2.Equals(BuiltInAtomicType.AnyAtomic))
        {
            return true; // meaning we don't actually know at this stage
        }
        if (t1.IsPrimitiveNumeric)
        {
            return t2.IsPrimitiveNumeric;
        }
        if (t1.Equals(BuiltInAtomicType.UntypedAtomic) || t1.Equals(BuiltInAtomicType.AnyUri))
        {
            t1 = BuiltInAtomicType.String;
        }
        if (t2.Equals(BuiltInAtomicType.UntypedAtomic) || t2.Equals(BuiltInAtomicType.AnyUri))
        {
            t2 = BuiltInAtomicType.String;
        }
        if (t1.Equals(BuiltInAtomicType.DayTimeDuration))
        {
            t1 = BuiltInAtomicType.Duration;
        }
        if (t2.Equals(BuiltInAtomicType.DayTimeDuration))
        {
            t2 = BuiltInAtomicType.Duration;
        }
        if (t1.Equals(BuiltInAtomicType.YearMonthDuration))
        {
            t1 = BuiltInAtomicType.Duration;
        }
        if (t2.Equals(BuiltInAtomicType.YearMonthDuration))
        {
            t2 = BuiltInAtomicType.Duration;
        }
        if (allow40)
        {
            if (t1.Equals(BuiltInAtomicType.Base64Binary))
            {
                t1 = BuiltInAtomicType.HexBinary;
            }
            if (t2.Equals(BuiltInAtomicType.Base64Binary))
            {
                t2 = BuiltInAtomicType.HexBinary;
            }
        }
        return ReferenceEquals(t1, t2);
    }

    /// <summary>Whether values of two primitive types can be compared with general comparisons (<c>=</c> and friends).</summary>
    public static bool IsGenerallyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        return t1.Equals(BuiltInAtomicType.AnyAtomic)
               || t2.Equals(BuiltInAtomicType.AnyAtomic)
               || t1.Equals(BuiltInAtomicType.UntypedAtomic)
               || t2.Equals(BuiltInAtomicType.UntypedAtomic)
               || IsGuaranteedComparable(t1, t2, ordered);
    }

    /// <summary>Whether values of two known primitive types can always be compared with general comparisons.</summary>
    public static bool IsGuaranteedGenerallyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        return !(t1.Equals(BuiltInAtomicType.AnyAtomic) || t2.Equals(BuiltInAtomicType.AnyAtomic))
               && IsGenerallyComparable(t1, t2, ordered);
    }

    /// <summary>Whether an item type is <c>node()</c> or a subtype of it: a node test. (Java <c>isNodeType</c>.)</summary>
    /// <param name="type">The item type.</param>
    public static bool IsNodeType(IItemType type) => type is Pattern.NodeTest.INodeTest;

    /// <summary>
    /// The item without its label (XDM 4.0). Saxon-HE's items have no labels, so this is the
    /// item itself, as in the Java. (Java <c>unlabelItem</c>.)
    /// </summary>
    /// <param name="item">The item.</param>
    public static IItem UnlabelItem(IItem item) => item;

    /// <summary>The item type of an item (as specific as is cheap to work out).</summary>
    /// <param name="item">The item, or null (giving <c>item()</c>).</param>
    /// <param name="th">The type hierarchy, or null to use the node's configuration's.</param>
    /// <exception cref="NotSupportedException">The item is a JNode (XPath 4.0, not ported).</exception>
    public static IItemType GetItemType(IItem? item, TypeHierarchy? th)
    {
        if (item is null)
        {
            return AnyItemType.Instance;
        }
        switch (UnlabelItem(item))
        {
            case AtomicValue atomic:
                return atomic.ItemType;
            case INodeInfo node:
                switch (node.NodeKind)
                {
                    case Document:
                        // Whether the document is well-formed, and if so what the element's type is.
                        IItemType? elementType = null;
                        foreach (var n in node.Children())
                        {
                            var kind = n.NodeKind;
                            if (kind == Text)
                            {
                                elementType = null;
                                break;
                            }
                            if (kind == Element)
                            {
                                if (elementType is not null)
                                {
                                    elementType = null;
                                    break;
                                }
                                elementType = GetItemType(n, th);
                            }
                        }
                        return elementType is null
                            ? Sagain.Type.GNode.NodeKindType.Document
                            : new Sagain.Type.GNode.DocumentNodeType((Sagain.Type.GNode.XNodeType)elementType);
                    case Element:
                        {
                            var config = node.Configuration;
                            return new Sagain.Type.GNode.NamedXNodeType(Element,
                                new Pattern.QName.SpecificQNameTest(node.QName, config.NamePool),
                                node.SchemaType ?? Untyped.Instance, true, config);
                        }
                    case Attribute:
                        {
                            var config = node.Configuration;
                            return new Sagain.Type.GNode.NamedXNodeType(Attribute,
                                new Pattern.QName.SpecificQNameTest(node.QName, config.NamePool),
                                node.SchemaType ?? BuiltInAtomicType.UntypedAtomic, true, config);
                        }
                    case Text:
                        return Sagain.Type.GNode.NodeKindType.Text;
                    case Comment:
                        return Sagain.Type.GNode.NodeKindType.Comment;
                    case ProcessingInstruction:
                        return Sagain.Type.GNode.NodeKindType.ProcessingInstruction;
                    case Namespace:
                        return Sagain.Type.GNode.NodeKindType.Namespace;
                    default:
                        throw new ArgumentException("Unknown node kind " + node.NodeKind);
                }
            case IAnyExternalObject external:
                if (th is null)
                {
                    throw new ArgumentException("typeHierarchy is required for an external object");
                }
                return external.GetItemType(th);
            case Ma.Map.MapItem map:
                return th is null ? Ma.Map.MapType.AnyMapType : map.GetItemType(th);
            case Ma.Arrays.ArrayItem array:
                return th is null ? Ma.Arrays.ArrayItemType.AnyArrayType : new Ma.Arrays.ArrayItemType(array.GetMemberType(th));
            case IFunctionItem function:
                return function.FunctionItemType;
            default:
                throw new NotSupportedException("Item type of " + item.Genre + " items isn't ported yet");
        }
    }

    /// <summary>The item type of a sequence: the common supertype of its items' types (Java <c>SequenceTool.getItemType</c>).</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="th">The type hierarchy.</param>
    public static IItemType GetItemType(ISequence sequence, TypeHierarchy th)
    {
        switch (sequence)
        {
            case IItem item:
                return GetItemType(item, th);
            case IntegerRange:
                return BuiltInAtomicType.Integer;
            case IGroundedValue grounded:
                {
                    IItemType? type = null;
                    foreach (var item in grounded.Items())
                    {
                        type = type is null ? GetItemType(item, th) : GetCommonSuperType(type, GetItemType(item, th), th);
                        if (ReferenceEquals(type, AnyItemType.Instance))
                        {
                            break;
                        }
                    }
                    return type ?? ErrorType.Instance;
                }
            default:
                return AnyItemType.Instance;
        }
    }

    /// <summary>The most specific type that is a supertype of both types.</summary>
    /// <param name="t1">One type.</param>
    /// <param name="t2">The other.</param>
    /// <param name="th">The type hierarchy.</param>
    public static IItemType GetCommonSuperType(IItemType t1, IItemType t2, TypeHierarchy th)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (th is null)
        {
            throw new ArgumentNullException(nameof(th));
        }
        if (ReferenceEquals(t1, t2))
        {
            return t1;
        }
        if (t1 is ErrorType)
        {
            return t2;
        }
        if (t2 is ErrorType)
        {
            return t1;
        }
        if (t1 is DotNetExternalObjectType x1 && t2 is DotNetExternalObjectType x2)
        {
            return DotNetExternalObjectType.Of(LeastCommonSuperClass(x1.DotNetType, x2.DotNetType)!);
        }
        var r = th.Relationship(t1, t2);
        return r switch
        {
            Affinity.SameType => t1,
            Affinity.SubsumedBy => t2,
            Affinity.Subsumes => t1,
            _ => t1.UType.Union(t2.UType).ToItemType(),
        };
    }

    /// <summary>
    /// A supertype of both types, worked out without a type hierarchy (so less precise than
    /// <see cref="GetCommonSuperType(IItemType, IItemType, TypeHierarchy)"/>).
    /// </summary>
    /// <param name="t1">One type.</param>
    /// <param name="t2">The other.</param>
    /// <remarks>
    /// In part: where the Java gives <c>map(*)</c> or <c>array(*)</c> for two maps or two arrays,
    /// this gives their primitive type.
    /// </remarks>
    public static IItemType GetCommonSuperType(IItemType t1, IItemType t2)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (ReferenceEquals(t1, t2))
        {
            return t1;
        }
        if (t1 is ErrorType)
        {
            return t2;
        }
        if (t2 is ErrorType)
        {
            return t1;
        }
        if (ReferenceEquals(t1, AnyItemType.Instance) || ReferenceEquals(t2, AnyItemType.Instance))
        {
            return AnyItemType.Instance;
        }
        var p1 = t1.PrimitiveItemType;
        var p2 = t2.PrimitiveItemType;
        // The Java's record types have a null primitive type, so any two of them meet here too.
        if (ReferenceEquals(p1, p2) || (t1 is Ma.Map.RecordType && t2 is Ma.Map.RecordType))
        {
            if (t1.Genre == Genre.Array && t2.Genre == Genre.Array)
            {
                return Ma.Arrays.ArrayItemType.AnyArrayType;
            }
            if (t1.Genre == Genre.Map && t2.Genre == Genre.Map)
            {
                return Ma.Map.MapType.AnyMapType;
            }
            return p1;
        }
        if ((ReferenceEquals(p1, BuiltInAtomicType.Decimal) && ReferenceEquals(p2, BuiltInAtomicType.Integer)) ||
            (ReferenceEquals(p2, BuiltInAtomicType.Decimal) && ReferenceEquals(p1, BuiltInAtomicType.Integer)))
        {
            return BuiltInAtomicType.Decimal;
        }
        if (p1 is BuiltInAtomicType { IsNumericType: true } && p2 is BuiltInAtomicType { IsNumericType: true })
        {
            return NumericType.Instance;
        }
        if (t1.IsAtomicType && t2.IsAtomicType)
        {
            return BuiltInAtomicType.AnyAtomic;
        }
        if (t1 is Pattern.NodeTest.INodeTest && t2 is Pattern.NodeTest.INodeTest)
        {
            return Sagain.Type.GNode.AnyXNodeType.Instance;
        }
        if (t1 is DotNetExternalObjectType x1 && t2 is DotNetExternalObjectType x2)
        {
            return DotNetExternalObjectType.Of(LeastCommonSuperClass(x1.DotNetType, x2.DotNetType)!);
        }
        return AnyItemType.Instance;
    }

    // The most specific class both types derive from (an interface gives object).
    private static System.Type? LeastCommonSuperClass(System.Type? class1, System.Type? class2)
    {
        if (class1 == class2)
        {
            return class1;
        }
        if (class1 is null || class2 is null)
        {
            return null;
        }
        if (!class1.IsArray && class1.IsAssignableFrom(class2))
        {
            return class1;
        }
        if (!class2.IsArray && class2.IsAssignableFrom(class1))
        {
            return class2;
        }
        if (class1.IsInterface || class2.IsInterface)
        {
            return typeof(object);
        }
        return LeastCommonSuperClass(class1.BaseType, class2.BaseType);
    }

    /// <summary>A sequence type that is a supertype of both types.</summary>
    /// <param name="t1">One type.</param>
    /// <param name="t2">The other.</param>
    public static SequenceType GetCommonSuperType(SequenceType t1, SequenceType t2)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        return t1.Equals(t2)
            ? t1
            : SequenceType.MakeSequenceType(GetCommonSuperType(t1.PrimaryType, t2.PrimaryType),
                                            Cardinality.Union(t1.Cardinality, t2.Cardinality));
    }
}
