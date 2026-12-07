// Ported from net/sf/saxon/z/IntComplementSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>The ints not in a set of exclusions.</summary>
public sealed class IntComplementSet : IntSet
{
    private readonly IntSet _exclusions;

    /// <summary>The complement of a set (a copy of it is kept).</summary>
    public IntComplementSet(IntSet exclusions)
    {
        _exclusions = (exclusions ?? throw new ArgumentNullException(nameof(exclusions))).Copy();
    }

    /// <summary>The ints not in this set.</summary>
    public IntSet Exclusions => _exclusions;

    /// <inheritdoc/>
    public override IntSet Copy() => new IntComplementSet(_exclusions.Copy());

    /// <inheritdoc/>
    public override IntSet MutableCopy() => Copy();

    /// <inheritdoc/>
    public override void Clear() => throw new NotSupportedException("IntComplementSet cannot be emptied");

    /// <summary>int.MaxValue less the number of exclusions, as in the Java.</summary>
    public override int Size => int.MaxValue - _exclusions.Size;

    /// <inheritdoc/>
    public override bool IsEmpty => Size == 0;

    /// <inheritdoc/>
    public override bool Contains(int value) => !_exclusions.Contains(value);

    /// <inheritdoc/>
    public override bool Remove(int value)
    {
        var b = Contains(value);
        if (b)
        {
            _exclusions.Add(value);
        }
        return b;
    }

    /// <summary>
    /// Adds an int; true if it wasn't already a member. (The Java answers the reverse:
    /// SAXON-BUGS.md.)
    /// </summary>
    public override bool Add(int value)
    {
        var b = Contains(value);
        if (!b)
        {
            _exclusions.Remove(value);
        }
        return !b;
    }

    /// <summary>Throws: an infinite set can't be enumerated.</summary>
    public override IEnumerable<int> Members() => throw new NotSupportedException("Cannot enumerate an infinite set");

    /// <inheritdoc/>
    public override IntSet Union(IntSet other) => new IntComplementSet(_exclusions.Except(other));

    /// <inheritdoc/>
    public override IntSet Intersect(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other.IsEmpty)
        {
            return IntEmptySet.Instance;
        }
        if (other == IntUniversalSet.Instance)
        {
            return Copy();
        }
        if (other is IntComplementSet complement)
        {
            return new IntComplementSet(_exclusions.Union(complement._exclusions));
        }
        return other.Intersect(this);
    }

    /// <inheritdoc/>
    public override IntSet Except(IntSet other) => new IntComplementSet(_exclusions.Union(other));

    /// <summary>
    /// Whether every member of another set is in this one. (For the universal set the Java
    /// answers the reverse: SAXON-BUGS.md.)
    /// </summary>
    public override bool ContainsAll(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other is IntComplementSet complement)
        {
            return complement._exclusions.ContainsAll(_exclusions);
        }
        if (other is IntUniversalSet)
        {
            return _exclusions.IsEmpty;
        }
        foreach (var v in other.Members())
        {
            if (_exclusions.Contains(v))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>A hash of the exclusions (the Java's enumerates the infinite set and throws).</summary>
    public override int GetHashCode() => ~_exclusions.GetHashCode();
}
