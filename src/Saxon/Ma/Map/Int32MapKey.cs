// Ported from net/sf/saxon/ma/map/Int32MapKey.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map key for a number that is a whole number in the range of an int.</summary>
internal sealed class Int32MapKey : IAtomicMatchKey, IEquatable<Int32MapKey>
{
    private readonly int _key;

    /// <summary>A key for an int.</summary>
    public Int32MapKey(int key)
    {
        _key = key;
    }

    /// <summary>The number as an xs:integer.</summary>
    public AtomicValue AsAtomic() => new Int64Value(_key);

    /// <summary>Whether the other is a key for the same int.</summary>
    public bool Equals(Int32MapKey? other) => other is not null && _key == other._key;

    /// <summary>Whether the other is a key for the same int.</summary>
    public override bool Equals(object? obj) => Equals(obj as Int32MapKey);

    /// <summary>The int.</summary>
    public override int GetHashCode() => _key;
}
