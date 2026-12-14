// Ported from net/sf/saxon/ma/map/RecordType.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

using Saxon.Expr;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.Coercion;
using Saxon.Value;

namespace Saxon.Ma.Map;

/// <summary>
/// A record type: a map type that names its string keys (fields), each with its own type, some
/// of them optional, and that may allow other keys too (an extensible record).
/// </summary>
/// <remarks>
/// <para>
/// Record types are written in XPath 4.0 (<c>record(...)</c>), which the port's parser doesn't
/// read yet; here they type the results of built-in functions such as
/// <c>fn:random-number-generator</c>. Not ported: <c>SCHEMA_TYPE_RECORD</c> (for XPath 4.0's
/// <c>fn:schema-type</c>), <c>getAnnotationAssertions</c>, <c>makeFunctionSequenceCoercer</c>
/// (as for <see cref="IFunctionItemType"/>).
/// </para>
/// <para>
/// The Java keeps the field types in a <c>HashMap</c>, and the first mismatch
/// <see cref="ExplainMismatch"/> reports, and the result type, follow its order; the port
/// visits the fields in that same order (<see cref="FieldsInJavaHashOrder"/>). Where the Java
/// returns null for <c>getPrimitiveItemType</c> and <c>getAtomizedItemType</c>, the port gives
/// the record type itself and <c>xs:anyAtomicType</c>, as map types do;
/// <see cref="SaxonType.GetCommonSuperType(IItemType, IItemType)"/> still gives <c>map(*)</c>
/// for two record types, as the Java does.
/// </para>
/// <para>
/// Not ported yet: <c>getArity</c> (1, as for <see cref="MapType.Arity"/>). The Java's
/// <c>f</c>, a shorthand for making a field, isn't needed here (Java override not needed:
/// <c>f</c>, the constructor is called directly).
/// </para>
/// </remarks>
internal class RecordType : IFunctionItemType
{
    private readonly Dictionary<string, SequenceType> _fieldTypes = new(StringComparer.Ordinal);
    private readonly List<string> _fieldNamesInOrder = [];
    private readonly HashSet<string> _optionalFields = new(StringComparer.Ordinal);
    private string[]? _javaHashOrder;

    /// <summary>A field of a record type.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="type">The field's type.</param>
    /// <param name="optional">Whether the field may be absent.</param>
    public sealed class Field(string name, SequenceType type, bool optional)
    {
        /// <summary>The field's name.</summary>
        public string Name { get; } = name;

        /// <summary>The field's type.</summary>
        public SequenceType Type { get; } = type;

        /// <summary>Whether the field may be absent.</summary>
        public bool Optional { get; } = optional;
    }

    /// <summary><c>record(value as item()*)</c>.</summary>
    public static readonly RecordType ValueRecord = NonExtensible(new Field("value", SequenceType.AnySequence, false));

    /// <summary><c>record(key as xs:anyAtomicType*, value as item()*)</c>.</summary>
    public static readonly RecordType KeyValueRecord = NonExtensible(
        new Field("key", SequenceType.AtomicSequence, false),
        new Field("value", SequenceType.AnySequence, false));

    /// <summary>An empty, unnamed record type, to be filled by <see cref="SetDetails(bool, Field[])"/>.</summary>
    public RecordType()
    {
    }

    /// <summary>An empty named record type, to be filled by <see cref="SetDetails(bool, Field[])"/>.</summary>
    /// <param name="name">The name.</param>
    public RecordType(StructuredQName? name)
    {
        Name = name;
    }

    /// <summary>A record type.</summary>
    /// <param name="names">The field names, in order.</param>
    /// <param name="types">The field types, in the same order.</param>
    /// <param name="optionalFieldNames">The names of the optional fields.</param>
    /// <param name="extensible">Whether other keys are allowed.</param>
    /// <param name="name">The record type's name, if it has one.</param>
    public RecordType(IReadOnlyList<string> names, IReadOnlyList<SequenceType> types,
        IEnumerable<string> optionalFieldNames, bool extensible, StructuredQName? name = null)
    {
        SetDetails(names, types, optionalFieldNames, extensible);
        Name = name;
    }

