// Ported from net/sf/saxon/type/UType.java (Saxon-HE 13.1).
// Copyright (c) 2013-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>
/// A set of primitive types (<see cref="PrimitiveUType"/>), as a bit set: the coarsest way of
/// typing items, used in static type checking. Two UTypes with the same bits are equal.
/// </summary>
/// <remarks>
/// Not yet ported: <c>toItemType()</c>, <c>matches(Item)</c> and <c>getUType(Item)</c>, which
/// need node, function and choice types. The Java compares UTypes with <c>==</c> in a few
/// places, which is object identity there; here <c>==</c> compares the bits.
/// </remarks>
public sealed class UType : IEquatable<UType>
{
    private readonly int _bits;

    /// <summary>The empty UType: no items.</summary>
    public static readonly UType Void = new(0);

    /// <summary>The UType of Document items.</summary>
    public static readonly UType Document = Of(PrimitiveUType.Document);

    /// <summary>The UType of Element items.</summary>
    public static readonly UType Element = Of(PrimitiveUType.Element);

    /// <summary>The UType of Attribute items.</summary>
    public static readonly UType Attribute = Of(PrimitiveUType.Attribute);

    /// <summary>The UType of Text items.</summary>
    public static readonly UType Text = Of(PrimitiveUType.Text);

    /// <summary>The UType of Comment items.</summary>
    public static readonly UType Comment = Of(PrimitiveUType.Comment);

    /// <summary>The UType of Pi items.</summary>
    public static readonly UType Pi = Of(PrimitiveUType.Pi);

    /// <summary>The UType of Namespace items.</summary>
    public static readonly UType Namespace = Of(PrimitiveUType.Namespace);

    /// <summary>The UType of JNode items.</summary>
    public static readonly UType JNode = Of(PrimitiveUType.JNode);

    /// <summary>The UType of Function items.</summary>
    public static readonly UType Function = Of(PrimitiveUType.Function);

    /// <summary>The UType of String items.</summary>
    public static readonly UType String = Of(PrimitiveUType.String);

    /// <summary>The UType of Boolean items.</summary>
    public static readonly UType Boolean = Of(PrimitiveUType.Boolean);

    /// <summary>The UType of Decimal items.</summary>
    public static readonly UType Decimal = Of(PrimitiveUType.Decimal);

    /// <summary>The UType of Float items.</summary>
    public static readonly UType Float = Of(PrimitiveUType.Float);

    /// <summary>The UType of Double items.</summary>
    public static readonly UType Double = Of(PrimitiveUType.Double);

    /// <summary>The UType of Duration items.</summary>
    public static readonly UType Duration = Of(PrimitiveUType.Duration);

    /// <summary>The UType of DateTime items.</summary>
    public static readonly UType DateTime = Of(PrimitiveUType.DateTime);

    /// <summary>The UType of Time items.</summary>
    public static readonly UType Time = Of(PrimitiveUType.Time);

    /// <summary>The UType of Date items.</summary>
    public static readonly UType Date = Of(PrimitiveUType.Date);

    /// <summary>The UType of GYearMonth items.</summary>
    public static readonly UType GYearMonth = Of(PrimitiveUType.GYearMonth);

    /// <summary>The UType of GYear items.</summary>
    public static readonly UType GYear = Of(PrimitiveUType.GYear);

    /// <summary>The UType of GMonthDay items.</summary>
    public static readonly UType GMonthDay = Of(PrimitiveUType.GMonthDay);

    /// <summary>The UType of GDay items.</summary>
    public static readonly UType GDay = Of(PrimitiveUType.GDay);

    /// <summary>The UType of GMonth items.</summary>
    public static readonly UType GMonth = Of(PrimitiveUType.GMonth);

    /// <summary>The UType of HexBinary items.</summary>
    public static readonly UType HexBinary = Of(PrimitiveUType.HexBinary);

