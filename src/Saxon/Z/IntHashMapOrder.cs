// Ported from net/sf/saxon/z/IntHashMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Z;

/// <summary>
/// The order in which the Java's <c>IntHashMap</c> would give back its keys.
/// </summary>
/// <remarks>The port uses <see cref="Dictionary{TKey, TValue}"/> for <c>IntHashMap</c>
/// (ARCHITECTURE.md, z). Where the order shows, in explain output or in the slots given to
/// variables, this replays the Java's open-addressed table (its hash, probing and growth, for a
/// map that only has keys added) so that the order is the Java's.</remarks>
internal static class IntHashMapOrder
{
    private const int NBit = 30;
    private const int NMax = 1 << NBit;

    /// <summary>The entries, in the Java's iteration order.</summary>
    /// <param name="entries">The entries, in the order they were first put.</param>
    /// <param name="capacity">The capacity the Java's map was made with.</param>
    /// <param name="factor">The Java's load factor (0.25 unless the constructor gave another).</param>
    /// <returns>The entries, reordered.</returns>
    public static IEnumerable<KeyValuePair<int, T>> Order<T>(IEnumerable<KeyValuePair<int, T>> entries, int capacity, double factor = 0.25)
    {
        if (entries is null)
        {
            throw new ArgumentNullException(nameof(entries));
        }
        var table = new Table(capacity, factor);
        var values = new Dictionary<int, T>();
        foreach (var e in entries)
        {
            if (!values.ContainsKey(e.Key))
            {
                table.Put(e.Key);
            }
            values[e.Key] = e.Value;
        }
        foreach (var key in table.Keys())
        {
            yield return new KeyValuePair<int, T>(key, values[key]);
        }
    }

    private sealed class Table
    {
        private readonly double _factor;
        private int _nmax;
        private int _n;
        private int _nlo;
        private int _nhi;
        private int _shift;
        private int _mask;
        private int[] _key = [];
        private bool[] _used = [];

        public Table(int capacity, double factor)
        {
            _factor = factor;
            SetCapacity(capacity);
        }

        private int Hash(int key) => (unchecked(1327217885 * key) >> _shift) & _mask;

        private int IndexOf(int key)
        {
            var i = Hash(key);
            while (_used[i])
            {
                if (_key[i] == key)
                {
                    return i;
                }
                i = (i - 1) & _mask;
            }
            return i;
        }

        public void Put(int key)
        {
            var i = IndexOf(key);
            if (!_used[i])
            {
                _key[i] = key;
                _used[i] = true;
                ++_n;
                if (_nlo < _n && _n <= _nhi)
                {
                    SetCapacity(_n);
                }
            }
        }

        private void SetCapacity(int capacity)
        {
            if (capacity < _n)
            {
                capacity = _n;
            }
            var factor = _factor < 0.01 ? 0.01 : _factor > 0.99 ? 0.99 : _factor;
            int nbit, nmax;
            for (nbit = 1, nmax = 2; nmax * factor < capacity && nmax < NMax; ++nbit, nmax *= 2)
            {
            }
            var nold = _nmax;
            if (nmax == nold)
            {
                return;
            }
            _nmax = nmax;
            _nlo = (int)(nmax * factor);
            _nhi = (int)(NMax * factor);
            _shift = 1 + NBit - nbit;
            _mask = nmax - 1;
            var key = _key;
            var used = _used;
            _n = 0;
            _key = new int[nmax];
            _used = new bool[nmax];
            for (var i = 0; i < nold; ++i)
            {
                if (used[i])
                {
                    Put(key[i]);
                }
            }
        }

        public IEnumerable<int> Keys()
        {
            for (var i = 0; i < _key.Length; i++)
            {
                if (_used[i])
                {
                    yield return _key[i];
                }
            }
        }
    }
}
