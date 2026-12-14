// Ported from net/sf/saxon/ma/map/GeneralMapBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Expr;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Ma.Map;

/// <summary>
/// Builds a map from key-value pairs added one at a time, choosing the representation when the
/// map is complete.
/// </summary>
internal class GeneralMapBuilder
{
    private bool _allStrings = true;

    /// <summary>Creates a builder.</summary>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public GeneralMapBuilder(int specVersion) => SpecVersion = specVersion;

    /// <summary>The keys added, in order.</summary>
    protected List<AtomicValue> KeyList { get; } = [];

    /// <summary>The values added, in order.</summary>
    protected List<IGroundedValue> ValueList { get; } = [];

    /// <summary>The XPath version whose rules decide whether keys are the same.</summary>
    protected int SpecVersion { get; }

    /// <summary>What to do with duplicate keys, or null to make them an error.</summary>
    protected MapFunctionSet.OnDuplicatesAction? Combiner { get; private set; }

    /// <summary>Sets what to do with duplicate keys.</summary>
    /// <param name="combiner">The action, or null to make them an error.</param>
    public void SetDuplicatesAction(MapFunctionSet.OnDuplicatesAction? combiner) => Combiner = combiner;

    /// <summary>Adds an entry.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Put(AtomicValue key, IGroundedValue value)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        KeyList.Add(key);
        ValueList.Add(value);
        if (_allStrings && !ReferenceEquals(key.ItemType, BuiltInAtomicType.String))
        {
            _allStrings = false;
        }
    }

    /// <summary>Adds the entries of a map.</summary>
    /// <param name="map">The map.</param>
    public void Copy(MapItem map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        foreach (var pair in map.KeyValuePairs())
        {
            Put(pair.Key, pair.Value);
        }
    }

    /// <summary>The map, when there is no duplicates action.</summary>
    /// <exception cref="XPathException">Duplicate keys.</exception>
    public virtual MapItem GetCompletedMap()
    {
        if (Combiner is not null)
        {
            throw new InvalidOperationException("needs XPathContext");
        }
        return GetCompletedMap(null);
    }

    /// <summary>The map, applying the duplicates action.</summary>
    /// <param name="context">The dynamic context for the duplicates action.</param>
    /// <exception cref="XPathException">Duplicate keys, or the duplicates action failed.</exception>
    public virtual MapItem GetCompletedMap(IXPathContext? context)
    {
        if (KeyList.Count == 0)
        {
            return EmptyMap.GetInstance(SpecVersion);
        }
        if (KeyList.Count == 1)
        {
            return new SingleEntryMap(KeyList[0], ValueList[0], SpecVersion);
        }
        if (!HasPossibleDuplicates(KeyList, SpecVersion))
        {
            return GetCompletedMapConfidently();
        }
        MapItem map = new ExtensibleMap(SpecVersion);
        for (var i = 0; i < KeyList.Count; i++)
        {
            var key = KeyList[i];
            var value = ValueList[i];
            var existing = map.Get(key);
            if (existing is null)
            {
                map = map.Put(key, value);
            }
            else if (Combiner is null)
            {
                throw new XPathException("Duplicate key " + Err.Depict(key) + " in map");
            }
            else
            {
                IGroundedValue newVal;
                try
                {
                    newVal = Combiner(existing, value, context);
                }
                catch (XPathException e)
                {
                    throw new XPathException("Duplicate key " + Err.Depict(key)
                                             + " in map. First value: "
                                             + Err.DepictSequence(existing) + "; second value: "
                                             + Err.DepictSequence(value), e).WithErrorCode(e.ErrorCodeQName);
                }
                map = map.Put(key, newVal);
            }
        }
        return map;
    }

    /// <summary>The map, when the keys are known to have no duplicates.</summary>
    public virtual MapItem GetCompletedMapConfidently()
    {
        if (KeyList.Count == 0)
        {
            return EmptyMap.GetInstance(SpecVersion);
        }
        if (KeyList.Count == 1)
        {
            return new SingleEntryMap(KeyList[0], ValueList[0], SpecVersion);
        }
        if (_allStrings)
        {
            var stringKeys = new UnicodeString[KeyList.Count];
            for (var i = 0; i < stringKeys.Length; i++)
            {
                stringKeys[i] = KeyList[i].UnicodeStringValue;
            }
            return new FixedMapWithStringKeys(stringKeys, ValueList.ToArray(), SpecVersion, null);
        }
        MapItem map = new ExtensibleMap(SpecVersion);
        for (var i = 0; i < KeyList.Count; i++)
        {
            map = map.Put(KeyList[i], ValueList[i]);
        }
        return map;
    }

    /// <summary>
    /// Whether some keys may be the same (a Bloom filter on their hash codes: false means
    /// certainly not).
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    protected static bool HasPossibleDuplicates(List<AtomicValue> keys, int specVersion)
    {
        if (keys is null)
        {
            throw new ArgumentNullException(nameof(keys));
        }
        return HasPossibleDuplicates(KeyHashes(keys, specVersion), keys.Count);
    }

    // The keys' 64-bit hash codes, computed as the filter reaches them.
    private static IEnumerable<long> KeyHashes(List<AtomicValue> keys, int specVersion)
    {
        foreach (var key in keys)
        {
            yield return AtomicMatchKeys.LongHashCode(key.AsMapKey(specVersion)!);
        }
    }

    /// <summary>The Bloom filter of <see cref="HasPossibleDuplicates(List{AtomicValue}, int)"/>, on 64-bit hash codes.</summary>
    /// <param name="hashes">The keys' 64-bit hash codes.</param>
    /// <param name="count">The number of keys.</param>
    internal static bool HasPossibleDuplicates(IEnumerable<long> hashes, int count)
    {
        var filterSize = count < 50 ? 1024 : 65536;
        var mask = filterSize - 1;
        var bloom = new BitArray(filterSize);
        foreach (var hash in hashes)
        {
            var hash0 = (int)((hash >> 40) & mask);
            var hash1 = (int)((hash >> 20) & mask);
            var hash2 = (int)hash & mask;
            if (bloom[hash0] && bloom[hash1] && bloom[hash2])
            {
                return true;
            }
            bloom[hash0] = true;
            bloom[hash1] = true;
            bloom[hash2] = true;
        }
        return false;
    }
}
