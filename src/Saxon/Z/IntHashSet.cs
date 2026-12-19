// Ported from net/sf/saxon/z/IntHashSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Sagain.Z;

/// <summary>
/// A set of ints held in an open-addressing hash table, as in Saxon. One int, the "no data"
/// value (int.MinValue by default), can't be a member.
/// </summary>
/// <remarks>Not ported: <c>containsSome</c>, which nothing in Saxon-HE calls.</remarks>
internal sealed class IntHashSet : IntSet
{
    private const int Nbit = 30;
    private const int MaxSize = 1 << Nbit;
    private readonly int _ndv;
    private int _nmax;
    private int _size;
    private int _nlo;
    private int _nhi;
    private int _shift;
    private int _mask;
    private int[] _values = [];

    /// <summary>An empty set with room for 8 members.</summary>
    public IntHashSet()
        : this(8, int.MinValue)
    {
    }

    /// <summary>An empty set with room for <paramref name="capacity"/> members.</summary>
    public IntHashSet(int capacity)
        : this(capacity, int.MinValue)
    {
    }

    /// <summary>An empty set with a capacity and a "no data" value, which can't be a member.</summary>
    public IntHashSet(int capacity, int noDataValue)
    {
        _ndv = noDataValue;
        SetCapacity(capacity);
    }

    /// <summary>A set of the given ints.</summary>
    public static IntHashSet Of(params int[] members)
    {
        if (members is null)
        {
            throw new ArgumentNullException(nameof(members));
        }
        var set = new IntHashSet(members.Length);
        foreach (var i in members)
        {
            set.Add(i);
        }
        return set;
    }

    /// <inheritdoc/>
    public override IntSet Copy()
    {
        if (_size == 0)
        {
            return IntEmptySet.Instance;
        }
        return new IntHashSet(_size, _ndv)
        {
            _nmax = _nmax,
            _size = _size,
            _nlo = _nlo,
            _nhi = _nhi,
            _shift = _shift,
            _mask = _mask,
            _values = (int[])_values.Clone(),
        };
    }

    /// <inheritdoc/>
    public override IntSet MutableCopy() => Copy();

    /// <inheritdoc/>
    public override void Clear()
    {
        _size = 0;
        for (var i = 0; i < _nmax; ++i)
        {
            _values[i] = _ndv;
        }
    }

    /// <inheritdoc/>
    public override int Size => _size;

    /// <inheritdoc/>
    public override bool IsEmpty => _size == 0;

    /// <summary>The members, in no particular order.</summary>
    public int[] GetValues()
    {
        var index = 0;
        var values = new int[_size];
        foreach (var value in _values)
        {
            if (value != _ndv)
            {
                values[index++] = value;
            }
        }
        return values;
    }

    /// <inheritdoc/>
    public override bool Contains(int value) => _values[IndexOf(value)] != _ndv;

    /// <inheritdoc/>
    public override bool Remove(int value)
    {
        var i = IndexOf(value);
        if (_values[i] == _ndv)
        {
            return false;
        }
        --_size;
        while (true)
        {
            _values[i] = _ndv;
            var j = i;
            int r;
            do
            {
                i = (i - 1) & _mask;
                if (_values[i] == _ndv)
                {
                    return true;
                }
                r = Hash(_values[i]);
            }
            while ((i <= r && r < j) || (r < j && j < i) || (j < i && i <= r));
            _values[j] = _values[i];
        }
    }

    /// <inheritdoc/>
    public override bool Add(int value)
    {
        if (value == _ndv)
        {
            throw new ArgumentException("Can't add the 'no data' value", nameof(value));
        }
        var i = IndexOf(value);
        if (_values[i] == _ndv)
        {
            ++_size;
            _values[i] = value;
            if (_size > MaxSize)
            {
                throw new InvalidOperationException("Too many elements (> " + MaxSize + ')');
            }
            if (_nlo < _size && _size <= _nhi)
            {
                SetCapacity(_size);
            }
            return true;
        }
        return false;
    }

    private int Hash(int key) => (unchecked(1327217885 * key) >> _shift) & _mask;

    private int IndexOf(int value)
    {
        var i = Hash(value);
        while (_values[i] != _ndv)
        {
            if (_values[i] == value)
            {
                return i;
            }
            i = (i - 1) & _mask;
        }
        return i;
    }

    private void SetCapacity(int capacity)
    {
        if (capacity < _size)
        {
            capacity = _size;
        }
        int nbit, nmax;
        for (nbit = 1, nmax = 2; nmax < capacity * 4 && nmax < MaxSize; ++nbit, nmax *= 2)
        {
        }
        var nold = _nmax;
        if (nmax == nold)
        {
            return;
        }
        _nmax = nmax;
        _nlo = nmax / 4;
        _nhi = MaxSize / 4;
        _shift = 1 + Nbit - nbit;
        _mask = nmax - 1;
        _size = 0;
        var values = _values;
        _values = new int[nmax];
#if NETFRAMEWORK
        for (var k = 0; k < nmax; k++)
        {
            _values[k] = _ndv;
        }
#else
        Array.Fill(_values, _ndv);
#endif
        for (var i = 0; i < nold; ++i)
        {
            var value = values[i];
            if (value != _ndv)
            {
                ++_size;
                _values[IndexOf(value)] = value;
            }
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<int> Members()
    {
        for (var i = 0; i < _values.Length; i++)
        {
            if (_values[i] != _ndv)
            {
                yield return _values[i];
            }
        }
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>A hash of the members (Java: <c>hashCode()</c>).</summary>
    public override int GetHashCode()
    {
        var h = 936247625;
        foreach (var v in Members())
        {
            h += v;
        }
        return h;
    }

    /// <summary>The members separated by spaces.</summary>
    public override string ToString() => Stringify(Members());

    /// <summary>Ints separated by spaces.</summary>
    public static string Stringify(IEnumerable<int> ints)
    {
        if (ints is null)
        {
            throw new ArgumentNullException(nameof(ints));
        }
        var sb = new StringBuilder(100);
        foreach (var i in ints)
        {
            if (sb.Length != 0)
            {
                sb.Append(' ');
            }
            sb.Append(i.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
