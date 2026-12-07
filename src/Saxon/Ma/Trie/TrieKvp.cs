// Ported from net/sf/saxon/ma/trie/TrieKVP.java (Saxon-HE 13.1).
// Copyright (c) 2012 Michael Froh; released under MPL 2.0 by Saxonica Limited with permission
// from the author; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Ma.Trie;

/// <summary>A key and its value in an <see cref="ImmutableHashTrieMap{TKey, TValue}"/>.</summary>
/// <typeparam name="TKey">The key type.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
/// <remarks>A class rather than a record, which .NET Framework 4.8 can't compile; equal, as in the Java, when the keys and values are.</remarks>
public sealed class TrieKvp<TKey, TValue> : IEquatable<TrieKvp<TKey, TValue>>
{
    /// <summary>Creates the pair.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public TrieKvp(TKey key, TValue value)
    {
        Key = key;
        Value = value;
    }

    /// <summary>The key.</summary>
    public TKey Key { get; }

    /// <summary>The value.</summary>
    public TValue Value { get; }

    /// <inheritdoc/>
    public bool Equals(TrieKvp<TKey, TValue>? other) =>
        other is not null && EqualityComparer<TKey>.Default.Equals(Key, other.Key) && EqualityComparer<TValue>.Default.Equals(Value, other.Value);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as TrieKvp<TKey, TValue>);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        (31 * (Key is null ? 0 : EqualityComparer<TKey>.Default.GetHashCode(Key))) + (Value is null ? 0 : EqualityComparer<TValue>.Default.GetHashCode(Value));

    /// <inheritdoc/>
    public override string ToString() => "(" + Key + "," + Value + ")";
}
