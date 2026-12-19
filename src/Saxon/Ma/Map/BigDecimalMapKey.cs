// Ported from net/sf/saxon/ma/map/BigDecimalMapKey.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Numerics;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map key for a number that isn't a whole number in the range of an int: its exact decimal value.</summary>
internal sealed class BigDecimalMapKey : IAtomicMatchKey, IEquatable<BigDecimalMapKey>
{
    private readonly BigDecimal _key;

    /// <summary>A key for a decimal (trailing zeros don't matter).</summary>
    public BigDecimalMapKey(BigDecimal key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        _key = key.StripTrailingZeros();
    }

    /// <summary>The number as an xs:decimal.</summary>
    public AtomicValue AsAtomic() => new BigDecimalValue(_key);

    /// <summary>Whether the other is a key for the same number.</summary>
    public bool Equals(BigDecimalMapKey? other) => other is not null && _key.Equals(other._key);

    /// <summary>Whether the other is a key for the same number.</summary>
    public override bool Equals(object? obj) => Equals(obj as BigDecimalMapKey);

    /// <summary>A hash code from the number.</summary>
    public override int GetHashCode() => _key.GetHashCode();
}
