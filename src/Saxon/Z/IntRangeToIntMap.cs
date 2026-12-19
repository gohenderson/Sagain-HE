// Ported from net/sf/saxon/z/IntRangeToIntMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Sagain.Z;

/// <summary>
/// A map from ranges of ints to int values, held as sorted arrays of ranges. Ranges must be added
/// in ascending order.
/// </summary>
/// <remarks>
/// Not ported yet: Java's <c>IntToIntMap</c> interface (this is its only implementation) and
/// the constructor from arrays of start and end points (which leaves the values unset). Java's
/// <c>put</c> and <c>remove</c>, which only throw, are left out.
/// </remarks>
internal class IntRangeToIntMap
{
    private int[] _startPoints;
    private int[] _endPoints;
    private int[] _values;
    private int _used;

    /// <summary>Creates an empty map with the given initial capacity (in ranges).</summary>
    public IntRangeToIntMap(int capacity)
    {
        _startPoints = new int[capacity];
        _endPoints = new int[capacity];
        _values = new int[capacity];
    }

    /// <summary>The value <see cref="Get"/> returns for an int in no range; int.MinValue by default.</summary>
    public int DefaultValue { get; set; } = int.MinValue;

    /// <summary>Removes every entry.</summary>
    public void Clear()
    {
        _startPoints = new int[4];
        _endPoints = new int[4];
        _values = new int[4];
        _used = 0;
        // The Java leaves the count as it was (SAXON-BUGS.md, 131).
        Count = 0;
    }

    /// <summary>The number of ints in all the ranges.</summary>
    public int Count { get; private set; }

    /// <summary>Whether the map is empty.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Whether an int is in one of the ranges.</summary>
    public bool Contains(int value) => IndexOf(value) >= 0;

    /// <summary>The value for the range holding an int, or <see cref="DefaultValue"/> if none does.</summary>
    public int Get(int value)
    {
        var i = IndexOf(value);
        return i >= 0 ? _values[i] : DefaultValue;
    }

    // Binary search for the range holding the value, as in the Java.
    private int IndexOf(int value)
    {
        if (_used == 0 || value > _endPoints[_used - 1] || value < _startPoints[0])
        {
            return -1;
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
                return mid;
            }
        }
        while (i != j);
        return -1;
    }

    /// <summary>Adds a range and its value. Ranges must be added in ascending order.</summary>
    public void AddEntry(int start, int end, int value)
    {
        EnsureCapacity(_used + 1);
        _startPoints[_used] = start;
        _endPoints[_used] = end;
        _values[_used] = value;
        _used++;
        Count += end - start + 1;
    }

    private void EnsureCapacity(int n)
    {
        if (_startPoints.Length < n)
        {
            var size = Math.Max(_startPoints.Length * 2, n);
            Array.Resize(ref _startPoints, size);
            Array.Resize(ref _endPoints, size);
            Array.Resize(ref _values, size);
        }
    }

    /// <summary>The ranges, as <c>start-end:value,</c> for each.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder(_used * 8);
        for (var i = 0; i < _used; i++)
        {
            sb.Append(_startPoints[i].ToString(CultureInfo.InvariantCulture)).Append('-')
                .Append(_endPoints[i].ToString(CultureInfo.InvariantCulture)).Append(':')
                .Append(_values[i].ToString(CultureInfo.InvariantCulture)).Append(',');
        }
        return sb.ToString();
    }

    /// <summary>
    /// The keys: every int in the ranges, in ascending order. (Java <c>keyIterator()</c>, which
    /// also gives 0 for each unused slot in its arrays: SAXON-BUGS.md, 156.)
    /// </summary>
    public IEnumerable<int> Keys()
    {
        var starts = new int[_used];
        var ends = new int[_used];
        Array.Copy(_startPoints, starts, _used);
        Array.Copy(_endPoints, ends, _used);
        return new IntRangeSet(starts, ends).Members();
    }

    /// <summary>The start points of the ranges in use.</summary>
    public IReadOnlyList<int> StartPoints => new ArraySegment<int>(_startPoints, 0, _used);

    /// <summary>The end points of the ranges in use.</summary>
    public IReadOnlyList<int> EndPoints => new ArraySegment<int>(_endPoints, 0, _used);

    /// <summary>The number of ranges in use.</summary>
    public int NumberOfRanges => _used;
}
