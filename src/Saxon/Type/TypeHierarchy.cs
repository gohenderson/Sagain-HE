// Ported from net/sf/saxon/type/TypeHierarchy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections.Concurrent;

namespace Saxon.Type;

/// <summary>
/// Answers how item types relate (whether one is a subtype of another), and caches the
/// answers. There is one for each <see cref="Configuration"/>.
/// </summary>
/// <remarks>
/// Not yet ported: <c>normalizeItemType</c>, which splits <c>element(a|b)</c> into a choice
/// type (<c>ChoiceItemType</c> comes with the function and map types).
/// </remarks>
public class TypeHierarchy
{
    private readonly ConcurrentDictionary<(IItemType, IItemType), Affinity> map = new();

    /// <summary>A type hierarchy for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public TypeHierarchy(Configuration config)
    {
        Configuration = config;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The nearest named type: the type itself, or the base of an anonymous type.</summary>
    /// <param name="type">The type.</param>
    public static ISchemaType GetNearestNamedType(ISchemaType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        while (type.IsAnonymousType && type.BaseType is { } baseType)
        {
            type = baseType;
        }
        return type;
    }

    /// <summary>Whether one item type is the same as or a subtype of another.</summary>
    /// <param name="subtype">The supposed subtype.</param>
    /// <param name="supertype">The supposed supertype.</param>
    public bool IsSubType(IItemType subtype, IItemType supertype)
    {
        if (supertype is BuiltInAtomicType bat)
        {
            return bat.HasSubType(subtype);
        }
        var relation = Relationship(subtype, supertype);
        return relation is Affinity.SameType or Affinity.SubsumedBy;
    }

    /// <summary>How item type <paramref name="t1"/> relates to <paramref name="t2"/>.</summary>
    /// <param name="t1">One type.</param>
    /// <param name="t2">The other.</param>
    public Affinity Relationship(IItemType t1, IItemType t2)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        t1 = t1.NormalizeItemType();
        t2 = t2.NormalizeItemType();
        if (t1.Equals(t2))
        {
            return Affinity.SameType;
        }
        // Simple and common cases, before computing hash keys for the cache.
        if (t2 is AnyItemType)
        {
            return Affinity.SubsumedBy;
        }
        if (t1 is AnyItemType)
        {
            return Affinity.Subsumes;
        }
        if (t1 is BuiltInAtomicType && t2 is BuiltInAtomicType)
        {
            if (t1.BasicAlphaCode.StartsWith(t2.BasicAlphaCode, StringComparison.Ordinal))
            {
                return Affinity.SubsumedBy;
            }
            if (t2.BasicAlphaCode.StartsWith(t1.BasicAlphaCode, StringComparison.Ordinal))
            {
                return Affinity.Subsumes;
            }
            return Affinity.Disjoint;
        }
        if (t1 is ErrorType)
        {
            return Affinity.SubsumedBy;
        }
        if (t2 is ErrorType)
        {
            return Affinity.Subsumes;
        }
        return map.GetOrAdd((t1, t2), pair => Subsumption.ComputeRelationship(pair.Item1, pair.Item2));
    }
}
