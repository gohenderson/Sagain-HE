// Ported from net/sf/saxon/expr/sort/CollationMatchKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A collation key: the bytes of a .NET sort key (Java wraps a <c>java.text.CollationKey</c>).
/// Keys compare byte by byte, unsigned, as sort keys do.
/// </summary>
internal sealed class CollationMatchKey : IAtomicMatchKey, IComparable<CollationMatchKey>, IEquatable<CollationMatchKey>
{
    private readonly byte[] _key;

    /// <summary>A key from a sort key's bytes.</summary>
    /// <param name="key">The bytes (not copied).</param>
    public CollationMatchKey(byte[] key) => _key = key ?? throw new ArgumentNullException(nameof(key));

    /// <inheritdoc/>
    public int CompareTo(CollationMatchKey? other)
    {
        if (other is null)
        {
            return 1;
        }
        var n = Math.Min(_key.Length, other._key.Length);
        for (var i = 0; i < n; i++)
        {
            if (_key[i] != other._key[i])
            {
                return _key[i] < other._key[i] ? -1 : 1;
            }
        }
        return _key.Length.CompareTo(other._key.Length);
    }

    /// <inheritdoc/>
    public bool Equals(CollationMatchKey? other) =>
        other is not null && _key.AsSpan().SequenceEqual(other._key);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CollationMatchKey k && Equals(k);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 0;
        foreach (var b in _key)
        {
            h = (h * 31) + b;
        }
        return h;
    }

    /// <summary>Whether two keys are equal.</summary>
    public static bool operator ==(CollationMatchKey? left, CollationMatchKey? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Whether two keys differ.</summary>
    public static bool operator !=(CollationMatchKey? left, CollationMatchKey? right) => !(left == right);

    /// <summary>Whether one key sorts before another.</summary>
    public static bool operator <(CollationMatchKey? left, CollationMatchKey? right) =>
        left is null ? right is not null : left.CompareTo(right) < 0;

    /// <summary>Whether one key sorts before or with another.</summary>
    public static bool operator <=(CollationMatchKey? left, CollationMatchKey? right) =>
        left is null || left.CompareTo(right) <= 0;

    /// <summary>Whether one key sorts after another.</summary>
    public static bool operator >(CollationMatchKey? left, CollationMatchKey? right) =>
        left is not null && left.CompareTo(right) > 0;

    /// <summary>Whether one key sorts after or with another.</summary>
    public static bool operator >=(CollationMatchKey? left, CollationMatchKey? right) =>
        left is null ? right is null : left.CompareTo(right) >= 0;

    /// <inheritdoc/>
    public AtomicValue AsAtomic() => new Base64BinaryValue((byte[])_key.Clone());
}