    /// <summary>The UType of Base64Binary items.</summary>
    public static readonly UType Base64Binary = Of(PrimitiveUType.Base64Binary);

    /// <summary>The UType of AnyUri items.</summary>
    public static readonly UType AnyUri = Of(PrimitiveUType.AnyUri);

    /// <summary>The UType of QName items.</summary>
    public static readonly UType QName = Of(PrimitiveUType.QName);

    /// <summary>The UType of Notation items.</summary>
    public static readonly UType Notation = Of(PrimitiveUType.Notation);

    /// <summary>The UType of UntypedAtomic items.</summary>
    public static readonly UType UntypedAtomic = Of(PrimitiveUType.UntypedAtomic);

    /// <summary>The UType of Extension items.</summary>
    public static readonly UType Extension = Of(PrimitiveUType.Extension);

    /// <summary>The numeric types: double, float and decimal.</summary>
    public static readonly UType Numeric = Double.Union(Float).Union(Decimal);

    /// <summary>The string-like types: string, anyURI and untypedAtomic.</summary>
    public static readonly UType StringLike = String.Union(AnyUri).Union(UntypedAtomic);

    /// <summary>The binary types.</summary>
    public static readonly UType Binary = HexBinary.Union(Base64Binary);

    /// <summary>The kinds of node that can be children.</summary>
    public static readonly UType ChildNodeKinds = Element.Union(Text).Union(Comment).Union(Pi);

    /// <summary>The kinds of node that can be parents.</summary>
    public static readonly UType ParentNodeKinds = Document.Union(Element);

    /// <summary>Elements and attributes.</summary>
    public static readonly UType ElementOrAttribute = Element.Union(Attribute);

    /// <summary>All XML nodes.</summary>
    public static readonly UType XNode = ChildNodeKinds.Union(Document).Union(Attribute).Union(Namespace);

    /// <summary>All nodes: XML nodes and JNodes.</summary>
    public static readonly UType GNode = XNode.Union(JNode);

    /// <summary>All atomic values.</summary>
    public static readonly UType AnyAtomic = String
        .Union(Boolean)
        .Union(Decimal)
        .Union(Float)
        .Union(Double)
        .Union(Duration)
        .Union(DateTime)
        .Union(Time)
        .Union(Date)
        .Union(GYearMonth)
        .Union(GYear)
        .Union(GMonth)
        .Union(GMonthDay)
        .Union(GDay)
        .Union(HexBinary)
        .Union(Base64Binary)
        .Union(AnyUri)
        .Union(QName)
        .Union(Notation)
        .Union(UntypedAtomic);

    /// <summary>All items.</summary>
    public static readonly UType Any = XNode.Union(JNode).Union(AnyAtomic).Union(Function).Union(Extension);

    /// <summary>The kinds of node that are leaves: text, comment, processing instruction, namespace and attribute.</summary>
    public static readonly UType Leaf = Text.Union(Comment).Union(Pi).Union(Namespace).Union(Attribute);

    private static UType Of(PrimitiveUType prim) => new(1 << prim.GetBit());

    /// <summary>A UType from its bits.</summary>
    public UType(int bits)
    {
        _bits = bits;
    }

    /// <summary>The hash code: the bits.</summary>
    public override int GetHashCode() => _bits;

    /// <summary>Whether two UTypes have the same bits.</summary>
    public override bool Equals(object? obj) => Equals(obj as UType);

    /// <summary>Whether two UTypes have the same bits.</summary>
    public bool Equals(UType? other) => other is not null && _bits == other._bits;

    /// <summary>Whether two UTypes have the same bits.</summary>
    public static bool operator ==(UType? left, UType? right) => left is null ? right is null : left.Equals(right);

    /// <summary>Whether two UTypes have different bits.</summary>
    public static bool operator !=(UType? left, UType? right) => !(left == right);

    /// <summary>The union of two UTypes.</summary>
    public UType Union(UType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new UType(_bits | other._bits);
    }

