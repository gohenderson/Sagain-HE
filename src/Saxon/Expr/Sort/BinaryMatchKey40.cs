// Ported from net/sf/saxon/expr/sort/BinaryMatchKey40.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>A match key for a binary value under XPath 4.0's rules.</summary>
internal sealed class BinaryMatchKey40 : IAtomicMatchKey
{
    private readonly BinaryValue _value;

    /// <summary>A key for a binary value.</summary>
    public BinaryMatchKey40(BinaryValue value)
    {
        _value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>The binary value's hash code.</summary>
    public override int GetHashCode() => _value.GetHashCode();

    /// <summary>Whether the other key is for the same bytes (hexBinary and base64Binary alike).</summary>
    public override bool Equals(object? obj) => obj is BinaryMatchKey40 other && _value.Equals(other._value);

    /// <summary>The binary value.</summary>
    public AtomicValue AsAtomic() => _value;
}
