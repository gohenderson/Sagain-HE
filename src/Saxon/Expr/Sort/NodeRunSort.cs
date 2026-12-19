// New in the port: the sort behind DocumentOrderIterator. The Java sorts with List.sort, whose
// merge sort takes advantage of runs already in order; .NET's List.Sort is an introsort that
// doesn't, so this sort does, and drops duplicate nodes as it goes.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>
/// Sorts nodes into document order and drops duplicates, in time that depends on how far the
/// input is from being in order.
/// </summary>
/// <remarks>
/// <para>
/// The nodes a path expression gives before it is sorted are mostly runs already in document
/// order (the result of a step for one context node, a reverse axis reversed), often
/// overlapping: <c>$items/preceding::x</c> gives, for each item, all the <c>x</c> before it.
/// The sort finds those runs (reversing any that are strictly descending), then merges them in
/// pairs until one is left. A merge drops a node found in both runs, and when one run keeps
/// winning it finds how many of its nodes come next by an exponential search rather than one
/// comparison at a time. So input in order takes n - 1 comparisons, and overlapping runs merge
/// in time near the size of their union.
/// </para>
/// <para>
/// Nodes that compare equal are the same node (the comparers of document order compare by
/// identity), so dropping one of two equal nodes changes nothing; the order of distinct nodes
/// is the comparer's, as with any sort.
/// </para>
/// </remarks>
internal static class NodeRunSort
{
    // A run that wins this many times in a row is searched for its next block.
    private const int MinGallop = 7;

    /// <summary>Sorts the nodes and drops duplicates.</summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="comparer">The order: nodes that compare equal must be the same node.</param>
    /// <returns>The distinct nodes, in order.</returns>
    public static List<IGNode> SortDistinct(List<IGNode> nodes, IComparer<IGNode> comparer)
    {
        if (nodes is null)
        {
            throw new ArgumentNullException(nameof(nodes));
        }
        if (comparer is null)
        {
            throw new ArgumentNullException(nameof(comparer));
        }
        if (nodes.Count < 2)
        {
            return nodes;
        }
        var src = nodes.ToArray();
        var starts = new List<int>();
        var total = FindRuns(src, starts, comparer);
        if (starts.Count > 1)
        {
            var dst = new IGNode[total];
            var newStarts = new List<int>();
            while (starts.Count > 1)
            {
                newStarts.Clear();
                var d = 0;
                for (var r = 0; r < starts.Count; r += 2)
                {
                    newStarts.Add(d);
                    var aLo = starts[r];
                    var aHi = r + 1 < starts.Count ? starts[r + 1] : total;
                    if (r + 1 == starts.Count)
                    {
                        Array.Copy(src, aLo, dst, d, aHi - aLo);
                        d += aHi - aLo;
                    }
                    else
                    {
                        var bHi = r + 2 < starts.Count ? starts[r + 2] : total;
                        d = Merge(src, aLo, aHi, aHi, bHi, dst, d, comparer);
                    }
                }
                total = d;
                (src, dst) = (dst, src);
                (starts, newStarts) = (newStarts, starts);
            }
        }
        var result = new List<IGNode>(total);
        for (var i = 0; i < total; i++)
        {
            result.Add(src[i]);
        }
        return result;
    }

    // Splits the nodes into runs in order, in place, dropping a node equal to the one before it
    // and reversing a run that strictly descends. Adds each run's start to starts, and returns
    // the number of nodes kept, which the runs fill from 0.
    private static int FindRuns(IGNode[] a, List<int> starts, IComparer<IGNode> comparer)
    {
        var n = a.Length;
        var w = 0;
        var i = 0;
        while (i < n)
        {
            starts.Add(w);
            var runStart = w;
            a[w++] = a[i++];
            if (i == n)
            {
                break;
            }
            var c = comparer.Compare(a[i], a[w - 1]);
            if (c < 0)
            {
                a[w++] = a[i++];
                while (i < n && comparer.Compare(a[i], a[w - 1]) < 0)
                {
                    a[w++] = a[i++];
                }
                Array.Reverse(a, runStart, w - runStart);
                continue;
            }
            while (true)
            {
                if (c > 0)
                {
                    a[w++] = a[i];
                }
                else if (c < 0)
                {
                    break;
                }
                i++;
                if (i == n)
                {
                    break;
                }
                c = comparer.Compare(a[i], a[w - 1]);
            }
        }
        return w;
    }

    // Merges src[aLo, aHi) and src[bLo, bHi), each in order with no duplicates, into dst from d,
    // dropping a node in both; returns the end of what it wrote.
    private static int Merge(IGNode[] src, int aLo, int aHi, int bLo, int bHi, IGNode[] dst, int d, IComparer<IGNode> comparer)
    {
        var last = comparer.Compare(src[aHi - 1], src[bLo]);
        if (last <= 0)
        {
            Array.Copy(src, aLo, dst, d, aHi - aLo);
            d += aHi - aLo;
            var from = last == 0 ? bLo + 1 : bLo;
            Array.Copy(src, from, dst, d, bHi - from);
            return d + bHi - from;
        }
        if (comparer.Compare(src[bHi - 1], src[aLo]) < 0)
        {
            Array.Copy(src, bLo, dst, d, bHi - bLo);
            d += bHi - bLo;
            Array.Copy(src, aLo, dst, d, aHi - aLo);
            return d + aHi - aLo;
        }
        int i = aLo, j = bLo, winsA = 0, winsB = 0;
        while (i < aHi && j < bHi)
        {
            var c = comparer.Compare(src[i], src[j]);
            if (c < 0)
            {
                dst[d++] = src[i++];
                winsB = 0;
                if (++winsA >= MinGallop && i < aHi)
                {
                    var k = FirstNotBefore(src[j], src, i, aHi, comparer);
                    Array.Copy(src, i, dst, d, k - i);
                    d += k - i;
                    i = k;
                    winsA = 0;
                }
            }
            else if (c > 0)
            {
                dst[d++] = src[j++];
                winsA = 0;
                if (++winsB >= MinGallop && j < bHi)
                {
                    var k = FirstNotBefore(src[i], src, j, bHi, comparer);
                    Array.Copy(src, j, dst, d, k - j);
                    d += k - j;
                    j = k;
                    winsB = 0;
                }
            }
            else
            {
                dst[d++] = src[i++];
                j++;
                winsA = 0;
                winsB = 0;
            }
        }
        Array.Copy(src, i, dst, d, aHi - i);
        d += aHi - i;
        Array.Copy(src, j, dst, d, bHi - j);
        return d + bHi - j;
    }

    // The first index in [lo, hi) of a node not before key (hi if there is none), found by
    // trying lo, lo + 1, lo + 3, lo + 7, ... and then a binary search.
    private static int FirstNotBefore(IGNode key, IGNode[] a, int lo, int hi, IComparer<IGNode> comparer)
    {
        var lastOfs = 0;
        var ofs = 1;
        while (lo + ofs - 1 < hi && comparer.Compare(a[lo + ofs - 1], key) < 0)
        {
            lastOfs = ofs;
            ofs = ofs * 2;
        }
        var left = lo + lastOfs;
        var right = Math.Min(lo + ofs - 1, hi);
        while (left < right)
        {
            var mid = (left + right) >>> 1;
            if (comparer.Compare(a[mid], key) < 0)
            {
                left = mid + 1;
            }
            else
            {
                right = mid;
            }
        }
        return left;
    }
}
