// Ported from net/sf/saxon/om/PrefixPool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A two-way mapping between namespace prefixes and small integer prefix codes, local to one
/// document (the tiny tree uses it). Not thread-safe, as in the Java.
/// </summary>
public class PrefixPool
{
    private const int Limit = 2047;

    private string[] _prefixes = new string[8];
    private int _used;
    private Dictionary<string, int>? _index;

    /// <summary>A pool holding only the empty prefix, with code 0.</summary>
    public PrefixPool()
    {
        _prefixes[0] = string.Empty;
        _used = 1;
    }

    /// <summary>The code for a prefix, allocating one if necessary; "" is always 0.</summary>
    /// <exception cref="InvalidOperationException">The document has more than 2046 prefixes.</exception>
    public int ObtainPrefixCode(string prefix)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (prefix.Length == 0)
        {
            return 0;
        }
        // Make an index once it's worth having.
        if (_index is null && _used > 8)
        {
            MakeIndex();
        }
        if (_index is not null)
        {
            if (_index.TryGetValue(prefix, out var existing))
            {
                return existing;
            }
        }
        else
        {
            for (var i = 0; i < _used; i++)
            {
                if (_prefixes[i] == prefix)
                {
                    return i;
                }
            }
        }
        var code = _used++;
        if (_used > Limit)
        {
            throw new InvalidOperationException("Too many namespace prefixes - limit is " + Limit + " per document");
        }
        if (_used >= _prefixes.Length)
        {
            Array.Resize(ref _prefixes, _used * 2);
        }
        _prefixes[code] = prefix;
        _index?.Add(prefix, code);
        return code;
    }

    private void MakeIndex()
    {
        _index = new Dictionary<string, int>(_used, StringComparer.Ordinal);
        for (var i = 0; i < _used; i++)
        {
            _index[_prefixes[i]] = i;
        }
    }

    /// <summary>The prefix for a code that has been allocated.</summary>
    /// <exception cref="ArgumentException">The code hasn't been allocated.</exception>
    public string GetPrefix(int code)
    {
        if (code >= 0 && code < _used)
        {
            return _prefixes[code];
        }
        throw new ArgumentException("Unknown prefix code " + code);
    }

    /// <summary>
    /// Frees unused space, assuming no more prefixes will be added and later lookups will be
    /// from code to prefix.
    /// </summary>
    public void Condense()
    {
        Array.Resize(ref _prefixes, _used);
        _index = null;
    }
}
