// Ported from net/sf/saxon/ma/map/ShapedMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// A map whose keys are the strings of a <see cref="Shape"/>, with a value in each slot: an
/// economical form for records, such as the maps of <c>fn:random-number-generator</c>.
/// </summary>
/// <remarks>Not ported: <c>getWithPlan</c> and its lookup plans (as for <see cref="MapItem"/>).</remarks>
internal class ShapedMap : MapItem
{
    /// <summary>A map of a shape.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="values">The values, one for each slot of the shape.</param>
    /// <exception cref="ArgumentException">The number of values isn't the shape's size.</exception>
    public ShapedMap(Shape shape, params IGroundedValue[] values)
    {
        ShapeValue = shape ?? throw new ArgumentNullException(nameof(shape));
        Values = values ?? throw new ArgumentNullException(nameof(values));
        if (values.Length != shape.Size)
        {
            throw new ArgumentException("The number of values isn't the shape's size", nameof(values));
        }
    }

    /// <summary>The values, by slot.</summary>
    protected IGroundedValue[] Values { get; }

    /// <summary>The shape.</summary>
    protected Shape ShapeValue { get; }

    /// <summary>Sets the value in a slot, while the map is being built.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="value">The value.</param>
    public void InitialPut(int slot, IGroundedValue value) => Values[slot] = value;

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key) =>
        key is StringValue ? GetU(key.UnicodeStringValue) : null;

    /// <summary>The value in a slot.</summary>
    /// <param name="slot">The slot.</param>
    public IGroundedValue GetByPosition(int slot) => Values[slot];

    /// <summary>The value for a string key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null if the key isn't one of the shape's.</returns>
    public IGroundedValue? Get(string key) => GetU(StringView.Of(key));

    /// <inheritdoc/>
    public override IGroundedValue? GetU(UnicodeString key)
    {
        var slot = ShapeValue.GetSlot(key);
        return slot >= 0 ? Values[slot] : null;
    }

    /// <summary>Whether the map has a string key.</summary>
    /// <param name="key">The key.</param>
    public bool Contains(string key) => Get(key) is not null;

    /// <inheritdoc/>
    public override int Size => Values.Length;

    /// <inheritdoc/>
    public override IAtomicIterator Keys() => ShapeValue.IterateKeys();

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs()
    {
        var length = Size;
        var list = new List<KeyValuePair>(length);
        for (var i = 0; i < length; i++)
        {
            list.Add(new KeyValuePair(new StringValue(ShapeValue.GetKey(i)), Values[i]));
        }
        return list;
    }

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value)
    {
        if (key is StringValue && Size < 20)
        {
            var slot = ShapeValue.GetSlot(key.UnicodeStringValue);
            if (slot >= 0)
            {
                var v2 = (IGroundedValue[])Values.Clone();
                v2[slot] = value;
                return new ShapedMap(ShapeValue, v2);
            }
        }
        return ExtensibleMap.CopyOf(this).Put(key, value);
    }

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key) => ExtensibleMap.CopyOf(this).Remove(key);

    /// <inheritdoc/>
    public override IItemType GetItemType(TypeHierarchy th)
    {
        IItemType? valueType = null;
        var valueCard = 0;
        // the entries have to be tested one by one
        foreach (var val in Values)
        {
            if (valueType is null)
            {
                valueType = SaxonType.GetItemType(val, th);
                valueCard = SequenceTool.GetCardinality(val);
            }
            else
            {
                valueType = SaxonType.GetCommonSuperType(valueType, SaxonType.GetItemType(val, th), th);
                valueCard = Cardinality.Union(valueCard, SequenceTool.GetCardinality(val));
            }
        }
        return valueType is null
            ? MapType.EmptyMapType
            : new MapType(BuiltInAtomicType.String, SequenceType.MakeSequenceType(valueType, valueCard));
    }
}
