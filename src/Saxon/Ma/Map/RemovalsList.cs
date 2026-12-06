// Ported from net/sf/saxon/ma/map/RemovalsList.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Ma.Trie;

namespace Saxon.Ma.Map;

/// <summary>An immutable set of the positions removed from a map.</summary>
/// <remarks>
/// As in the Java, <see cref="Add"/> counts a position that is already there again, so
/// <see cref="Size"/> is the number of additions less the number of removals.
/// </remarks>
public sealed class RemovalsList
{
    private readonly ImmutableHashTrieMap<int, int> _removals;

    private RemovalsList(ImmutableHashTrieMap<int, int> removals, int numberOfItems)
    {
        _removals = removals;
        Size = numberOfItems;
    }

    /// <summary>The empty list.</summary>
    public static RemovalsList Empty { get; } = new(ImmutableHashTrieMap<int, int>.Empty, 0);

    /// <summary>A list with a position added.</summary>
    /// <param name="value">The position.</param>
    public RemovalsList Add(int value) => new(_removals.Put(value, value), Size + 1);

    /// <summary>Whether a position is in the list.</summary>
    /// <param name="value">The position.</param>
    public bool Contains(int value) => _removals.TryGetValue(value, out _);

    /// <summary>The number of positions added (see the remarks).</summary>
    public int Size { get; }

    /// <summary>A list without a position.</summary>
    /// <param name="value">The position.</param>
    public RemovalsList Remove(int value) =>
        Contains(value) ? new RemovalsList(_removals.Remove(value), Size - 1) : this;
}
