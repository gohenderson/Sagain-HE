// Ported from net/sf/saxon/type/Subsumption.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Type;

/// <summary>
/// How types relate: whether one subsumes another. (Java <c>Subsumption</c>.)
/// </summary>
/// <remarks>
/// Ported so far: the relationships of schema types, of sequence types, and of item types
/// whose genre is any item, atomic (including union types), XNode, JNode, function, map (and
/// record) or array. Not yet: external objects and enumeration types (which come with the
/// packages that have them), and <c>schema-element()</c>/<c>schema-attribute()</c> tests
/// (schema-aware, so not in HE).
/// </remarks>
public static class Subsumption
{
    /// <summary>
    /// How schema type <paramref name="s1"/> relates to <paramref name="s2"/> by derivation:
    /// <see cref="Affinity.SubsumedBy"/> if <paramref name="s1"/> derives from
    /// <paramref name="s2"/>, and so on.
    /// </summary>
    /// <param name="s1">One type.</param>
    /// <param name="s2">The other.</param>
    public static Affinity SchemaTypeRelationship(ISchemaType s1, ISchemaType s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        if (s1.IsSameType(s2))
        {
            return Affinity.SameType;
        }
        if (s1 is AnyType)
        {
            return Affinity.Subsumes;
        }
        if (s2 is AnyType)
        {
            return Affinity.SubsumedBy;
        }
        if (s1 is Untyped && (ReferenceEquals(s2, BuiltInAtomicType.AnyAtomic) || ReferenceEquals(s2, BuiltInAtomicType.UntypedAtomic)))
        {
            return Affinity.Overlaps;
        }
        if (s2 is Untyped && (ReferenceEquals(s1, BuiltInAtomicType.AnyAtomic) || ReferenceEquals(s1, BuiltInAtomicType.UntypedAtomic)))
        {
            return Affinity.Overlaps;
        }
        if (s1 is IPlainType { IsPlainType: true } && s2 is IPlainType { IsPlainType: true })
        {
            // As in the Java (its bug 4007 note): the item type relationship, which for unions
            // isn't quite derivation, but is type-safe.
            return ComputeRelationship((IItemType)s1, (IItemType)s2);
        }
        for (var t1 = s1.BaseType; t1 is not null; t1 = t1.BaseType)
        {
            if (t1.IsSameType(s2))
            {
                return Affinity.SubsumedBy;
            }
        }
        for (var t2 = s2.BaseType; t2 is not null; t2 = t2.BaseType)
        {
            if (t2.IsSameType(s1))
            {
                return Affinity.Subsumes;
            }
        }
        return Affinity.Disjoint;
    }

