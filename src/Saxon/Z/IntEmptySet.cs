// Ported from net/sf/saxon/z/IntEmptySet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>The empty set of ints (immutable).</summary>
public sealed class IntEmptySet : IntSet
{
    private IntEmptySet()
    {
    }

    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static IntEmptySet Instance { get; } = new();

    /// <inheritdoc/>
    public override IntSet Copy() => this;

    /// <inheritdoc/>
    public override IntSet MutableCopy() => new IntHashSet();

    /// <inheritdoc/>
    public override bool IsMutable => false;

    /// <inheritdoc/>
    public override void Clear() => throw new NotSupportedException("IntEmptySet is immutable");

    /// <inheritdoc/>
    public override int Size => 0;

    /// <inheritdoc/>
    public override bool IsEmpty => true;

    /// <inheritdoc/>
    public override bool Contains(int value) => false;

    /// <inheritdoc/>
    public override bool Remove(int value) => throw new NotSupportedException("IntEmptySet is immutable");

    /// <inheritdoc/>
    public override bool Add(int value) => throw new NotSupportedException("IntEmptySet is immutable");

    /// <inheritdoc/>
    public override IEnumerable<int> Members() => [];

    /// <inheritdoc/>
    public override IntSet Union(IntSet other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).Copy();

    /// <inheritdoc/>
    public override IntSet Intersect(IntSet other) => this;

    /// <inheritdoc/>
    public override IntSet Except(IntSet other) => this;

    /// <inheritdoc/>
    public override bool ContainsAll(IntSet other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).IsEmpty;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();
}
