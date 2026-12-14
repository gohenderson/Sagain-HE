// Ported from net/sf/saxon/s9api/XdmMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Api;

/// <summary>A map, from atomic keys to values. Maps are immutable: the "updating" methods return a new map.</summary>
/// <remarks>
/// Shaped as in SaxonCS's published API: the Java's <c>mapSize()</c> is <see cref="Size"/>, and
/// <c>keySet()</c>, <c>values()</c> and <c>entrySet()</c> give new .NET collections
/// (<see cref="KeySet"/>, <see cref="Values"/>, and <see cref="EntrySet"/> of
/// <see cref="DictionaryEntry"/>s, with <see cref="Entries"/> giving typed pairs). The deprecated
/// <c>isEmpty()</c> is <see cref="IsEmpty"/>, as in SaxonCS, and <see cref="IsEmptyMap"/> is
/// kept too. Not ported: <c>clear()</c>, which only throws in the Java (an <c>XdmMap</c> is
/// immutable, and the port's isn't a dictionary), and the private <c>XdmMapEntry</c>, whose
/// place <see cref="DictionaryEntry"/> and <see cref="KeyValuePair{TKey, TValue}"/> take.
/// </remarks>
public class XdmMap : XdmFunctionItem
{
    /// <summary>An empty map.</summary>
    public XdmMap()
        : this(EmptyMap.Instance40)
    {
    }

    /// <summary>Wraps a map.</summary>
    /// <param name="map">The map.</param>
    public XdmMap(MapItem map)
        : base(map)
    {
    }

    /// <summary>A map with the entries of a dictionary.</summary>
    /// <param name="map">The dictionary.</param>
    public XdmMap(IEnumerable<KeyValuePair<XdmAtomicValue, XdmValue>> map)
        : this(FromDictionary(map))
    {
    }

    /// <summary>The map of a dictionary's entries. (Java <c>fromJavaMap</c>.)</summary>
    private static MapItem FromDictionary(IEnumerable<KeyValuePair<XdmAtomicValue, XdmValue>> map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        var val = AbstractFixedMap.GetBuilder(40);
        foreach (var entry in map)
        {
            val.Put(entry.Key.UnderlyingValue, entry.Value.UnderlyingValue);
        }
        return val.GetCompletedMapConfidently();
    }

    /// <summary>The underlying map.</summary>
    public new MapItem UnderlyingValue => (MapItem)base.UnderlyingValue;

    /// <summary>The number of entries. (Java <c>mapSize()</c>.)</summary>
    public int Size => UnderlyingValue.Size;

