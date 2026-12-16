// Ported from net/sf/saxon/ma/map/ReplacementsList.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Trie;
using Sagain.Om;

namespace Sagain.Ma.Map;

/// <summary>An immutable map from positions in a map to the values that replace theirs.</summary>
internal sealed class ReplacementsList
{
    private readonly ImmutableHashTrieMap<int, IGroundedValue> _replacementValues;

    private ReplacementsList(ImmutableHashTrieMap<int, IGroundedValue> replacements) =>
        _replacementValues = replacements;

    /// <summary>The empty list.</summary>
    public static ReplacementsList Empty { get; } = new(ImmutableHashTrieMap<int, IGroundedValue>.Empty);

    /// <summary>The replacement value at a position, or null.</summary>
    /// <param name="value">The position.</param>
    public IGroundedValue? Get(int value) => _replacementValues.TryGetValue(value, out var v) ? v : null;

    /// <summary>A list without the replacement at a position.</summary>
    /// <param name="value">The position.</param>
    public ReplacementsList Remove(int value) =>
        Get(value) is null ? this : new ReplacementsList(_replacementValues.Remove(value));

    /// <summary>A list with a replacement added.</summary>
    /// <param name="index">The position.</param>
    /// <param name="newValue">The value.</param>
    public ReplacementsList Put(int index, IGroundedValue newValue) =>
        new(_replacementValues.Put(index, newValue));
}
