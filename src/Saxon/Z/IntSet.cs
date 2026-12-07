// Ported from net/sf/saxon/z/IntSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>
/// A set of ints. Java's <c>iterator()</c>, an <c>IntIterator</c>, is <see cref="Members"/>, an
/// <see cref="IEnumerable{T}"/>. Java's <c>equals(IntSet)</c> overload is
/// <see cref="SetEquals"/>: the Java doesn't override <c>Object.equals</c> here, so neither
/// does the port.
/// </summary>
public abstract class IntSet
{
    /// <summary>An immutable snapshot of the set (the set itself if it's immutable).</summary>
    public abstract IntSet Copy();

    /// <summary>A mutable copy of the set.</summary>
    public abstract IntSet MutableCopy();

    /// <summary>Whether the set can be changed.</summary>
    public virtual bool IsMutable => true;

    /// <summary>Removes every member.</summary>
    public abstract void Clear();

    /// <summary>The number of members.</summary>
    public abstract int Size { get; }

    /// <summary>Whether the set is empty.</summary>
    public abstract bool IsEmpty { get; }

    /// <summary>Whether an int is a member.</summary>
    public abstract bool Contains(int value);

    /// <summary>Removes an int; true if it was a member.</summary>
    public abstract bool Remove(int value);

    /// <summary>Adds an int; true if it wasn't already a member.</summary>
    public abstract bool Add(int value);

    /// <summary>The members (Java: <c>iterator()</c>).</summary>
    public abstract IEnumerable<int> Members();

    /// <summary>Whether this set has the same members as another (Java: <c>equals(IntSet)</c>).</summary>
    public virtual bool SetEquals(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (Size != other.Size)
        {
            return false;
        }
        return ContainsAll(other);
    }

    /// <summary>Whether every member of another set is a member of this one.</summary>
    public virtual bool ContainsAll(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other == IntUniversalSet.Instance || other is IntComplementSet)
        {
            return false;
        }
        foreach (var v in other.Members())
        {
            if (!Contains(v))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The union of this set and another.</summary>
    public virtual IntSet Union(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other == IntUniversalSet.Instance)
        {
            return other;
        }
        if (IsEmpty)
        {
            return other.Copy();
        }
        if (other.IsEmpty)
        {
            return Copy();
        }
        if (other is IntComplementSet)
        {
            return other.Union(this);
        }
        var n = new IntHashSet(Size + other.Size);
        foreach (var v in Members())
        {
            n.Add(v);
        }
        foreach (var v in other.Members())
        {
            n.Add(v);
        }
        return n;
    }

    /// <summary>The intersection of this set and another.</summary>
    public virtual IntSet Intersect(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (IsEmpty || other.IsEmpty)
        {
            return IntEmptySet.Instance;
        }
        var n = new IntHashSet(Size);
        foreach (var v in Members())
        {
            if (other.Contains(v))
            {
                n.Add(v);
            }
        }
        return n;
    }

    /// <summary>Whether this set and another have a member in common.</summary>
    public bool Intersects(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (IsEmpty || other.IsEmpty)
        {
            return false;
        }
        foreach (var v in Members())
        {
            if (other.Contains(v))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The members of this set that aren't in another.</summary>
    public virtual IntSet Except(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var n = new IntHashSet(Size);
        foreach (var v in Members())
        {
            if (!other.Contains(v))
            {
                n.Add(v);
            }
        }
        return n;
    }

    /// <summary>A hash of the members (Java: <c>hashCode()</c>).</summary>
    public override int GetHashCode()
    {
        var h = 0x55773322;
        foreach (var v in Members())
        {
            h ^= v;
        }
        return h;
    }

    /// <summary>Reference equality, as Java's <c>Object.equals</c> (see <see cref="SetEquals"/>).</summary>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);
}
