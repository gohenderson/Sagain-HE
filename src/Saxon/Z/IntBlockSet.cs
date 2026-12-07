// Ported from net/sf/saxon/z/IntBlockSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;

namespace Saxon.Z;

/// <summary>
/// An immutable set of the ints from a start point to an end point, both included.
/// </summary>
/// <remarks>
/// The Java's <c>size()</c> is <c>endPoint - startPoint</c>, one short, so a block of one int
/// is empty; the port counts both ends (SAXON-BUGS.md). Not yet ported: <c>equals(Object)</c>.
/// </remarks>
public sealed class IntBlockSet(int startPoint, int endPoint) : IntSet
{
    private int _cachedHashCode = -1;

    /// <inheritdoc/>
    public override IntSet Copy() => this;

    /// <inheritdoc/>
    public override IntSet MutableCopy() => new IntRangeSet([startPoint], [endPoint]);

    /// <inheritdoc/>
    public override bool IsMutable => false;

    /// <inheritdoc/>
    public override int Size => endPoint - startPoint + 1;

    /// <inheritdoc/>
    public override bool IsEmpty => Size == 0;

    /// <inheritdoc/>
    public override bool Contains(int value) => value >= startPoint && value <= endPoint;

    /// <summary>Throws: the set is immutable.</summary>
    public override bool Remove(int value) => throw new NotSupportedException("remove");

    /// <summary>Throws: the set is immutable.</summary>
    public override void Clear() => throw new NotSupportedException("clear");

    /// <summary>Throws: the set is immutable.</summary>
    public override bool Add(int value) => throw new NotSupportedException("add");

    /// <inheritdoc/>
    public override IEnumerable<int> Members() => MutableCopy().Members();

    /// <summary>"start - end".</summary>
    public override string ToString() =>
        startPoint.ToString(CultureInfo.InvariantCulture) + " - " + endPoint.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>A hash of the bounds (Java: <c>hashCode()</c>).</summary>
    public override int GetHashCode()
    {
        if (_cachedHashCode == -1)
        {
            _cachedHashCode = 0x236a89f1 ^ (startPoint + (endPoint << 3));
        }
        return _cachedHashCode;
    }

    /// <summary>The first int in the block.</summary>
    public int StartPoint => startPoint;

    /// <summary>The last int in the block.</summary>
    public int EndPoint => endPoint;
}