    /// <summary>A map with an entry added or replaced.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public XdmMap Put(XdmAtomicValue key, XdmValue value)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        return new XdmMap(UnderlyingValue.Put(key.UnderlyingValue, value.UnderlyingValue));
    }

    /// <summary>A map without an entry.</summary>
    /// <param name="key">The key of the entry.</param>
    public XdmMap Remove(XdmAtomicValue key) =>
        new(UnderlyingValue.Remove((key ?? throw new ArgumentNullException(nameof(key))).UnderlyingValue));

    /// <summary>The keys, as a new set.</summary>
    public HashSet<XdmAtomicValue> KeySet()
    {
        var keys = new HashSet<XdmAtomicValue>();
        foreach (var kvp in UnderlyingValue.KeyValuePairs())
        {
            keys.Add((XdmAtomicValue)Wrap(kvp.Key));
        }
        return keys;
    }

    /// <summary>The entries, as a new set of <see cref="DictionaryEntry"/>s (key and value). (Java <c>entrySet()</c>, whose entries are the private <c>XdmMapEntry</c>.)</summary>
    public HashSet<DictionaryEntry> EntrySet()
    {
        var entries = new HashSet<DictionaryEntry>();
        foreach (var e in Entries)
        {
            entries.Add(new DictionaryEntry(e.Key, e.Value));
        }
        return entries;
    }

    /// <summary>The map as a new dictionary.</summary>
    public Dictionary<XdmAtomicValue, XdmValue> AsDictionary() => EntriesAsDictionary();

    private Dictionary<XdmAtomicValue, XdmValue> EntriesAsDictionary()
    {
        var map = new Dictionary<XdmAtomicValue, XdmValue>();
        foreach (var e in Entries)
        {
            map.Add(e.Key, e.Value);
        }
        return map;
    }

    /// <summary>The map as a read-only dictionary.</summary>
    public IReadOnlyDictionary<XdmAtomicValue, XdmValue> AsImmutableMap() => new ImmutableView(this);

    /// <summary>The map as a new dictionary.</summary>
    public IDictionary<XdmAtomicValue, XdmValue> AsMap() => EntriesAsDictionary();

    /// <summary>Whether the map has no entries. (Java's deprecated <c>isEmpty</c>, which
    /// overrides <c>Map.isEmpty</c>; <see cref="IsEmptyMap"/> is the same.)</summary>
    public bool IsEmpty() => UnderlyingValue.IsEmpty;

    /// <summary>Whether the map has no entries. (Java <c>isEmptyMap()</c>, since 12.9.)</summary>
    public bool IsEmptyMap() => UnderlyingValue.IsEmpty;

    /// <summary>Whether the map has an entry with a key.</summary>
    /// <param name="key">The key.</param>
    public bool ContainsKey(XdmAtomicValue key) =>
        UnderlyingValue.Get((key ?? throw new ArgumentNullException(nameof(key))).UnderlyingValue) is not null;

    /// <summary>The value for a key, or null if there's no entry.</summary>
    /// <param name="key">The key.</param>
    public XdmValue? Get(XdmAtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var v = UnderlyingValue.Get(key.UnderlyingValue);
        return v is null ? null : Wrap(v);
    }

    /// <summary>The value for a string key, or null if there's no entry.</summary>
    /// <param name="key">The key.</param>
    public XdmValue? Get(string key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var v = UnderlyingValue.Get(new StringValue(key));
        return v is null ? null : Wrap(v);
    }

    /// <summary>The value for an integer key, or null if there's no entry.</summary>
    /// <param name="key">The key.</param>
    public XdmValue? Get(long key)
    {
        var v = UnderlyingValue.Get(new Int64Value(key));
        return v is null ? null : Wrap(v);
    }

    /// <summary>The value for a double key, or null if there's no entry.</summary>
    /// <param name="key">The key.</param>
    public XdmValue? Get(double key)
    {
        var v = UnderlyingValue.Get(new DoubleValue(key));
        return v is null ? null : Wrap(v);
    }

    /// <summary>The values, as a new collection.</summary>
    public ICollection<XdmValue> Values()
    {
        var values = new List<XdmValue>();
        foreach (var kvp in UnderlyingValue.KeyValuePairs())
        {
            values.Add(Wrap(kvp.Value));
        }
        return values;
    }

    /// <summary>The entries.</summary>
    public IReadOnlyCollection<KeyValuePair<XdmAtomicValue, XdmValue>> Entries
    {
        get
        {
            var entries = new List<KeyValuePair<XdmAtomicValue, XdmValue>>();
            foreach (var kvp in UnderlyingValue.KeyValuePairs())
            {
                entries.Add(new KeyValuePair<XdmAtomicValue, XdmValue>((XdmAtomicValue)Wrap(kvp.Key), Wrap(kvp.Value)));
            }
            return entries;
        }
    }

    /// <summary>
    /// Makes a map from a .NET dictionary, converting each key with
    /// <see cref="XdmAtomicValue.MakeAtomicValue"/> and each value with <see cref="XdmValue.MakeValue"/>.
    /// </summary>
    /// <param name="input">The dictionary.</param>
    /// <exception cref="ArgumentException">A key or value can't be converted, or two keys are the same.</exception>
    public static XdmMap MakeMap(IDictionary input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var result = AbstractFixedMap.GetBuilder(40);
        foreach (DictionaryEntry entry in input)
        {
            var xKey = XdmAtomicValue.MakeAtomicValue(entry.Key);
            var xValue = MakeValue(entry.Value!);
            result.Put(xKey.UnderlyingValue, xValue.UnderlyingValue);
        }
        try
        {
            return new XdmMap(result.GetCompletedMap());
        }
        catch (XPathException e)
        {
            throw new ArgumentException(e.Message, e);
        }
    }

    private sealed class ImmutableView(XdmMap map) : IReadOnlyDictionary<XdmAtomicValue, XdmValue>
    {
        public XdmValue this[XdmAtomicValue key] => map.Get(key) ?? throw new KeyNotFoundException();

        public IEnumerable<XdmAtomicValue> Keys => map.KeySet();

        public IEnumerable<XdmValue> Values => map.Values();

        public int Count => map.Size;

        public bool ContainsKey(XdmAtomicValue key) => key is not null && map.ContainsKey(key);

        public bool TryGetValue(XdmAtomicValue key, out XdmValue value)
        {
            value = key is null ? null! : map.Get(key)!;
            return value is not null;
        }

        public IEnumerator<KeyValuePair<XdmAtomicValue, XdmValue>> GetEnumerator() => map.Entries.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
