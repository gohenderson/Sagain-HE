// Ported from net/sf/saxon/expr/sort/CompositeAtomicKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Expr.Sort;

/// <summary>The match key of a composite grouping key: equal when the match keys of its values are equal.</summary>
internal sealed class CompositeAtomicKey : IEquatable<CompositeAtomicKey>
{
    private readonly List<IAtomicMatchKey> _keys;

    /// <summary>Creates the key.</summary>
    /// <param name="keys">The match keys of the values.</param>
    public CompositeAtomicKey(List<IAtomicMatchKey> keys) => _keys = keys;

    /// <inheritdoc/>
    public bool Equals(CompositeAtomicKey? other)
    {
        // The Java's List.equals: the same size, and equal keys at each position.
        if (other is null || _keys.Count != other._keys.Count)
        {
            return false;
        }
        for (var i = 0; i < _keys.Count; i++)
        {
            if (!Equals(_keys[i], other._keys[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CompositeAtomicKey);

    /// <inheritdoc/>
    /// <remarks>Java's <c>List.hashCode()</c>.</remarks>
    public override int GetHashCode()
    {
        var h = 1;
        foreach (var k in _keys)
        {
            h = unchecked((31 * h) + k.GetHashCode());
        }
        return h;
    }
}
