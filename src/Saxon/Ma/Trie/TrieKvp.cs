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
/// <param name="Key">The key.</param>
/// <param name="Value">The value.</param>
public sealed record TrieKvp<TKey, TValue>(TKey Key, TValue Value)
{
    /// <inheritdoc/>
    public override string ToString() => "(" + Key + "," + Value + ")";
}
