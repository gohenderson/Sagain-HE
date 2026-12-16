// Ported from net/sf/saxon/ma/arrays/ArrayItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Arrays;

/// <summary>
/// An array in XDM: an immutable list of members, each of which is a sequence. An array is also
/// a function item of arity one, from a position (counted from 1) to its member.
/// </summary>
/// <remarks>
/// Not ported: <c>parcels</c> (XPath 4.0's parcels). <c>removeSeveral</c> takes a set of
/// <see cref="int"/>s for the Java's <c>IntSet</c>.
/// </remarks>
internal abstract class ArrayItem : MapOrArray
{
    /// <inheritdoc/>
    public sealed override bool IsArray => true;

    /// <inheritdoc/>
    public sealed override bool IsMap => false;

    /// <summary>A member of the array.</summary>
    /// <param name="index">The position of the member, counted from 0.</param>
    public abstract IGroundedValue Get(int index);

    /// <summary>A member of the array, or the empty sequence if the index is out of range.</summary>
    /// <param name="index">The position of the member, counted from 0.</param>
    public virtual IGroundedValue GetIfPresent(int index) =>
        index >= 0 && index < ArrayLength ? Get(index) : EmptySequence.Instance;

    /// <summary>An array with one member replaced.</summary>
    /// <param name="index">The position of the member to replace, counted from 0.</param>
    /// <param name="newValue">The new member.</param>
    public abstract ArrayItem Put(int index, IGroundedValue newValue);

    /// <summary>The number of members.</summary>
    public abstract int ArrayLength { get; }

    /// <summary>Whether the array has no members.</summary>
    public virtual bool IsEmpty => ArrayLength == 0;

    /// <summary>The members, in order.</summary>
    public abstract IEnumerable<IGroundedValue> Members();

    /// <summary>An array with a member added at the end.</summary>
    /// <param name="newMember">The new member.</param>
    public abstract ArrayItem Append(IGroundedValue newMember);

    /// <summary>This array followed by another.</summary>
    /// <param name="other">The other array.</param>
    public abstract ArrayItem Concat(ArrayItem other);

    /// <summary>An array with one member removed.</summary>
    /// <param name="index">The position of the member to remove, counted from 0.</param>
    public abstract ArrayItem Remove(int index);

    /// <summary>An array with several members removed.</summary>
    /// <param name="positions">The positions of the members to remove, counted from 0.</param>
    public abstract ArrayItem RemoveSeveral(ISet<int> positions);

    /// <summary>A part of the array.</summary>
    /// <param name="start">The position of the first member to include, counted from 0.</param>
    /// <param name="endExclusive">The position after the last member to include, counted from 0.</param>
    public abstract ArrayItem SubArray(int start, int endExclusive);

    /// <summary>An array with a member inserted.</summary>
    /// <param name="position">The position of the new member, counted from 0.</param>
    /// <param name="member">The new member.</param>
    public abstract ArrayItem Insert(int position, IGroundedValue member);

    /// <summary>The lowest common supertype of the members.</summary>
    /// <param name="th">The type hierarchy.</param>
    public abstract SequenceType GetMemberType(TypeHierarchy th);

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var sb = new StringBuilder();
        sb.Append("array{");
        var count = 0;
        foreach (var member in Members())
        {
            if (count++ > 2)
            {
                sb.Append(" ...");
                break;
            }
            sb.Append(member.ToShortString());
            sb.Append(", ");
        }
        sb.Append('}');
        return sb.ToString();
    }

    /// <inheritdoc/>
    public sealed override Genre Genre => Genre.Array;
}
