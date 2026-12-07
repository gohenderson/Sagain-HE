// Ported from net/sf/saxon/z/IntRangeSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Saxon.Z;

/// <summary>
/// A set of ints held as sorted, non-overlapping ranges: efficient for the large, clustered
/// sets of code points in character classes. Values are best added in ascending order.
/// </summary>
/// <remarks>
/// The Java's <c>addRange</c> doesn't count a range it inserts before the first range or
/// between two others, its copy constructor doesn't copy the count, and its <c>clear()</c>
/// doesn't reset it, so <c>size()</c> goes wrong; the port keeps the count right
/// (SAXON-BUGS.md). Not yet ported: <c>equals(Object)</c>.
/// </remarks>
public sealed class IntRangeSet : IntSet
{
    private int[] _startPoints;
    private int[] _endPoints;
    private int _used;
    private int _hashCode = -1;
    private int _count;

    /// <summary>An empty set.</summary>
    public IntRangeSet()
    {
        _startPoints = new int[4];
        _endPoints = new int[4];
    }

    /// <summary>A copy of another range set.</summary>
    public IntRangeSet(IntRangeSet input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        _startPoints = new int[input._used];
        _endPoints = new int[input._used];
        _used = input._used;
        Array.Copy(input._startPoints, _startPoints, _used);
        Array.Copy(input._endPoints, _endPoints, _used);
        _hashCode = input._hashCode;
        _count = input._count;
    }

    /// <summary>A set of the ranges with the given (inclusive) start and end points, which must be sorted and apart.</summary>
    public IntRangeSet(int[] startPoints, int[] endPoints)
    {
        if (startPoints is null)
        {
            throw new ArgumentNullException(nameof(startPoints));
        }
        if (endPoints is null)
        {
            throw new ArgumentNullException(nameof(endPoints));
        }
        if (startPoints.Length != endPoints.Length)
        {
            throw new ArgumentException("Array lengths differ", nameof(endPoints));
        }
        _startPoints = startPoints;
        _endPoints = endPoints;
        _used = startPoints.Length;
        for (var i = 0; i < _used; i++)
        {
            _count += endPoints[i] - startPoints[i] + 1;
        }
    }

    /// <inheritdoc/>
    public override void Clear()
    {
        _startPoints = new int[4];
        _endPoints = new int[4];
        _used = 0;
        _hashCode = -1;
        _count = 0;
    }

    /// <inheritdoc/>
    public override IntSet Copy() => new IntRangeSet
    {
        _startPoints = (int[])_startPoints.Clone(),
        _endPoints = (int[])_endPoints.Clone(),
        _used = _used,
        _count = _count,
    };

    /// <inheritdoc/>
    public override IntSet MutableCopy() => Copy();

    /// <summary>False, as the Java says, though <see cref="Add"/> and <see cref="AddRange"/> change it.</summary>
    public override bool IsMutable => false;

    /// <inheritdoc/>
    public override int Size => _count;

    /// <inheritdoc/>
    public override bool IsEmpty => _count == 0;

    /// <inheritdoc/>
    public override bool Contains(int value)
    {
        if (_used == 0)
        {
            return false;
        }
        if (value > _endPoints[_used - 1])
        {
            return false;
        }
        if (value < _startPoints[0])
        {
            return false;
        }
        var i = 0;
        var j = _used;
        do
        {
            var mid = i + ((j - i) / 2);
            if (_endPoints[mid] < value)
            {
                i = Math.Max(mid, i + 1);
            }
            else if (_startPoints[mid] > value)
            {
                j = Math.Min(mid, j - 1);
            }
            else
            {
                return true;
            }
        }
        while (i != j);
        return false;
    }

    /// <summary>Throws, as in the Java.</summary>
    public override bool Remove(int value) => throw new NotSupportedException("remove");

