// Ported from net/sf/saxon/ma/map/ExtensibleMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Ma.Trie;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// A map that can be changed cheaply: the keys and values are held in persistent lists (in
/// order), with a persistent hash trie from keys to positions and a list of removed positions.
/// </summary>
internal class ExtensibleMap : MapWithTypeCache
{
    private readonly ZenoChain<AtomicValue> _keyList;
    private readonly ZenoChain<IGroundedValue> _valueList;
    private readonly ImmutableHashTrieMap<IAtomicMatchKey, int> _index;
    private readonly RemovalsList _removals;

    /// <summary>Creates an empty map.</summary>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public ExtensibleMap(int specVersion)
    {
        _keyList = new ZenoChain<AtomicValue>();
        _valueList = new ZenoChain<IGroundedValue>();
        _index = ImmutableHashTrieMap<IAtomicMatchKey, int>.Empty;
        _removals = RemovalsList.Empty;
        SpecVersion = specVersion;
    }

    private ExtensibleMap(ZenoChain<AtomicValue> keys, ZenoChain<IGroundedValue> values, int specVersion,
        ImmutableHashTrieMap<IAtomicMatchKey, int> index, RemovalsList removals)
    {
        _keyList = keys;
        _valueList = values;
        _index = index;
        _removals = removals;
        SpecVersion = specVersion;
    }

    /// <summary>An extensible copy of a map.</summary>
    /// <param name="map">The map.</param>
    public static ExtensibleMap CopyOf(MapItem map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        var keys = new ZenoChain<AtomicValue>();
        var values = new ZenoChain<IGroundedValue>();
        var specVersion = map.SpecVersion;
        var index = ImmutableHashTrieMap<IAtomicMatchKey, int>.Empty;
        var offset = 0;
        foreach (var pair in map.KeyValuePairs())
        {
            keys = keys.Add(pair.Key);
            values = values.Add(pair.Value);
            index = index.Put(pair.Key.AsMapKey(specVersion)!, offset++);
        }
        return new ExtensibleMap(keys, values, specVersion, index, RemovalsList.Empty);
    }

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var offset = GetOffset(_index, key.AsMapKey(SpecVersion)!);
        if (offset == -1 || _removals.Contains(offset))
        {
            return null;
        }
        return _valueList[offset];
    }

    /// <inheritdoc/>
    public override int Size => _keyList.Count - _removals.Size;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs()
    {
        var offset = 0;
        using var keyIter = _keyList.GetEnumerator();
        using var valueIter = _valueList.GetEnumerator();
        while (keyIter.MoveNext() && valueIter.MoveNext())
        {
            if (!_removals.Contains(offset))
            {
                yield return new KeyValuePair(keyIter.Current, valueIter.Current);
            }
            offset++;
        }
    }

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var matchKey = key.AsMapKey(SpecVersion)!;
        var offset = GetOffset(_index, matchKey);
        ExtensibleMap newMap;
        if (offset >= 0 && !_removals.Contains(offset))
        {
            var values2 = _valueList.Replace(offset, value);
            newMap = new ExtensibleMap(_keyList, values2, SpecVersion, _index, _removals);
        }
        else
        {
            var last = _keyList.Count;
            var keys2 = _keyList.Add(key);
            var values2 = _valueList.Add(value);
            var index2 = _index.Put(matchKey, last);
            newMap = new ExtensibleMap(keys2, values2, SpecVersion, index2, _removals);
        }
        if (KnownKeyType is not null)
        {
            if (KnownKeyType.Matches(key) && KnownValueType!.Matches(value))
            {
                newMap.SetKnownType(KnownKeyType, KnownValueType);
            }
            else
            {
                newMap.SetKnownType(null, null);
            }
        }
        return newMap;
    }

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var offset = GetOffset(_index, key.AsMapKey(SpecVersion)!);
        if (offset == -1)
        {
            return this;
        }
        var result = new ExtensibleMap(_keyList, _valueList, SpecVersion, _index, _removals.Add(offset));
        var newSize = result.Size;
        if (newSize == 0)
        {
            return EmptyMap.GetInstance(SpecVersion);
        }
        if (_removals.Size > newSize)
        {
            result = CopyOf(result);
        }
        result.SetKnownType(KnownKeyType, KnownValueType);
        return result;
    }

    /// <summary>The position for a key in an index, or -1.</summary>
    /// <param name="index">The index.</param>
    /// <param name="key">The key.</param>
    public static int GetOffset(ImmutableHashTrieMap<IAtomicMatchKey, int> index, IAtomicMatchKey key) =>
        (index ?? throw new ArgumentNullException(nameof(index))).TryGetValue(key, out var result) ? result : -1;
}
