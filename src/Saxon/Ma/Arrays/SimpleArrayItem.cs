// Ported from net/sf/saxon/ma/arrays/SimpleArrayItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Ma.Arrays;

/// <summary>
/// An array held as a list of members. It's quick to build and read; any change makes an
/// <see cref="ImmutableArrayItem"/>, and tells the function that made it (see
/// <see cref="RequestNotification"/>), so that a function whose arrays are often changed can
/// make immutable arrays to begin with.
/// </summary>
/// <remarks>Not ported: <c>parcels</c> (XPath 4.0), <c>getAnnotations</c> (XQuery).</remarks>
internal class SimpleArrayItem : AbstractArrayItem
{
    /// <summary>The array with no members.</summary>
    public static readonly SimpleArrayItem EmptyArray = new(new List<IGroundedValue>());

    private readonly IList<IGroundedValue> _members;
    private bool _knownToBeGrounded;
    private IPingable? _conversionPingable;
    private readonly object _lock = new();

    /// <summary>Creates an array.</summary>
    /// <param name="members">The members; the array keeps the list, which must not be changed.</param>
    public SimpleArrayItem(IList<IGroundedValue> members) =>
        _members = members ?? throw new ArgumentNullException(nameof(members));

    /// <summary>Makes an array whose members are the items of a sequence, one item each.</summary>
    /// <param name="input">The items.</param>
    public static SimpleArrayItem MakeSimpleArrayItem(ISequenceIterator input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var members = new List<IGroundedValue>();
        for (var item = input.Next(); item is not null; item = input.Next())
        {
            members.Add(item);
        }
        return new SimpleArrayItem(members) { _knownToBeGrounded = true };
    }

    /// <summary>Makes an array of the given members.</summary>
    /// <param name="members">The members.</param>
    public static SimpleArrayItem Of(params IGroundedValue[] members) => new(members);

    /// <summary>Asks to be told when the array is converted to an immutable array.</summary>
    /// <param name="informee">Who to tell.</param>
    public void RequestNotification(IPingable informee) => _conversionPingable = informee;

    /// <summary>Tells whoever asked that the array is being converted.</summary>
    public void NotifyConversion() => _conversionPingable?.Ping();

    /// <summary>Makes sure every member is grounded (materialized).</summary>
    public void MakeGrounded()
    {
        if (!_knownToBeGrounded)
        {
            lock (_lock)
            {
                for (var i = 0; i < _members.Count; i++)
                {
                    _members[i] = ((ISequence)_members[i]).Materialize();
                }
                _knownToBeGrounded = true;
            }
        }
    }

    /// <inheritdoc/>
    public override IGroundedValue Get(int index) => _members[index];

    /// <inheritdoc/>
    public override ArrayItem Put(int index, IGroundedValue newValue)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).Put(index, newValue);
    }

    /// <inheritdoc/>
    public override int ArrayLength => _members.Count;

    /// <inheritdoc/>
    public override bool IsEmpty => _members.Count == 0;

    /// <inheritdoc/>
    public override IEnumerable<IGroundedValue> Members() => _members;

    /// <inheritdoc/>
    public override ArrayItem RemoveSeveral(ISet<int> positions)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).RemoveSeveral(positions);
    }

    /// <inheritdoc/>
    public override ArrayItem Remove(int index)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).Remove(index);
    }

    /// <inheritdoc/>
    public override ArrayItem SubArray(int start, int endExclusive)
    {
        // The Java takes a view (subList); a copy is the same to every reader.
        var sub = new List<IGroundedValue>(endExclusive - start);
        for (var i = start; i < endExclusive; i++)
        {
            sub.Add(_members[i]);
        }
        return new SimpleArrayItem(sub);
    }

    /// <inheritdoc/>
    public override ArrayItem Insert(int position, IGroundedValue member)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).Insert(position, member);
    }

    /// <inheritdoc/>
    public override ArrayItem Append(IGroundedValue newMember)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).Append(newMember);
    }

    /// <inheritdoc/>
    public override ArrayItem Concat(ArrayItem other)
    {
        NotifyConversion();
        return new ImmutableArrayItem(this).Concat(other);
    }

    /// <summary>The list of members.</summary>
    public IList<IGroundedValue> GetMembers() => _members;

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var size = _members.Count;
        if (size == 0)
        {
            return "[]";
        }
        if (size > 5)
        {
            return "[(:size " + size + ":)]";
        }
        var buff = new System.Text.StringBuilder(256);
        buff.Append('[');
        foreach (var entry in Members())
        {
            buff.Append(Err.DepictSequence(entry).ToString().Trim());
            buff.Append(", ");
        }
        if (size == 1)
        {
            buff.Append(']');
        }
        else
        {
            buff[buff.Length - 2] = ']';
        }
        return buff.ToString().Trim();
    }

    /// <inheritdoc/>
    public override string ToString() => ToShortString();
}
