// Ported from net/sf/saxon/z/IntUniversalSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>The set of all ints (immutable).</summary>
public sealed class IntUniversalSet : IntSet
{
    private IntUniversalSet()
    {
    }

    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static IntUniversalSet Instance { get; } = new();

    /// <inheritdoc/>
    public override IntSet Copy() => this;

    /// <inheritdoc/>
    public override IntSet MutableCopy() => new IntComplementSet(new IntHashSet());

    /// <inheritdoc/>
    public override bool IsMutable => false;

    /// <inheritdoc/>
    public override void Clear() => throw new NotSupportedException("IntUniversalSet is immutable");

    /// <summary>int.MaxValue, as in the Java.</summary>
    public override int Size => int.MaxValue;

    /// <inheritdoc/>
    public override bool IsEmpty => false;

    /// <inheritdoc/>
    public override bool Contains(int value) => true;

    /// <inheritdoc/>
    public override bool Remove(int value) => throw new NotSupportedException("IntUniversalSet is immutable");

    /// <inheritdoc/>
    public override bool Add(int value) => throw new NotSupportedException("IntUniversalSet is immutable");

    /// <summary>Throws: an infinite set can't be enumerated.</summary>
    public override IEnumerable<int> Members() => throw new NotSupportedException("Cannot enumerate an infinite set");

    /// <inheritdoc/>
    public override IntSet Union(IntSet other) => this;

    /// <inheritdoc/>
    public override IntSet Intersect(IntSet other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).Copy();

    /// <inheritdoc/>
    public override IntSet Except(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return other is IntUniversalSet ? IntEmptySet.Instance : new IntComplementSet(other.Copy());
    }

    /// <inheritdoc/>
    public override bool ContainsAll(IntSet other) => true;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <inheritdoc/>
    public override int GetHashCode() => 0x55773322;
}