    /// <summary>An extensible record type with these fields.</summary>
    /// <param name="fields">The fields.</param>
    public static RecordType Extensible(params Field[] fields) => MakeRecordTest(true, fields);

    /// <summary>A record type with these fields and no others.</summary>
    /// <param name="fields">The fields.</param>
    public static RecordType NonExtensible(params Field[] fields) => MakeRecordTest(false, fields);

    private static RecordType MakeRecordTest(bool extensible, Field[] fields)
    {
        var fieldNames = new List<string>(fields.Length);
        var optionalFieldNames = new List<string>(fields.Length);
        var fieldTypes = new List<SequenceType>(fields.Length);
        foreach (var field in fields)
        {
            fieldNames.Add(field.Name);
            fieldTypes.Add(field.Type);
            if (field.Optional)
            {
                optionalFieldNames.Add(field.Name);
            }
        }
        return new RecordType(fieldNames, fieldTypes, optionalFieldNames, extensible);
    }

    /// <summary>Adds fields, and says whether the record is extensible (for a recursive record type).</summary>
    /// <param name="extensible">Whether other keys are allowed.</param>
    /// <param name="fields">The fields.</param>
    public void SetDetails(bool extensible, params Field[] fields)
    {
        if (fields is null)
        {
            throw new ArgumentNullException(nameof(fields));
        }
        IsExtensible = extensible;
        foreach (var field in fields)
        {
            AddField(field.Name, field.Type);
            if (field.Optional)
            {
                _optionalFields.Add(field.Name);
            }
        }
    }

    /// <summary>Adds fields, and says whether the record is extensible.</summary>
    /// <param name="names">The field names, in order.</param>
    /// <param name="types">The field types, in the same order.</param>
    /// <param name="optionalFieldNames">The names of the optional fields.</param>
    /// <param name="extensible">Whether other keys are allowed.</param>
    public void SetDetails(IReadOnlyList<string> names, IReadOnlyList<SequenceType> types,
        IEnumerable<string> optionalFieldNames, bool extensible)
    {
        if (names is null)
        {
            throw new ArgumentNullException(nameof(names));
        }
        if (types is null)
        {
            throw new ArgumentNullException(nameof(types));
        }
        for (var i = 0; i < names.Count; i++)
        {
            AddField(names[i], types[i]);
        }
        _optionalFields.UnionWith(optionalFieldNames ?? throw new ArgumentNullException(nameof(optionalFieldNames)));
        IsExtensible = extensible;
    }

    private void AddField(string name, SequenceType type)
    {
        _fieldNamesInOrder.Add(name);
        _fieldTypes[name] = type;
        _javaHashOrder = null;
    }

    /// <inheritdoc/>
    public Genre Genre => Genre.Map;

    /// <inheritdoc/>
    public bool IsMapType => true;

    /// <inheritdoc/>
    public bool IsArrayType => false;

    /// <summary>The record type's name, or null.</summary>
    public StructuredQName? Name { get; }

    /// <summary>The field names, in the order they were declared.</summary>
    public IReadOnlyList<string> FieldNames => _fieldNamesInOrder;

    /// <summary>The number of fields.</summary>
    public int Size => _fieldNamesInOrder.Count;

    /// <summary>The type of a field, or null if there's no such field.</summary>
    /// <param name="field">The field's name.</param>
    public SequenceType? GetFieldType(string field) => _fieldTypes.TryGetValue(field, out var t) ? t : null;

    /// <summary>Whether a field is optional.</summary>
    /// <param name="field">The field's name.</param>
    public bool IsOptionalField(string field) => _optionalFields.Contains(field);