    /// <summary>How item type <paramref name="t1"/> relates to <paramref name="t2"/> (uncached; see <see cref="TypeHierarchy.Relationship"/>).</summary>
    /// <param name="t1">One type.</param>
    /// <param name="t2">The other.</param>
    public static Affinity ComputeRelationship(IItemType t1, IItemType t2)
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
            return Affinity.SameType;
        }
        if (t1 is ChoiceItemType || t2 is ChoiceItemType)
        {
            var c1 = ChoiceItemType.AsChoice(t1.NormalizeItemType()).Expand();
            var c2 = ChoiceItemType.AsChoice(t2.NormalizeItemType()).Expand();
            return ChoiceItemRelationship(c1, c2);
        }
        if (ReferenceEquals(t2, ErrorType.Instance))
        {
            return Affinity.Subsumes;
        }
        return t1.Genre switch
        {
            Genre.Any => RelationshipFromAny(t1, t2),
            Genre.XNode => RelationshipFromXNode((GNode.XNodeType)t1, t2),
            Genre.Atomic => RelationshipFromAtomic((IPlainType)t1, t2),
            Genre.Map => RelationshipFromMap((IFunctionItemType)t1, t2),
            Genre.Array => RelationshipFromArray((Ma.Arrays.ArrayItemType)t1, t2),
            Genre.JNode => RelationshipFromJNode((Ma.JNode.JNodeType)t1, t2),
            Genre.Function => RelationshipFromFunction((IFunctionItemType)t1, t2),
            Genre.External => RelationshipFromExternal((AnyExternalObjectType)t1, t2),
            _ => throw new NotSupportedException("Type relationships for " + t1.Genre + " types are not ported yet"),
        };
    }

    private static Affinity RelationshipFromMap(IFunctionItemType f1, IItemType t2)
    {
        if (ReferenceEquals(t2, AnyItemType.Instance) || ReferenceEquals(t2, Ma.Map.MapType.AnyMapType) ||
            ReferenceEquals(t2, AnyFunctionType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (ReferenceEquals(t2, Ma.Map.MapType.EmptyMapType))
        {
            return Affinity.Subsumes;
        }
        if (f1 is Ma.Map.MapType m1 && t2 is Ma.Map.MapType m2)
        {
            var keyRel = ComputeRelationship(m1.KeyType, m2.KeyType);
            var valueRel = SequenceTypeRelationship(m1.ValueType, m2.ValueType);
            var rel = CombineRelationships(keyRel, valueRel);
            if (rel is Affinity.SameType or Affinity.Subsumes or Affinity.SubsumedBy)
            {
                return rel;
            }
            // For other relationships, it's more complex because of the need to compare as function type,
            // so just fall through
        }
        if (t2 is IFunctionItemType f2)
        {
            return f1.Relationship(f2);
        }
        return Affinity.Disjoint;
    }

    private static Affinity RelationshipFromArray(Ma.Arrays.ArrayItemType a1, IItemType t2)
    {
        if (ReferenceEquals(t2, AnyItemType.Instance) || ReferenceEquals(t2, Ma.Arrays.ArrayItemType.AnyArrayType) ||
            ReferenceEquals(t2, AnyFunctionType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (t2 is Ma.Arrays.ArrayItemType a2)
        {
            // Array types are never disjoint, because the empty array is an instance of every
            // array type (as ArrayItemType.Relationship says, after Saxon bug 3720). The Java
            // returns the member types' relationship as it is (SAXON-BUGS.md, bug 34).
            var rel = SequenceTypeRelationship(a1.MemberType, a2.MemberType);
            return rel == Affinity.Disjoint ? Affinity.Overlaps : rel;
        }
        if (t2 is IFunctionItemType f2)
        {
            return a1.Relationship(f2);
        }
        return Affinity.Disjoint;
    }

    private static Affinity RelationshipFromJNode(Ma.JNode.JNodeType j1, IItemType t2)
    {
        if (ReferenceEquals(t2, AnyItemType.Instance) || ReferenceEquals(t2, GNode.AnyGNodeType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (t2 is Ma.JNode.JNodeType j2)
        {
            return SequenceTypeRelationship(j1.ValueType, j2.ValueType);
        }
        return Affinity.Disjoint;
    }

    private static Affinity RelationshipFromFunction(IFunctionItemType f1, IItemType t2)
    {
        if (ReferenceEquals(t2, AnyFunctionType.Instance) || ReferenceEquals(t2, AnyItemType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (t2 is IFunctionItemType { IsArrayType: true } or IFunctionItemType { IsMapType: true })
        {
            return InverseRelationship(ComputeRelationship(t2, f1));
        }
        if (t2 is IFunctionItemType f2)
        {
            var signatureRelationship = f1.Relationship(f2);
            // The Java combines this with the relationship of the types' annotation assertions,
            // which XPath hasn't got (the same type).
            return signatureRelationship == Affinity.Disjoint
                ? Affinity.Disjoint
                : CombineRelationships(signatureRelationship, Affinity.SameType);
        }
        return Affinity.Disjoint;
    }

    private static Affinity RelationshipFromAny(IItemType t1, IItemType t2)
    {
        if (ReferenceEquals(t1, AnyItemType.Instance))
        {
            return Affinity.Subsumes;
        }
        if (t1 is GNode.AnyGNodeType)
        {
            return t2 is GNode.GNodeType ? Affinity.Subsumes : Affinity.Disjoint;
        }
        if (ReferenceEquals(t1, ErrorType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        throw new ArgumentException("Unsupported item type: " + t1);
    }

    private static Affinity RelationshipFromAtomic(IPlainType p1, IItemType t2)
    {
        if (p1 is IAtomicType a1)
        {
            if (ReferenceEquals(t2, BuiltInAtomicType.AnyAtomic) || ReferenceEquals(t2, AnyItemType.Instance))
            {
                return Affinity.SubsumedBy;
            }
            if (ReferenceEquals(a1, BuiltInAtomicType.AnyAtomic))
            {
                return t2 is IAtomicType ? Affinity.Subsumes : Affinity.Disjoint;
            }
            if (t2 is IAtomicType a2)
            {
                if (a1.Fingerprint == a2.Fingerprint)
                {
                    return Affinity.SameType;
                }
                // For built-in types the alphacode captures the hierarchy: AD = decimal,
                // ADI = integer, ADIL = long.
                if (a1 is BuiltInAtomicType && a2 is BuiltInAtomicType)
                {
                    var alpha1 = a1.BasicAlphaCode;
                    var alpha2 = a2.BasicAlphaCode;
                    if (alpha1.StartsWith(alpha2, StringComparison.Ordinal))
                    {
                        return Affinity.SubsumedBy;
                    }
                    if (alpha2.StartsWith(alpha1, StringComparison.Ordinal))
                    {
                        return Affinity.Subsumes;
                    }
                    return Affinity.Disjoint;
                }
                if (DerivesFrom(a2, a1))
                {
                    return Affinity.Subsumes;
                }
                if (DerivesFrom(a1, a2))
                {
                    return Affinity.SubsumedBy;
                }
                return Affinity.Disjoint;
            }
            if (t2.IsPlainType)
            {
                // relationship(atomic, union)
                return InverseRelationship(ComputeRelationship(t2, p1));
            }
        }
        else
        {
            if (t2 is IPlainType p2 && t2.IsPlainType)
            {
                // relationship(union, atomic) or relationship(union, union)
                var s1 = new HashSet<IPlainType>(p1.PlainMemberTypes);
                var s2 = new HashSet<IPlainType>(p2.PlainMemberTypes);
                if (!UnionOverlaps(s1, s2))
                {
                    return Affinity.Disjoint;
                }
                var gt = s1.IsSupersetOf(s2);
                var lt = s2.IsSupersetOf(s1);
                if (gt && lt)
                {
                    return Affinity.SameType;
                }
                if (gt)
                {
                    return Affinity.Subsumes;
                }
                if (lt)
                {
                    return Affinity.SubsumedBy;
                }
                if (UnionSubsumes(s1, s2))
                {
                    return Affinity.Subsumes;
                }
                if (UnionSubsumes(s2, s1))
                {
                    return Affinity.SubsumedBy;
                }
                return Affinity.Overlaps;
            }
            return InverseRelationship(ComputeRelationship(t2, p1));
        }
        return Affinity.Disjoint;
    }

    // Whether one union subsumes another: every member of the second is subsumed by some member
    // of the first (discounting a member subsumed only by several members together).
    private static bool UnionSubsumes(HashSet<IPlainType> s1, HashSet<IPlainType> s2)
    {
        foreach (var t2 in s2)
        {
            var t2IsSubsumed = false;
            foreach (var t1 in s1)
            {
                var rel = ComputeRelationship(t1, t2);
                if (rel is Affinity.Subsumes or Affinity.SameType)
                {
                    t2IsSubsumed = true;
                    break;
                }
            }
            if (!t2IsSubsumed)
            {
                return false;
            }
        }
        return true;
    }

    // Whether some member of one union has instances in common with some member of another.
    private static bool UnionOverlaps(HashSet<IPlainType> s1, HashSet<IPlainType> s2)
    {
        foreach (var t2 in s2)
        {
            foreach (var t1 in s1)
            {
                if (ComputeRelationship(t1, t2) != Affinity.Disjoint)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static Affinity RelationshipFromXNode(GNode.XNodeType n1, IItemType t2)
    {
        var t1 = n1.NormalizeItemType();
        if (t1 is ChoiceItemType)
        {
            return ComputeRelationship(t1, t2);
        }
        if (ReferenceEquals(t2, GNode.AnyXNodeType.Instance) || t2 is GNode.AnyGNodeType || ReferenceEquals(t2, AnyItemType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (t2 is GNode.XNodeType n2)
        {
            // First the node kinds allowed.
            Affinity nodeKindRelationship;
            var m1 = n1.UType;
            var m2 = n2.UType;
            if (!m1.Overlaps(m2))
            {
                return Affinity.Disjoint;
            }
            if (m1.Equals(m2))
            {
                nodeKindRelationship = Affinity.SameType;
            }
            else if (m2.Subsumes(m1))
            {
                nodeKindRelationship = Affinity.SubsumedBy;
            }
            else if (m1.Subsumes(m2))
            {
                nodeKindRelationship = Affinity.Subsumes;
            }
            else
            {
                return Affinity.Overlaps;
            }

            // Then the node names allowed (Saxon bug 3713).
            var nodeNameRelationship = NameTestRelationship(n1.AllowedNodeNames, n2.AllowedNodeNames);
            if (nodeNameRelationship is Affinity.Disjoint or Affinity.Overlaps)
            {
                return nodeNameRelationship;
            }

            // Then the content types allowed.
            var contentRelationship = ComputeContentRelationship(n1, n2);

            if (nodeKindRelationship == Affinity.SameType &&
                nodeNameRelationship == Affinity.SameType &&
                contentRelationship == Affinity.SameType)
            {
                return Affinity.SameType;
            }
            if (nodeKindRelationship is Affinity.SameType or Affinity.Subsumes &&
                nodeNameRelationship is Affinity.SameType or Affinity.Subsumes &&
                contentRelationship is Affinity.SameType or Affinity.Subsumes)
            {
                return Affinity.Subsumes;
            }
            if (nodeKindRelationship is Affinity.SameType or Affinity.SubsumedBy &&
                nodeNameRelationship is Affinity.SameType or Affinity.SubsumedBy &&
                contentRelationship is Affinity.SameType or Affinity.SubsumedBy)
            {
                return Affinity.SubsumedBy;
            }
            return contentRelationship == Affinity.Disjoint ? Affinity.Disjoint : Affinity.Overlaps;
        }
        return Affinity.Disjoint;
    }

    /// <summary>
    /// How two choice types relate (Saxon issue 1395): <see cref="Affinity.SameType"/> if every
    /// member of each is the same as or subsumed by a member of the other, and so on.
    /// </summary>
    /// <param name="c1">One choice, expanded.</param>
    /// <param name="c2">The other, expanded.</param>
    public static Affinity ChoiceItemRelationship(ChoiceItemType c1, ChoiceItemType c2)
    {
        if (c1 is null)
        {
            throw new ArgumentNullException(nameof(c1));
        }
        if (c2 is null)
        {
            throw new ArgumentNullException(nameof(c2));
        }
        var m1 = c1.MemberTypes;
        var m2 = c2.MemberTypes;
        var affinities = new Affinity[m1.Count, m2.Count];
        var allDisjoint = true;
        for (var i = 0; i < m1.Count; i++)
        {
            for (var j = 0; j < m2.Count; j++)
            {
                affinities[i, j] = ComputeRelationship(m1[i], m2[j]);
                if (affinities[i, j] != Affinity.Disjoint)
                {
                    allDisjoint = false;
                }
            }
        }
        if (allDisjoint)
        {
            return Affinity.Disjoint;
        }

        // Every member on the left is the same as or subsumed by a member on the right.
        var allSup = true;
        for (var i = 0; i < m1.Count && allSup; i++)
        {
            var found = false;
            for (var j = 0; j < m2.Count; j++)
            {
                if (affinities[i, j] is Affinity.SameType or Affinity.SubsumedBy)
                {
                    found = true;
                    break;
                }
            }
            allSup = found;
        }

        // Every member on the right is the same as or subsumed by a member on the left.
        var allSub = true;
        for (var j = 0; j < m2.Count && allSub; j++)
        {
            var found = false;
            for (var i = 0; i < m1.Count; i++)
            {
                if (affinities[i, j] is Affinity.SameType or Affinity.Subsumes)
                {
                    found = true;
                    break;
                }
            }
            allSub = found;
        }

        if (allSub && allSup)
        {
            return Affinity.SameType;
        }
        if (allSub)
        {
            return Affinity.Subsumes;
        }
        return allSup ? Affinity.SubsumedBy : Affinity.Overlaps;
    }

    /// <summary>Whether atomic type <paramref name="t1"/> is or derives from <paramref name="t2"/>.</summary>
    /// <param name="t1">The supposed subtype.</param>
    /// <param name="t2">The supposed supertype.</param>
    public static bool DerivesFrom(IAtomicType t1, IAtomicType t2)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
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

    private static Affinity NameTestRelationship(Pattern.QName.IQNameTest? t1, Pattern.QName.IQNameTest? t2) =>
        t1 is null || t2 is null ? Affinity.SameType : t1.Relationship(t2);

    /// <summary>Combines two relationships, such as those of node kinds and of names.</summary>
    /// <param name="rel1">The first relationship.</param>
    /// <param name="rel2">The second relationship.</param>
    public static Affinity CombineRelationships(Affinity rel1, Affinity rel2)
    {
        if (rel1 == Affinity.SameType && rel2 == Affinity.SameType)
        {
            return Affinity.SameType;
        }
        if (rel1 is Affinity.SameType or Affinity.Subsumes && rel2 is Affinity.SameType or Affinity.Subsumes)
        {
            return Affinity.Subsumes;
        }
        if (rel1 is Affinity.SameType or Affinity.SubsumedBy && rel2 is Affinity.SameType or Affinity.SubsumedBy)
        {
            return Affinity.SubsumedBy;
        }
        return rel1 == Affinity.Disjoint || rel2 == Affinity.Disjoint ? Affinity.Disjoint : Affinity.Overlaps;
    }

    /// <summary>
    /// How the content types two node types allow relate, as for <c>attribute(*, xs:integer)</c>
    /// and <c>attribute(*, xs:string)</c>, taking nillability into account.
    /// </summary>
    /// <param name="t1">The first type.</param>
    /// <param name="t2">The second type.</param>
    public static Affinity ComputeContentRelationship(GNode.XNodeType t1, GNode.XNodeType t2)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        Affinity contentRelationship;
        if (t1 is GNode.DocumentNodeType d1)
        {
            contentRelationship = t2 is GNode.DocumentNodeType d2
                ? ComputeRelationship(d1.ElementTest, d2.ElementTest)
                : Affinity.SubsumedBy;
        }
        else if (t2 is GNode.DocumentNodeType)
        {
            contentRelationship = Affinity.Subsumes;
        }
        else
        {
            contentRelationship = SchemaTypeRelationship(t1.ContentType, t2.ContentType);
        }

        // Nillability matters even without a schema: element(e) and element(e, xs:anyType)
        // differ (XSLT 3.0 test higher-order-functions-034).
        var nillable1 = t1.IsNillable;
        var nillable2 = t2.IsNillable;
        if (nillable1 != nillable2)
        {
            switch (contentRelationship)
            {
                case Affinity.Subsumes:
                    if (nillable2)
                    {
                        contentRelationship = Affinity.Overlaps;
                    }
                    break;
                case Affinity.SubsumedBy:
                    if (nillable1)
                    {
                        contentRelationship = Affinity.Overlaps;
                    }
                    break;
                case Affinity.SameType:
                    contentRelationship = nillable1 ? Affinity.Subsumes : Affinity.SubsumedBy;
                    break;
            }
        }
        return contentRelationship;
    }

    /// <summary>How sequence type <paramref name="s1"/> relates to <paramref name="s2"/>.</summary>
    /// <param name="s1">One sequence type.</param>
    /// <param name="s2">The other.</param>
    public static Affinity SequenceTypeRelationship(Value.SequenceType s1, Value.SequenceType s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        var c1 = s1.Cardinality;
        var c2 = s2.Cardinality;
        Affinity cardRel;
        if (c1 == c2)
        {
            cardRel = Affinity.SameType;
        }
        else if (Value.Cardinality.Subsumes(c1, c2))
        {
            cardRel = Affinity.Subsumes;
        }
        else if (Value.Cardinality.Subsumes(c2, c1))
        {
            cardRel = Affinity.SubsumedBy;
        }
        else if (c1 == Expr.StaticProperty.Empty && !Value.Cardinality.AllowsZero(c2))
        {
            return Affinity.Disjoint;
        }
        else if (c2 == Expr.StaticProperty.Empty && !Value.Cardinality.AllowsZero(c1))
        {
            return Affinity.Disjoint;
        }
        else
        {
            cardRel = Affinity.Overlaps;
        }
        var e1 = IsEmptySequenceType(s1);
        var e2 = IsEmptySequenceType(s2);
        if (e1 || e2)
        {
            return e1 && e2 ? Affinity.SameType : cardRel;
        }
        var itemRel = ComputeRelationship(s1.PrimaryType, s2.PrimaryType);
        if (itemRel == Affinity.Disjoint)
        {
            return Affinity.Disjoint;
        }
        if (cardRel == Affinity.SameType || cardRel == itemRel)
        {
            return itemRel;
        }
        return itemRel == Affinity.SameType ? cardRel : Affinity.Overlaps;
    }

    private static bool IsEmptySequenceType(Value.SequenceType s) =>
        ReferenceEquals(s, Value.SequenceType.EmptySequence)
        || (ReferenceEquals(s.PrimaryType, ErrorType.Instance) && Value.Cardinality.AllowsZero(s.Cardinality));

    // Bug 107: the Java casts the first type to ExternalObjectType, so the type of all external
    // objects (an AnyExternalObjectType but not an ExternalObjectType) fails with a
    // ClassCastException there; the port takes any external object type, and the Java's last
    // case answers for it.
    private static Affinity RelationshipFromExternal(AnyExternalObjectType e1, IItemType t2)
    {
        if (t2 is not AnyExternalObjectType)
        {
            return Affinity.Disjoint;
        }
        if (e1 is DotNetExternalObjectType j1)
        {
            if (ReferenceEquals(t2, AnyExternalObjectType.Instance))
            {
                return Affinity.SubsumedBy;
            }
            else if (t2 is DotNetExternalObjectType j2)
            {
                return j1.GetRelationship(j2);
            }
            else
            {
                return Affinity.Disjoint;
            }
        }
        if (t2 is DotNetExternalObjectType)
        {
            return Affinity.Subsumes;
        }
        else
        {
            return Affinity.Disjoint;
        }
    }

    /// <summary>The relationship the other way round: <see cref="Affinity.Subsumes"/> for <see cref="Affinity.SubsumedBy"/> and so on.</summary>
    /// <param name="relation">The relationship.</param>
    public static Affinity InverseRelationship(Affinity relation) => relation switch
    {
        Affinity.Subsumes => Affinity.SubsumedBy,
        Affinity.SubsumedBy => Affinity.Subsumes,
        _ => relation,
    };
}
