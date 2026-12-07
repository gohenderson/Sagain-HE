// Ported from net/sf/saxon/z/IntSingletonSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>A set of one int (immutable).</summary>
public sealed class IntSingletonSet(int member) : IntSet
{
    /// <summary>The member.</summary>
    public int Member => member;

    /// <inheritdoc/>
    public override void Clear() => throw new NotSupportedException("IntSingletonSet is immutable");

    /// <inheritdoc/>
    public override IntSet Copy() => this;

    /// <inheritdoc/>
    public override IntSet MutableCopy()
    {
        var set = new IntHashSet();
        set.Add(member);
        return set;
    }

    /// <inheritdoc/>
    public override bool IsMutable => false;

    /// <inheritdoc/>
    public override int Size => 1;

    /// <inheritdoc/>
    public override bool IsEmpty => false;

    /// <inheritdoc/>
    public override bool Contains(int value) => member == value;

    /// <inheritdoc/>
    public override bool Remove(int value) => throw new NotSupportedException("IntSingletonSet is immutable");

    /// <inheritdoc/>
    public override bool Add(int value) => throw new NotSupportedException("IntSingletonSet is immutable");

    /// <inheritdoc/>
    public override IEnumerable<int> Members() => [member];

    /// <inheritdoc/>
    public override IntSet Union(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var n = other.MutableCopy();
        n.Add(member);
        return n;
    }

    /// <inheritdoc/>
    public override IntSet Intersect(IntSet other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).Contains(member) ? this : IntEmptySet.Instance;

    /// <inheritdoc/>
    public override IntSet Except(IntSet other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).Contains(member) ? IntEmptySet.Instance : this;

    /// <inheritdoc/>
    public override bool ContainsAll(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other.Size > 1)
        {
            return false;
        }
        foreach (var v in other.Members())
        {
            if (member != v)
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();
}