    /// <inheritdoc/>
    public override bool Add(int value)
    {
        _hashCode = -1;
        if (_used == 0)
        {
            EnsureCapacity(1);
            _startPoints[_used - 1] = value;
            _endPoints[_used - 1] = value;
            _count++;
            return true;
        }
        if (value > _endPoints[_used - 1])
        {
            if (value == _endPoints[_used - 1] + 1)
            {
                _endPoints[_used - 1]++;
            }
            else
            {
                EnsureCapacity(_used + 1);
                _startPoints[_used - 1] = value;
                _endPoints[_used - 1] = value;
            }
            _count++;
            return true;
        }
        if (value < _startPoints[0])
        {
            if (value == _startPoints[0] - 1)
            {
                _startPoints[0]--;
            }
            else
            {
                EnsureCapacity(_used + 1);
                Array.Copy(_startPoints, 0, _startPoints, 1, _used - 1);
                Array.Copy(_endPoints, 0, _endPoints, 1, _used - 1);
                _startPoints[0] = value;
                _endPoints[0] = value;
            }
            _count++;
            return true;
        }
        var i = 0;
        var j = _used;
        do
        {
            var mid = i + ((j - i) / 2);
            if (_endPoints[mid] < value)
            {
                i = Math.Max(mid, i + 1);
            }
            else if (_startPoints[mid] > value)
            {
                j = Math.Min(mid, j - 1);
            }
            else
            {
                return false;
            }
        }
        while (i != j);
        if (i > 0 && _endPoints[i - 1] + 1 == value)
        {
            i--;
        }
        else if (i < _used - 1 && _startPoints[i + 1] - 1 == value)
        {
            i++;
        }

        if (_endPoints[i] + 1 == value)
        {
            if (value == _startPoints[i + 1] - 1)
            {
                _endPoints[i] = _endPoints[i + 1];
                Array.Copy(_startPoints, i + 2, _startPoints, i + 1, _used - i - 2);
                Array.Copy(_endPoints, i + 2, _endPoints, i + 1, _used - i - 2);
                _used--;
            }
            else
            {
                _endPoints[i]++;
            }
            _count++;
            return true;
        }
        if (_startPoints[i] - 1 == value)
        {
            if (value == _endPoints[i - 1] + 1)
            {
                _endPoints[i - 1] = _endPoints[i];
                Array.Copy(_startPoints, i + 1, _startPoints, i, _used - i - 1);
                Array.Copy(_endPoints, i + 1, _endPoints, i, _used - i - 1);
                _used--;
            }
            else
            {
                _startPoints[i]--;
            }
            _count++;
            return true;
        }
        if (value > _endPoints[i])
        {
            i++;
        }
        EnsureCapacity(_used + 1);
        Array.Copy(_startPoints, i, _startPoints, i + 1, _used - i - 1);
        Array.Copy(_endPoints, i, _endPoints, i + 1, _used - i - 1);
        _startPoints[i] = value;
        _endPoints[i] = value;
        _count++;
        return true;
    }

    private void EnsureCapacity(int n)
    {
        if (_startPoints.Length < n)
        {
            var s = new int[_startPoints.Length * 2];
            var e = new int[_startPoints.Length * 2];
            Array.Copy(_startPoints, s, _used);
            Array.Copy(_endPoints, e, _used);
            _startPoints = s;
            _endPoints = e;
        }
        _used = n;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> Members()
    {
        if (_count <= 0)
        {
            yield break;
        }
        var i = 0;
        var current = _startPoints[0];
        yield return current;
        while (current < _endPoints[_used - 1])
        {
            if (current == _endPoints[i])
            {
                current = _startPoints[++i];
            }
            else
            {
                ++current;
            }
            yield return current;
        }
    }

    /// <summary>The ranges, as "start-end," for each.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder(_used * 8);
        for (var i = 0; i < _used; i++)
        {
            sb.Append(_startPoints[i].ToString(CultureInfo.InvariantCulture)).Append('-')
              .Append(_endPoints[i].ToString(CultureInfo.InvariantCulture)).Append(',');
        }
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>A hash of the ranges (Java: <c>hashCode()</c>).</summary>
    public override int GetHashCode()
    {
        if (_hashCode == -1)
        {
            var h = 0x436a89f1;
            for (var i = 0; i < _used; i++)
            {
                h ^= _startPoints[i] + (_endPoints[i] << 3);
            }
            _hashCode = h;
        }
        return _hashCode;
    }

    /// <summary>Adds the ints from <paramref name="low"/> to <paramref name="high"/> inclusive.</summary>
    public void AddRange(int low, int high)
    {
        if (low == high)
        {
            Add(low);
            return;
        }
        _hashCode = -1;
        if (_used == 0)
        {
            EnsureCapacity(1);
            _startPoints[_used - 1] = low;
            _endPoints[_used - 1] = high;
            _count += high - low + 1;
        }
        else if (low > _endPoints[_used - 1])
        {
            if (low == _endPoints[_used - 1] + 1)
            {
                _endPoints[_used - 1] = high;
            }
            else
            {
                EnsureCapacity(_used + 1);
                _startPoints[_used - 1] = low;
                _endPoints[_used - 1] = high;
            }
            _count += high - low + 1;
        }
        else if (high < _startPoints[0])
        {
            EnsureCapacity(_used + 1);
            Array.Copy(_startPoints, 0, _startPoints, 1, _used - 1);
            Array.Copy(_endPoints, 0, _endPoints, 1, _used - 1);
            _startPoints[0] = low;
            _endPoints[0] = high;
            _count += high - low + 1;
        }
        else
        {
            for (var i = 1; i < _used; i++)
            {
                if (_startPoints[i] > high && _endPoints[i - 1] < low)
                {
                    EnsureCapacity(_used + 1);
                    Array.Copy(_startPoints, i, _startPoints, i + 1, _used - i - 1);
                    Array.Copy(_endPoints, i, _endPoints, i + 1, _used - i - 1);
                    _startPoints[i] = low;
                    _endPoints[i] = high;
                    _count += high - low + 1;
                    return;
                }
            }
            for (var i = low; i <= high; i++)
            {
                Add(i);
            }
        }
    }

    /// <summary>The start points of the ranges (the array may be longer than <see cref="NumberOfRanges"/>).</summary>
    public int[] GetStartPoints() => _startPoints;

    /// <summary>The end points of the ranges (the array may be longer than <see cref="NumberOfRanges"/>).</summary>
    public int[] GetEndPoints() => _endPoints;

    /// <summary>The number of ranges.</summary>
    public int NumberOfRanges => _used;
}
