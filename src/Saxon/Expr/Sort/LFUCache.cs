// Ported from net/sf/saxon/expr/sort/LFUCache.java and
// net/sf/saxon/expr/sort/LFUCacheEntryWithCounter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Collections.Concurrent;

namespace Sagain.Expr.Sort;

/// <summary>
/// A cache that keeps the entries used most often: when it holds three times its target size,
/// the entries used no more than a threshold number of times are dropped, and the threshold
/// adjusts so that about the target size survives.
/// </summary>
/// <typeparam name="TKey">The key type.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
internal class LFUCache<TKey, TValue>
    where TKey : notnull
    where TValue : class
{
    private readonly bool _concurrent;
    private readonly int _targetSize;
    private int _retentionThreshold = 1;
    private IDictionary<TKey, Entry> _map;

    /// <summary>A cached value and how often it has been used (Java <c>LFUCacheEntryWithCounter</c>).</summary>
    private sealed class Entry
    {
        /// <summary>Holds a value, not used yet (Java <c>LFUCacheEntryWithCounter</c>).</summary>
        public Entry(TValue value) => Value = value;

        public TValue Value { get; }

        public int Counter { get; set; }
    }

    /// <summary>Makes a cache that isn't safe for use by several threads at once.</summary>
    /// <param name="cacheSize">The number of entries the cache aims to keep.</param>
    public LFUCache(int cacheSize) : this(cacheSize, false)
    {
    }

    /// <summary>Makes a cache.</summary>
    /// <param name="cacheSize">The number of entries the cache aims to keep.</param>
    /// <param name="concurrent">Whether threads can use the cache at the same time.</param>
    public LFUCache(int cacheSize, bool concurrent)
    {
        _concurrent = concurrent;
        _targetSize = cacheSize;
        _map = MakeMap(cacheSize);
    }

    private IDictionary<TKey, Entry> MakeMap(int cacheSize) =>
        _concurrent ? new ConcurrentDictionary<TKey, Entry>() : new Dictionary<TKey, Entry>(cacheSize);

    /// <summary>The value for a key, counting the use; null if there is none.</summary>
    /// <param name="key">The key.</param>
    public TValue? Get(TKey key)
    {
        if (!_map.TryGetValue(key, out var entry))
        {
            return null;
        }
        entry.Counter++;
        return entry.Value;
    }

    /// <summary>Whether the cache has a value for a key, counting the use.</summary>
    /// <param name="key">The key.</param>
    public bool ContainsKey(TKey key)
    {
        if (!_map.TryGetValue(key, out var entry))
        {
            return false;
        }
        entry.Counter++;
        return true;
    }

    /// <summary>Adds or replaces the value for a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Put(TKey key, TValue value)
    {
        _map[key] = new Entry(value);
        if (_map.Count > 3 * _targetSize)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        var m2 = MakeMap(_targetSize);
        var retained = 0;
        foreach (var entry in _map)
        {
            if (entry.Value.Counter > _retentionThreshold)
            {
                m2[entry.Key] = new Entry(entry.Value.Value);
                retained++;
            }
        }
        if (retained > 1.5 * _targetSize)
        {
            _retentionThreshold++;
        }
        else if (_retentionThreshold > 0 && retained < _targetSize)
        {
            _retentionThreshold--;
        }
        _map = m2;
    }

    /// <summary>Empties the cache.</summary>
    public void Clear() => _map.Clear();

    /// <summary>The number of entries.</summary>
    public int Count => _map.Count;
}
