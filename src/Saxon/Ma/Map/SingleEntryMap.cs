// Ported from net/sf/saxon/ma/map/SingleEntryMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map with a single entry.</summary>
internal class SingleEntryMap : MapItem
{
    /// <summary>Creates the map.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public SingleEntryMap(AtomicValue key, IGroundedValue value, int specVersion)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Value = value ?? throw new ArgumentNullException(nameof(value));
        SpecVersion = specVersion;
    }

    /// <summary>The key.</summary>
    public AtomicValue Key { get; }

    /// <summary>The value.</summary>
    public IGroundedValue Value { get; }

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var vn = SpecVersion;
        return Equals(Key.AsMapKey(vn), key.AsMapKey(vn)) ? Value : null;
    }

    /// <inheritdoc/>
    public override int Size => 1;

    /// <inheritdoc/>
    public override bool IsEmpty => false;

    /// <inheritdoc/>
    public override IAtomicIterator Keys() => SingleAtomicIterator.MakeIterator(Key);

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs() => [new KeyValuePair(Key, Value)];

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var vn = SpecVersion;
        if (Equals(Key.AsMapKey(vn), key.AsMapKey(vn)))
        {
            return new SingleEntryMap(key, value, vn);
        }
        return ToGeneralMap().Put(key, value);
    }

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key) => Get(key) is null ? this : EmptyMap.GetInstance(SpecVersion);

    /// <inheritdoc/>
    public override bool Conforms(IPlainType keyType, SequenceType valueType)
    {
        if (keyType is null)
        {
            throw new ArgumentNullException(nameof(keyType));
        }
        if (valueType is null)
        {
            throw new ArgumentNullException(nameof(valueType));
        }
        return keyType.Matches(Key) && valueType.Matches(Value);
    }

    /// <inheritdoc/>
    public override IItemType GetItemType(TypeHierarchy th) =>
        new MapType(Key.ItemType, SequenceType.MakeSequenceType(
            SaxonType.GetItemType(Value, th), SequenceTool.GetCardinality(Value)));

    private ExtensibleMap ToGeneralMap() => ExtensibleMap.CopyOf(this);

    /// <inheritdoc/>
    public override string ToString() => "{" + Key + ": " + Value + "}";
}