    /// <summary>Whether keys other than the fields are allowed.</summary>
    public bool IsExtensible { get; private set; }

    /// <summary>
    /// The field names in the order a Java <c>HashMap&lt;String, …&gt;</c> holding them iterates:
    /// by bucket (the string's hash code, spread, modulo the table's size, which starts at 16 and
    /// doubles past three quarters full), and in a bucket by insertion.
    /// </summary>
    public IReadOnlyList<string> FieldsInJavaHashOrder => _javaHashOrder ??= JavaHashOrder(_fieldNamesInOrder);

    private static string[] JavaHashOrder(List<string> names)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var distinct = new List<string>(names.Count);
        foreach (var name in names)
        {
            if (seen.Add(name))
            {
                distinct.Add(name);
            }
        }
        var capacity = 16;
        while (distinct.Count > capacity * 3 / 4)
        {
            capacity *= 2;
        }
        var table = new List<string>?[capacity];
        foreach (var name in distinct)
        {
            (table[JavaSpreadHash(name) & (capacity - 1)] ??= []).Add(name);
        }
        var ordered = new List<string>(distinct.Count);
        foreach (var bucket in table)
        {
            if (bucket is not null)
            {
                ordered.AddRange(bucket);
            }
        }
        return ordered.ToArray();
    }

    private static int JavaSpreadHash(string s)
    {
        var h = 0;
        foreach (var c in s)
        {
            h = unchecked((31 * h) + c);
        }
        return h ^ (int)((uint)h >> 16);
    }

    /// <inheritdoc/>
    public bool Matches(IItem item)
    {
        if (item is not MapItem map)
        {
            return false;
        }
        foreach (var field in FieldsInJavaHashOrder)
        {
            var val = map.Get(new StringValue(field));
            if (val is null)
            {
                if (!IsOptionalField(field))
                {
                    return false;
                }
            }
            else if (!_fieldTypes[field].Matches(val))
            {
                return false;
            }
        }
        if (!IsExtensible)
        {
            using var keyIter = map.Keys();
            while (keyIter.Next() is { } key)
            {
                if (key is not StringValue || !_fieldTypes.ContainsKey(key.StringValue))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public SequenceType[]? ArgumentTypes => [SequenceType.SingleAtomic]; // any atomic value can be supplied

    /// <inheritdoc/>
    public SequenceType ResultType
    {
        get
        {
            if (IsExtensible)
            {
                return SequenceType.AnySequence;
            }
            IItemType? resultType = null;
            var allowsMany = false;
            foreach (var name in FieldsInJavaHashOrder)
            {
                var fieldType = _fieldTypes[name];
                resultType = resultType is null
                    ? fieldType.PrimaryType
                    : SaxonType.GetCommonSuperType(resultType, fieldType.PrimaryType);
                allowsMany = allowsMany || Cardinality.AllowsMany(fieldType.Cardinality);
            }
            // (The Java's would fail on an empty, closed record; NormalizeItemType makes those map types.)
            return SequenceType.MakeSequenceType(resultType ?? ErrorType.Instance,
                allowsMany ? StaticProperty.AllowsZeroOrMore : StaticProperty.AllowsZeroOrOne);
        }
    }

    /// <inheritdoc/>
    public double DefaultPriority => _fieldTypes.Count == 0 && IsExtensible ? -0.25 : 0.0;

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public override string ToString() => MakeString(t => t.ToString());

    /// <inheritdoc/>
    public string ToExportString() => MakeString(t => t.ToExportString());

    /// <inheritdoc/>
    public string BasicAlphaCode => Name is null ? "FM" : "FMR";

    private string MakeString(Func<SequenceType, string> show)
    {
        if (Name is not null)
        {
            return "record " + Name.EQName + "()";
        }
        var sb = new StringBuilder(100);
        sb.Append("record(");
        var first = true;
        foreach (var key in _fieldNamesInOrder)
        {
            if (first)
            {
                first = false;
            }
            else
            {
                sb.Append(", ");
            }
            if (NameChecker.IsValidNCName(key))
            {
                sb.Append(key);
            }
            else
            {
                sb.Append('"').Append(key).Append('"');
            }
            if (IsOptionalField(key))
            {
                sb.Append('?');
            }
            sb.Append(" as ");
            var fieldType = _fieldTypes[key];
            if (ReferenceEquals(fieldType.PrimaryType, this))
            {
                sb.Append("..").Append(Cardinality.GetOccurrenceIndicator(fieldType.Cardinality));
            }
            else
            {
                sb.Append(show(fieldType));
            }
        }
        if (IsExtensible)
        {
            sb.Append(", *");
        }
        sb.Append(')');
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        ReferenceEquals(this, obj) ||
        (obj is RecordType other && IsExtensible == other.IsExtensible &&
         FieldTypesEqual(_fieldTypes, other._fieldTypes) &&
         _optionalFields.SetEquals(other._optionalFields));

    // The Java's Map.equals: the same keys, with equal types.
    private static bool FieldTypesEqual(Dictionary<string, SequenceType> a, Dictionary<string, SequenceType> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        foreach (var e in a)
        {
            if (!b.TryGetValue(e.Key, out var t) || !e.Value.Equals(t))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        // avoiding infinite recursion for recursive record types
        var h = 0x27ca481f;
        if (Name is not null)
        {
            return h ^ Name.GetHashCode();
        }
        foreach (var entry in _fieldTypes)
        {
            h ^= StringComparer.Ordinal.GetHashCode(entry.Key);
            h ^= ReferenceEquals(entry.Value.PrimaryType, this) ? 0x05050505 : entry.Value.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public IItemType NormalizeItemType()
    {
        if (_fieldTypes.Count == 0)
        {
            return IsExtensible ? MapType.AnyMapType : MapType.EmptyMapType;
        }
        return this;
    }

    /// <inheritdoc/>
    public Affinity Relationship(IFunctionItemType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (ReferenceEquals(other, AnyFunctionType.Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (other is RecordType r)
        {
            return RecordTypeRelationship(r);
        }
        if (ReferenceEquals(other, MapType.AnyMapType))
        {
            return Affinity.SubsumedBy;
        }
        if (other.IsArrayType)
        {
            return Affinity.Disjoint;
        }
        if (other is MapType m)
        {
            return RecordToMapRelationship(m);
        }
        return new SpecificFunctionType(ArgumentTypes!, ResultType).Relationship(other);
    }

    private Affinity RecordToMapRelationship(MapType other)
    {
        IAtomicType recordKeyType = IsExtensible ? BuiltInAtomicType.AnyAtomic : BuiltInAtomicType.String;
        var keyRel = Subsumption.ComputeRelationship(recordKeyType, other.KeyType);
        if (keyRel == Affinity.Disjoint)
        {
            return Affinity.Disjoint;
        }
        // map(xxx, item()*)
        if (other.ValueType.PrimaryType.Equals(AnyItemType.Instance) &&
            other.ValueType.Cardinality == StaticProperty.AllowsZeroOrMore)
        {
            return keyRel is Affinity.SubsumedBy or Affinity.SameType ? Affinity.SubsumedBy : Affinity.Overlaps;
        }
        if (IsExtensible)
        {
            return Affinity.Overlaps;
        }
        // the type of every field must be a subtype of the map's value type
        foreach (var field in FieldsInJavaHashOrder)
        {
            var rel = Subsumption.SequenceTypeRelationship(_fieldTypes[field], other.ValueType);
            if (rel is not (Affinity.SubsumedBy or Affinity.SameType))
            {
                return Affinity.Overlaps;
            }
        }
        return Affinity.SubsumedBy;
    }

    private Affinity RecordTypeRelationship(RecordType other)
    {
        var keys = new HashSet<string>(_fieldTypes.Keys, StringComparer.Ordinal);
        keys.UnionWith(other._fieldTypes.Keys);
        var foundSubsuming = false;
        var foundSubsumed = false;
        var foundOverlap = false;
        if (IsExtensible)
        {
            if (!other.IsExtensible)
            {
                foundSubsuming = true;
            }
        }
        else if (other.IsExtensible)
        {
            foundSubsumed = true;
        }
        foreach (var key in keys)
        {
            var t1 = GetFieldType(key);
            var t2 = other.GetFieldType(key);
            var optional1 = IsOptionalField(key);
            var optional2 = other.IsOptionalField(key);
            if (optional1 != optional2)
            {
                if (optional1)
                {
                    foundSubsuming = true;
                }
                if (optional2)
                {
                    foundSubsumed = true;
                }
            }
            if (t1 is null)
            {
                if (IsExtensible)
                {
                    foundSubsuming = true;
                }
                else if (Cardinality.AllowsZero(t2!.Cardinality))
                {
                    foundOverlap = true;
                }
                else
                {
                    return Affinity.Disjoint;
                }
            }
            else if (t2 is null)
            {
                if (other.IsExtensible)
                {
                    foundSubsumed = true;
                }
                else if (Cardinality.AllowsZero(t1.Cardinality))
                {
                    foundOverlap = true;
                }
                else
                {
                    return Affinity.Disjoint;
                }
            }
            else
            {
                switch (Subsumption.SequenceTypeRelationship(t1, t2))
                {
                    case Affinity.SameType:
                        break;
                    case Affinity.SubsumedBy:
                        foundSubsumed = true;
                        break;
                    case Affinity.Subsumes:
                        foundSubsuming = true;
                        break;
                    case Affinity.Overlaps:
                        foundOverlap = true;
                        break;
                    case Affinity.Disjoint:
                        return Affinity.Disjoint;
                }
            }
        }
        if (foundOverlap || (foundSubsumed && foundSubsuming))
        {
            return Affinity.Overlaps;
        }
        if (foundSubsuming)
        {
            return Affinity.Subsumes;
        }
        return foundSubsumed ? Affinity.SubsumedBy : Affinity.SameType;
    }

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item)
    {
        if (item is not MapItem map)
        {
            return null;
        }
        foreach (var key in FieldsInJavaHashOrder)
        {
            var required = _fieldTypes[key];
            var value = map.Get(new StringValue(key));
            if (value is null)
            {
                if (!Cardinality.AllowsZero(required.Cardinality) && !IsOptionalField(key))
                {
                    return "Field " + key + " is absent; it must have a value";
                }
            }
            else if (!required.Matches(value))
            {
                var s = "Field " + key + " has value " + Err.DepictSequence(value)
                        + " which does not match the required type " + required;
                var more = required.ExplainMismatch(value);
                if (more is not null)
                {
                    s += ". " + more;
                }
                return s;
            }
        }
        if (!IsExtensible)
        {
            using var keyIter = map.Keys();
            while (keyIter.Next() is { } key)
            {
                if (key is not StringValue)
                {
                    return "Undeclared field " + key + " is present, but it is not a string, and the record type is not extensible";
                }
                if (!_fieldTypes.ContainsKey(key.StringValue))
                {
                    return "Undeclared field " + key + " is present, but the record type is not extensible";
                }
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public CoercionPlan? GetCoercionPlan(int version) => RecordCoercionPlan.Instance;

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <inheritdoc/>
    public bool IsPlainType => false;

    /// <inheritdoc/>
    public IItemType PrimitiveItemType => this;

    /// <inheritdoc/>
    public int PrimitiveType => 0;

    /// <inheritdoc/>
    public UType UType => UType.Function;

    /// <inheritdoc/>
    public IPlainType AtomizedItemType => BuiltInAtomicType.AnyAtomic;

    /// <inheritdoc/>
    public bool IsAtomizable => false;
}
