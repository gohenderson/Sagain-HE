// Ported from net/sf/saxon/ma/trie/ImmutableMap.java (Saxon-HE 13.1).
// Copyright (c) 2012 Michael Froh; released under MPL 2.0 by Saxonica Limited with permission
// from the author; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Ma.Trie;

/// <summary>An immutable map: putting or removing an entry gives a new map.</summary>
/// <typeparam name="TKey">The key type.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
public interface IImmutableMap<TKey, TValue> : IEnumerable<TrieKvp<TKey, TValue>>
{
    /// <summary>A map with an entry added or replaced.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    IImmutableMap<TKey, TValue> Put(TKey key, TValue value);

    /// <summary>A map without the entry for a key.</summary>
    /// <param name="key">The key.</param>
    IImmutableMap<TKey, TValue> Remove(TKey key);

    /// <summary>
    /// Gets the value for a key (Java <c>get</c>, which returns null for a missing key; a
    /// <c>TryGetValue</c> here, so the values can be value types).
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, if there is one.</param>
    /// <returns>Whether there is an entry for the key.</returns>
    bool TryGetValue(TKey key, out TValue value);
}
