// Ported from net/sf/saxon/ma/map/MapType.java (Saxon-HE 13.1).
// Copyright (c) 2011-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map type: <c>map(*)</c>, or <c>map(K, V)</c> with a key type and a value type.</summary>
/// <remarks>
/// Not ported: the coercion plan for XPath 4.0 (<c>MapCoercionPlan</c>; 4.0 needs Saxon-PE)
/// and <c>makeFunctionSequenceCoercer</c> (not used by XPath in Saxon-HE).
/// </remarks>
internal class MapType : AnyFunctionType
{
    /// <summary>The type <c>map(*)</c>.</summary>
    public static readonly MapType AnyMapType = new(BuiltInAtomicType.AnyAtomic, SequenceType.AnySequence);

    /// <summary>The type of a map with no entries. It's handled specially in some static type inferencing rules.</summary>
    public static readonly MapType EmptyMapType = new(BuiltInAtomicType.AnyAtomic, SequenceType.AnySequence, true);

    private readonly bool _mustBeEmpty;

    /// <summary>Creates a map type.</summary>
    /// <param name="keyType">The key type.</param>
    /// <param name="valueType">The value type.</param>
    public MapType(IPlainType keyType, SequenceType valueType)
    {
        KeyType = keyType ?? throw new ArgumentNullException(nameof(keyType));
        ValueType = valueType ?? throw new ArgumentNullException(nameof(valueType));
    }

    /// <summary>Creates a map type, saying whether its maps must be empty.</summary>
    /// <param name="keyType">The key type.</param>
    /// <param name="valueType">The value type.</param>
    /// <param name="mustBeEmpty">Whether only the empty map matches.</param>
    public MapType(IAtomicType keyType, SequenceType valueType, bool mustBeEmpty)
        : this(keyType, valueType) => _mustBeEmpty = mustBeEmpty;

    /// <inheritdoc/>
    public override Genre Genre => Genre.Map;

    /// <summary>The key type.</summary>
    public IPlainType KeyType { get; }

    /// <summary>The value type.</summary>
    public SequenceType ValueType { get; }

    /// <inheritdoc/>
    public override bool IsMapType => true;

    /// <inheritdoc/>
    public override bool IsArrayType => false;

    /// <inheritdoc/>
    public override string BasicAlphaCode => "FM";

    /// <summary>Maps can't be atomized.</summary>
    public override bool IsAtomizable => false;

    /// <inheritdoc/>
    public override double DefaultPriority => ReferenceEquals(this, AnyMapType) ? -0.25 : 0;

    /// <inheritdoc/>
    public override bool Matches(IItem item)
    {
        if (item is not MapItem map)
        {
            return false;
        }
        if (map.IsEmpty)
        {
            return true;
        }
        if (_mustBeEmpty)
        {
            return false;
        }
        return ReferenceEquals(this, AnyMapType) || map.Conforms(KeyType, ValueType);
    }

    /// <summary>The arity of the map as a function: one.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Java's getArity(), an instance method.")]
    public int Arity => 1;

    /// <summary>Regardless of the key type, a function call on the map can supply any atomic value.</summary>
    public override SequenceType[]? ArgumentTypes => [SequenceType.SingleAtomic];

    /// <summary>A function call on the map can always return the empty sequence.</summary>
    public override SequenceType ResultType =>
        Cardinality.AllowsZero(ValueType.Cardinality)
            ? ValueType
            : SequenceType.MakeSequenceType(ValueType.PrimaryType,
                Cardinality.Union(ValueType.Cardinality, StaticProperty.AllowsZero));

    /// <inheritdoc/>
    public override string ToString()
    {
        if (ReferenceEquals(this, AnyMapType))
        {
            return "map(*)";
        }
        if (ReferenceEquals(this, EmptyMapType))
        {
            return "map{}";
        }
        return new StringBuilder(100).Append("map(").Append(KeyType).Append(", ").Append(ValueType).Append(')').ToString();
    }

    /// <inheritdoc/>
    public override string ToExportString()
    {
        if (ReferenceEquals(this, AnyMapType))
        {
            return "map(*)";
        }
        if (ReferenceEquals(this, EmptyMapType))
        {
            return "map{}";
        }
        return new StringBuilder(100).Append("map(").Append(KeyType.ToExportString()).Append(", ")
            .Append(ValueType.ToExportString()).Append(')').ToString();
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
        {
            return true;
        }
        if (obj is MapType f2)
        {
            return KeyType.Equals(f2.KeyType) && ValueType.Equals(f2.ValueType) && _mustBeEmpty == f2._mustBeEmpty;
        }
        return ReferenceEquals(this, AnyMapType) && obj is RecordType r && r.IsExtensible && r.Size == 0;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => KeyType.GetHashCode() ^ ValueType.GetHashCode();

    /// <inheritdoc/>
    public override Affinity Relationship(IFunctionItemType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (ReferenceEquals(other, Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (Equals(other))
        {
            return Affinity.SameType;
        }
        if (ReferenceEquals(other, AnyMapType))
        {
            return Affinity.SubsumedBy;
        }
        if (other.IsArrayType)
        {
            return Affinity.Disjoint;
        }
        if (other is RecordType)
        {
            return Subsumption.InverseRelationship(other.Relationship(this));
        }
        if (other is MapType f2)
        {
            // See bug 3720. Two map types can never be disjoint because the empty
            // map is an instance of every map type
            var keyRel = Subsumption.ComputeRelationship(KeyType, f2.KeyType);
            if (keyRel == Affinity.Disjoint)
            {
                return Affinity.Overlaps;
            }
            var valueRel = Subsumption.SequenceTypeRelationship(ValueType, f2.ValueType);
            if (valueRel == Affinity.Disjoint)
            {
                return Affinity.Overlaps;
            }
            if (keyRel == valueRel)
            {
                return keyRel;
            }
            if (keyRel is Affinity.SameType or Affinity.Subsumes && valueRel is Affinity.SameType or Affinity.Subsumes)
            {
                return Affinity.Subsumes;
            }
            if (keyRel is Affinity.SameType or Affinity.SubsumedBy && valueRel is Affinity.SameType or Affinity.SubsumedBy)
            {
                return Affinity.SubsumedBy;
            }
            return Affinity.Overlaps;
        }
        // see Bug #4692
        var st = ResultType;
        if (!Cardinality.AllowsZero(st.Cardinality))
        {
            st = SequenceType.MakeSequenceType(st.PrimaryType, Cardinality.Union(st.Cardinality, StaticProperty.AllowsZero));
        }
        return new SpecificFunctionType([SequenceType.AtomicSequence], st).Relationship(other);
    }

    /// <inheritdoc/>
    public override string? ExplainMismatch(IItem item)
    {
        if (item is MapItem map)
        {
            foreach (var kvp in map.KeyValuePairs())
            {
                if (!KeyType.Matches(kvp.Key))
                {
                    return "The map contains a key (" + kvp.Key.Show() + ") of type " + kvp.Key.ItemType +
                           " that is not an instance of the required type " + KeyType;
                }
                if (!ValueType.Matches(kvp.Value))
                {
                    var s = "The map contains an entry with key (" + kvp.Key.Show() +
                            ") whose corresponding value (" + Err.DepictSequence(kvp.Value) +
                            ") is not an instance of the required type " + ValueType;
                    var more = ValueType.ExplainMismatch(kvp.Value);
                    if (more is not null)
                    {
                        s = s + ". " + more;
                    }
                    return s;
                }
            }
        }
        return null;
    }
}
