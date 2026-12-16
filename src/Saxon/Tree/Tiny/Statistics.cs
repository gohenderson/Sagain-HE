// Ported from net/sf/saxon/tree/tiny/Statistics.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The sizes of the last ten tiny trees of a family, so that a new tree can be given arrays of
/// about the right size to start with. (Java <c>Statistics</c>.)
/// </summary>
/// <remarks>
/// As in the Java, the "average" of the last ten values is their bitwise "or", which is
/// usually a little above their maximum; and the number of characters recorded is at least
/// 65,536, while a new tree starts with at most 65,536.
/// </remarks>
internal class Statistics
{
    private readonly object _lock = new();
    private readonly int[] _last10Nodes = new int[10];
    private readonly int[] _last10Attributes = new int[10];
    private readonly int[] _last10Namespaces = new int[10];
    private readonly int[] _last10Characters = new int[10];
    private int _treesCreated;

    /// <summary>Statistics starting from 4,000 nodes, 100 attributes, 20 namespaces and 4,000 characters.</summary>
    public Statistics()
        : this(4000, 100, 20, 4000)
    {
    }

    /// <summary>Statistics starting from given sizes.</summary>
    /// <param name="nodes">The number of nodes.</param>
    /// <param name="atts">The number of attributes.</param>
    /// <param name="namespaces">The number of namespace maps.</param>
    /// <param name="chars">The number of characters.</param>
    public Statistics(int nodes, int atts, int namespaces, int chars)
    {
        Fill(_last10Nodes, nodes);
        Fill(_last10Attributes, atts);
        Fill(_last10Namespaces, namespaces);
        Fill(_last10Characters, chars);
    }

    private static void Fill(int[] array, int value)
    {
        for (var i = 0; i < array.Length; i++)
        {
            array[i] = value;
        }
    }

    private static int GetUpperBound(int[] last10)
    {
        var bits = 0;
        for (var i = 0; i < 10; i++)
        {
            bits |= last10[i];
        }
        return bits;
    }

    /// <summary>The number of nodes to allow for.</summary>
    public int AverageNodes => GetUpperBound(_last10Nodes);

    /// <summary>The number of attributes to allow for.</summary>
    public int AverageAttributes => GetUpperBound(_last10Attributes);

    /// <summary>The number of namespace maps to allow for.</summary>
    public int AverageNamespaces => GetUpperBound(_last10Namespaces);

    /// <summary>The number of characters to allow for.</summary>
    public int AverageCharacters => GetUpperBound(_last10Characters);

    /// <summary>Records the size of a tree just built.</summary>
    /// <param name="numberOfNodes">Its number of nodes.</param>
    /// <param name="numberOfAttributes">Its number of attributes.</param>
    /// <param name="numberOfNamespaces">Its number of namespace maps.</param>
    /// <param name="textBuffer">Its text.</param>
    public void UpdateStatistics(int numberOfNodes, int numberOfAttributes, int numberOfNamespaces, LargeTextBuffer textBuffer)
    {
        if (textBuffer is null)
        {
            throw new ArgumentNullException(nameof(textBuffer));
        }
        lock (_lock)
        {
            var n0 = _treesCreated;
            if (n0 < 1000000)
            {
                // it should have stabilized by then, and we don't want to overflow
                var n = _treesCreated++ % 10;
                _last10Nodes[n] = numberOfNodes;
                _last10Attributes[n] = numberOfAttributes;
                _last10Namespaces[n] = numberOfNamespaces;
                _last10Characters[n] = Math.Max(textBuffer.Length, 65536);
            }
        }
    }

    /// <summary>The number of trees recorded and the sizes to allow for, for diagnostics.</summary>
    public override string ToString() =>
        _treesCreated + "(" + AverageNodes + "," + AverageAttributes + "," + AverageNamespaces + "," + AverageCharacters + ")";
}
