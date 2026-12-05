// Ported from net/sf/saxon/type/Subsumption.java (schemaTypeRelationship and inverseRelationship) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>
/// How types relate: whether one subsumes another. (Java <c>Subsumption</c>.)
/// </summary>
/// <remarks>
/// Only <see cref="SchemaTypeRelationship"/> and <see cref="InverseRelationship"/> are ported
/// so far; the relationships between item types and sequence types need <c>TypeHierarchy</c>.
/// For two plain types, the Java's <c>schemaTypeRelationship</c> asks the type hierarchy;
/// here it follows the base types, which gives the same answer for the atomic types ported so
/// far (union types come later).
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

    /// <summary>The relationship the other way round: <see cref="Affinity.Subsumes"/> for <see cref="Affinity.SubsumedBy"/> and so on.</summary>
    /// <param name="relation">The relationship.</param>
    public static Affinity InverseRelationship(Affinity relation) => relation switch
    {
        Affinity.Subsumes => Affinity.SubsumedBy,
        Affinity.SubsumedBy => Affinity.Subsumes,
        _ => relation,
    };
}
