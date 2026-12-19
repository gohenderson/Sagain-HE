// Ported from net/sf/saxon/ma/arrays/ImmutableArrayItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Zeno;
using Sagain.Om;

namespace Sagain.Ma.Arrays;

/// <summary>An array held in a <see cref="ZenoChain{T}"/>, so that changes share most of their structure with the original.</summary>
internal class ImmutableArrayItem : AbstractArrayItem
{
    private readonly ZenoChain<IGroundedValue> _vector;

    /// <summary>Creates an array with the members of another.</summary>
    /// <param name="other">The other array.</param>
    public ImmutableArrayItem(ArrayItem other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        _vector = new ZenoChain<IGroundedValue>().AddAll(other.Members());
    }

    /// <summary>Creates an array with the given members.</summary>
    /// <param name="members">The members.</param>
    public ImmutableArrayItem(IEnumerable<IGroundedValue> members) =>
        _vector = new ZenoChain<IGroundedValue>().AddAll(members);

    private ImmutableArrayItem(ZenoChain<IGroundedValue> vector) => _vector = vector;

    /// <summary>Makes an array whose members are the items of a sequence, one item each.</summary>
    /// <param name="iter">The items.</param>
    public static ImmutableArrayItem From(ISequenceIterator iter)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        var content = new ZenoChain<IGroundedValue>();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            content = content.Add(item);
        }
        return new ImmutableArrayItem(content);
    }

    /// <inheritdoc/>
    public override IGroundedValue Get(int index) => _vector[index];

    /// <inheritdoc/>
    public override ArrayItem Put(int index, IGroundedValue newValue)
    {
        var v2 = _vector.Replace(index, newValue);
        return ReferenceEquals(v2, _vector) ? this : new ImmutableArrayItem(v2);
    }

    /// <inheritdoc/>
    public override ArrayItem Insert(int position, IGroundedValue member) => new ImmutableArrayItem(_vector.Insert(position, member));

    /// <inheritdoc/>
    public override ArrayItem Append(IGroundedValue newMember) => new ImmutableArrayItem(_vector.Add(newMember));

    /// <inheritdoc/>
    public override int ArrayLength => _vector.Count;

    /// <inheritdoc/>
    public override bool IsEmpty => _vector.IsEmpty;

    /// <inheritdoc/>
    public override IEnumerable<IGroundedValue> Members() => _vector;

    /// <inheritdoc/>
    public override ArrayItem SubArray(int start, int endExclusive) => new ImmutableArrayItem(_vector.SubList(start, endExclusive));

    /// <inheritdoc/>
    public override ArrayItem Concat(ArrayItem other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other.ArrayLength == 0)
        {
            return this;
        }
        var otherChain = other is ImmutableArrayItem ia ? ia._vector : new ImmutableArrayItem(other)._vector;
        return new ImmutableArrayItem(_vector.AddAll(otherChain));
    }

    /// <inheritdoc/>
    public override ArrayItem Remove(int index)
    {
        var v2 = _vector.Remove(index);
        return ReferenceEquals(v2, _vector) ? this : new ImmutableArrayItem(v2);
    }

    /// <inheritdoc/>
    public override ArrayItem RemoveSeveral(ISet<int> positions)
    {
        if (positions is null)
        {
            throw new ArgumentNullException(nameof(positions));
        }
        var p = new int[positions.Count];
        positions.CopyTo(p, 0);
        Array.Sort(p);
        var v2 = _vector;
        for (var j = p.Length - 1; j >= 0; j--)
        {
            v2 = v2.Remove(p[j]);
        }
        return ReferenceEquals(v2, _vector) ? this : new ImmutableArrayItem(v2);
    }
}