    /// <summary>The intersection of two UTypes.</summary>
    public UType Intersection(UType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new UType(_bits & other._bits);
    }

    /// <summary>The types in this UType that aren't in the other.</summary>
    public UType Except(UType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new UType(_bits & ~other._bits);
    }

    /// <summary>
    /// The UType of an item: its node kind for an XML node, its type for an atomic value,
    /// <see cref="Extension"/> for an external object, otherwise <see cref="Void"/>. (Function
    /// items and JNodes, which would give <see cref="Function"/> and <see cref="JNode"/>,
    /// aren't ported yet.)
    /// </summary>
    /// <param name="item">The item.</param>
    public static UType GetUType(IItem item) => item switch
    {
        null => throw new ArgumentNullException(nameof(item)),
        INodeInfo node => FromTypeCode(node.NodeKind),
        AtomicValue value => value.UType,
        _ when item.Genre == Genre.External => Extension,
        _ => Void,
    };

    /// <summary>The UType of a sequence: the union of its items' UTypes.</summary>
    /// <param name="sequence">The sequence.</param>
    public static UType GetUType(IGroundedValue sequence)
    {
        var iter = (sequence ?? throw new ArgumentNullException(nameof(sequence))).Iterate();
        var u = Void;
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            u = u.Union(GetUType(item));
        }
        return u;
    }

    /// <summary>
    /// The UType of a type code: a node kind (<see cref="SaxonType.Element"/> and so on), or
    /// the fingerprint of a built-in atomic type.
    /// </summary>
    /// <exception cref="ArgumentException">The code isn't one of those.</exception>
    public static UType FromTypeCode(int code) => code switch
    {
        SaxonType.XNode => XNode,
        SaxonType.Element => Element,
        SaxonType.Attribute => Attribute,
        SaxonType.Text or SaxonType.WhitespaceText => Text,
        SaxonType.Document => Document,
        SaxonType.Comment => Comment,
        SaxonType.ProcessingInstruction => Pi,
        SaxonType.Namespace => Namespace,
        SaxonType.GNode => GNode,
        SaxonType.JNode => JNode,
        SaxonType.Function => Function,
        SaxonType.Item => Any,
        StandardNames.XsAnyAtomicType => AnyAtomic,
        StandardNames.XsNumeric => Numeric,
        StandardNames.XsString => String,
        StandardNames.XsBoolean => Boolean,
        StandardNames.XsDuration => Duration,
        StandardNames.XsDateTime => DateTime,
        StandardNames.XsDate => Date,
        StandardNames.XsTime => Time,
        StandardNames.XsGYearMonth => GYearMonth,
        StandardNames.XsGMonth => GMonth,
        StandardNames.XsGMonthDay => GMonthDay,
        StandardNames.XsGYear => GYear,
        StandardNames.XsGDay => GDay,
        StandardNames.XsHexBinary => HexBinary,
        StandardNames.XsBase64Binary => Base64Binary,
        StandardNames.XsAnyUri => AnyUri,
        StandardNames.XsQName => QName,
        StandardNames.XsNotation => Notation,
        StandardNames.XsUntypedAtomic => UntypedAtomic,
        StandardNames.XsDecimal => Decimal,
        StandardNames.XsFloat => Float,
        StandardNames.XsDouble => Double,
        StandardNames.XsInteger => Decimal,
        StandardNames.XsNonPositiveInteger or StandardNames.XsNegativeInteger or StandardNames.XsLong
            or StandardNames.XsInt or StandardNames.XsShort or StandardNames.XsByte
            or StandardNames.XsNonNegativeInteger or StandardNames.XsPositiveInteger
            or StandardNames.XsUnsignedLong or StandardNames.XsUnsignedInt
            or StandardNames.XsUnsignedShort or StandardNames.XsUnsignedByte => Decimal,
        StandardNames.XsYearMonthDuration or StandardNames.XsDayTimeDuration => Duration,
        StandardNames.XsDateTimeStamp => DateTime,
        StandardNames.XsNormalizedString or StandardNames.XsToken or StandardNames.XsLanguage
            or StandardNames.XsName or StandardNames.XsNmtoken or StandardNames.XsNCName
            or StandardNames.XsId or StandardNames.XsIdref or StandardNames.XsEntity => String,
        _ => throw new ArgumentException(code.ToString(System.Globalization.CultureInfo.InvariantCulture)),
    };

    /// <summary>The primitive types in this UType, in order of their bits.</summary>
    /// <remarks>The Java returns a <c>HashSet</c>, whose order depends on object hash codes.</remarks>
    public ISet<PrimitiveUType> Decompose()
    {
        var result = new SortedSet<PrimitiveUType>();
        foreach (var p in (PrimitiveUType[])Enum.GetValues(typeof(PrimitiveUType)))
        {
            if ((_bits & (1 << p.GetBit())) != 0)
            {
                result.Add(p);
            }
        }
        return result;
    }

    /// <summary>The item type for one primitive type (Java <c>toItemType(PrimitiveUType)</c>).</summary>
    /// <param name="prim">The primitive type.</param>
    /// <remarks>
    /// <see cref="PrimitiveUType.Extension"/> gives <see cref="AnyItemType"/>, as in the Java.
    /// </remarks>
    public static IItemType ToItemType(PrimitiveUType prim) => prim switch
    {
        PrimitiveUType.Document => Saxon.Type.GNode.NodeKindType.Document,
        PrimitiveUType.Element => Saxon.Type.GNode.NodeKindType.Element,
        PrimitiveUType.Attribute => Saxon.Type.GNode.NodeKindType.Attribute,
        PrimitiveUType.Text => Saxon.Type.GNode.NodeKindType.Text,
        PrimitiveUType.Comment => Saxon.Type.GNode.NodeKindType.Comment,
        PrimitiveUType.Pi => Saxon.Type.GNode.NodeKindType.ProcessingInstruction,
        PrimitiveUType.Namespace => Saxon.Type.GNode.NodeKindType.Namespace,
        PrimitiveUType.JNode => Saxon.Ma.JNode.AnyJNodeType.Instance,
        PrimitiveUType.Function => AnyFunctionType.Instance,
        PrimitiveUType.String => BuiltInAtomicType.String,
        PrimitiveUType.Boolean => BuiltInAtomicType.Boolean,
        PrimitiveUType.Decimal => BuiltInAtomicType.Decimal,
        PrimitiveUType.Float => BuiltInAtomicType.Float,
        PrimitiveUType.Double => BuiltInAtomicType.Double,
        PrimitiveUType.Duration => BuiltInAtomicType.Duration,
        PrimitiveUType.DateTime => BuiltInAtomicType.DateTime,
        PrimitiveUType.Time => BuiltInAtomicType.Time,
        PrimitiveUType.Date => BuiltInAtomicType.Date,
        PrimitiveUType.GYearMonth => BuiltInAtomicType.GYearMonth,
        PrimitiveUType.GYear => BuiltInAtomicType.GYear,
        PrimitiveUType.GMonthDay => BuiltInAtomicType.GMonthDay,
        PrimitiveUType.GDay => BuiltInAtomicType.GDay,
        PrimitiveUType.GMonth => BuiltInAtomicType.GMonth,
        PrimitiveUType.HexBinary => BuiltInAtomicType.HexBinary,
        PrimitiveUType.Base64Binary => BuiltInAtomicType.Base64Binary,
        PrimitiveUType.AnyUri => BuiltInAtomicType.AnyUri,
        PrimitiveUType.QName => BuiltInAtomicType.QName,
        PrimitiveUType.Notation => BuiltInAtomicType.Notation,
        PrimitiveUType.UntypedAtomic => BuiltInAtomicType.UntypedAtomic,
        _ => AnyItemType.Instance,
    };

    /// <summary>The most specific item type that this UType allows.</summary>
    /// <remarks>
    /// In part: Java's <c>NumericType</c> isn't ported yet, so the numeric UType gives a
    /// <see cref="ChoiceItemType"/> of the three numeric types, like other unions.
    /// </remarks>
    public IItemType ToItemType()
    {
        var p = Decompose();
        if (p.Count == 0)
        {
            return ErrorType.Instance;
        }
        if (p.Count == 1)
        {
            return ToItemType(p.First());
        }
        if (Equals(XNode))
        {
            return Saxon.Type.GNode.AnyXNodeType.Instance;
        }
        if (Equals(GNode))
        {
            return Saxon.Type.GNode.AnyGNodeType.Instance;
        }
        if (Equals(Numeric))
        {
            return NumericType.Instance;
        }
        return ChoiceItemType.Of(this);
    }

    /// <summary>The UType as Saxon shows it: "U{}" if empty, otherwise its types separated by "|".</summary>
    public override string ToString()
    {
        var components = Decompose();
        if (components.Count == 0)
        {
            return "U{}";
        }
        var sb = new StringBuilder(256);
        var started = false;
        foreach (var p in components)
        {
            if (started)
            {
                sb.Append('|');
            }
            started = true;
            sb.Append(p.ToDisplayString());
        }
        return sb.ToString();
    }

    /// <summary>The UType with "a" or "an" in front, and " node" after.</summary>
    public string ToStringWithIndefiniteArticle() => Err.IndefiniteArticleFor(ToString(), false) + " " + this + " node";

    /// <summary>Whether the two UTypes have a type in common.</summary>
    public bool Overlaps(UType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return (_bits & other._bits) != 0;
    }

    /// <summary>Whether an item is of one of the primitive types in this set.</summary>
    /// <param name="item">The item.</param>
    public bool Matches(IItem item) => Subsumes(GetUType(item));

    /// <summary>Whether this UType includes every type in the other.</summary>
    public bool Subsumes(UType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return (_bits & other._bits) == other._bits;
    }

    /// <summary>Whether values of two UTypes might be comparable.</summary>
    public static bool IsPossiblyComparable(UType t1, UType t2, bool ordered)
    {
        if (t1 == t2)
        {
            return true; // short cut
        }
        if (t1 == AnyAtomic || t2 == AnyAtomic)
        {
            return true; // meaning we don't actually know at this stage
        }
        if (t1 == UntypedAtomic || t1 == AnyUri)
        {
            t1 = String;
        }
        if (t2 == UntypedAtomic || t2 == AnyUri)
        {
            t2 = String;
        }
        if (Numeric.Subsumes(t1))
        {
            t1 = Numeric;
        }
        if (Numeric.Subsumes(t2))
        {
            t2 = Numeric;
        }
        return t1 == t2;
    }

    /// <summary>Whether values of two UTypes are always comparable.</summary>
    public static bool IsGuaranteedComparable(UType t1, UType t2)
    {
        if (t1 == t2)
        {
            return true; // short cut
        }
        if (t1 == UntypedAtomic || t1 == AnyUri)
        {
            t1 = String;
        }
        if (t2 == UntypedAtomic || t2 == AnyUri)
        {
            t2 = String;
        }
        if (Numeric.Subsumes(t1))
        {
            t1 = Numeric;
        }
        if (Numeric.Subsumes(t2))
        {
            t2 = Numeric;
        }
        return t1.Equals(t2);
    }

    /// <summary>Whether values of two UTypes are comparable with general comparisons (<c>=</c> and friends).</summary>
    public static bool IsGenerallyComparable(UType t1, UType t2) =>
        t1 == UntypedAtomic || t2 == UntypedAtomic || IsGuaranteedComparable(t1, t2);
}
