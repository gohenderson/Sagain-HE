// Ported from net/sf/saxon/serialize/HTMLTagHashSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Serialize;

/// <summary>
/// A set of HTML tag or attribute names, matched as Java's <c>String.equalsIgnoreCase</c>
/// matches them, in a fixed-size open-addressed table.
/// </summary>
/// <remarks>The table must be bigger than the number of names put in it.</remarks>
public class HtmlTagHashSet
{
    private readonly string?[] _strings;
    private readonly int _size;

    /// <summary>An empty set.</summary>
    /// <param name="size">The size of the table, which must be more than the number of names.</param>
    public HtmlTagHashSet(int size)
    {
        _strings = new string?[size];
        _size = size;
    }

    /// <summary>Adds a name (once, ignoring case).</summary>
    /// <param name="s">The name.</param>
    public void Add(string s)
    {
        var hash = (HashCode(s) & 0x7fffffff) % _size;
        while (true)
        {
            var existing = _strings[hash];
            if (existing is null)
            {
                _strings[hash] = s;
                return;
            }
            if (JavaEqualsIgnoreCase(existing, s))
            {
                return;
            }
            hash = (hash + 1) % _size;
        }
    }

    /// <summary>Whether the set holds the name, ignoring case.</summary>
    /// <param name="s">The name.</param>
    public bool Contains(string s)
    {
        var hash = (HashCode(s) & 0x7fffffff) % _size;
        while (true)
        {
            var existing = _strings[hash];
            if (existing is null)
            {
                return false;
            }
            if (JavaEqualsIgnoreCase(existing, s))
            {
                return true;
            }
            hash = (hash + 1) % _size;
        }
    }

    private static int HashCode(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var hash = 0;
        var limit = Math.Min(s.Length, 24);
        for (var i = 0; i < limit; i++)
        {
            hash = (hash << 1) + (s[i] & 0xdf);
        }
        return hash;
    }

    /// <summary>Java's <c>String.equalsIgnoreCase</c>: the same length, and each pair of UTF-16 code
    /// units equal, or equal in upper case, or equal in lower case.</summary>
    /// <param name="a">One string.</param>
    /// <param name="b">The other.</param>
    internal static bool JavaEqualsIgnoreCase(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (var i = 0; i < a.Length; i++)
        {
            var c1 = a[i];
            var c2 = b[i];
            if (c1 == c2)
            {
                continue;
            }
            var u1 = char.ToUpperInvariant(c1);
            var u2 = char.ToUpperInvariant(c2);
            if (u1 == u2 || char.ToLowerInvariant(u1) == char.ToLowerInvariant(u2))
            {
                continue;
            }
            return false;
        }
        return true;
    }
}
