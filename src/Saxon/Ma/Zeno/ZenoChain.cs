// Ported from net/sf/saxon/ma/zeno/ZenoChain.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;

namespace Saxon.Ma.Zeno;

/// <summary>
/// An immutable list held as a chain of segments whose sizes grow towards the start, like
/// <see cref="Str.ZenoString"/>: adding at either end, reading by position, taking a sublist
/// and concatenating are all cheap. Every change returns a new chain and leaves this one as it
/// was. (Java <c>ZenoChain</c>.)
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public class ZenoChain<T> : IEnumerable<T>
{
    // The segments are never changed once a chain holds them, so chains share them.
    private readonly List<List<T>> _masterList;

    /// <summary>An empty chain.</summary>
    public ZenoChain()
    {
        _masterList = new List<List<T>>(8);
    }

    private ZenoChain(List<List<T>> masterList)
    {
        _masterList = masterList;
    }

    /// <summary>A chain with an item added at the end.</summary>
    public ZenoChain<T> Add(T item)
    {
        var masterList2 = new List<List<T>>(_masterList);
        if (masterList2.Count == 0)
        {
            var newSegment = new List<T>(32) { item };
            masterList2.Add(newSegment);
            return new ZenoChain<T>(masterList2);
        }
        var threshold = 32;
        var index = masterList2.Count - 1;
        var segment = masterList2[index];
        if (segment.Count < threshold)
        {
            var segment2 = new List<T>(32);
            segment2.AddRange(segment);
            segment2.Add(item);
            masterList2[index] = segment2;
            return new ZenoChain<T>(masterList2);
        }
        while (true)
        {
            index--;
            threshold *= 2;
            if (index < 0)
            {
                masterList2.Add([item]);
                return new ZenoChain<T>(masterList2);
            }
            var priorSegment = masterList2[index];
            if (priorSegment.Count + segment.Count <= threshold)
            {
                var combinedSegment = new List<T>(priorSegment.Count + segment.Count);
                combinedSegment.AddRange(priorSegment);
                combinedSegment.AddRange(segment);
                masterList2[index] = combinedSegment;
                masterList2.RemoveAt(index + 1);
                masterList2.Add([item]);
                return new ZenoChain<T>(masterList2);
            }
            segment = priorSegment;
        }
    }

    /// <summary>A chain with an item added at the start.</summary>
    public ZenoChain<T> Prepend(T item)
    {
        var masterList2 = new List<List<T>>(_masterList);
        if (masterList2.Count == 0)
        {
            return Add(item);
        }
        var threshold = 32;
        var index = 0;
        var segment = masterList2[index];
        if (segment.Count < threshold)
        {
            var segment2 = new List<T>(32) { item };
            segment2.AddRange(segment);
            masterList2[index] = segment2;
            return new ZenoChain<T>(masterList2);
        }
        while (true)
        {
            index++;
            threshold *= 2;
            if (index >= masterList2.Count)
            {
                masterList2.Insert(0, [item]);
                return new ZenoChain<T>(masterList2);
            }
            var nextSegment = masterList2[index];
            if (nextSegment.Count + segment.Count <= threshold)
            {
                var combinedSegment = new List<T>();
                combinedSegment.AddRange(segment);
                combinedSegment.AddRange(nextSegment);
                masterList2[index] = combinedSegment;
                masterList2.RemoveAt(index - 1);
                masterList2.Insert(0, [item]);
                return new ZenoChain<T>(masterList2);
            }
            segment = nextSegment;
        }
    }

    /// <summary>A chain with items added at the end, in order.</summary>
    public ZenoChain<T> AddAll(IEnumerable<T> items)
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }
        var result = this;
        foreach (var item in items)
        {
            result = result.Add(item);
        }
        return result;
    }

    /// <summary>This chain followed by another.</summary>
    public ZenoChain<T> Concat(ZenoChain<T> other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var newMaster = new List<List<T>>(_masterList.Count + other._masterList.Count);
        newMaster.AddRange(_masterList);
        newMaster.AddRange(other._masterList);
        return new ZenoChain<T>(newMaster).Reorganize();
    }

    /// <summary>A chain with the item at position <paramref name="n"/> (from 0) replaced.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There's no item at that position.</exception>
    public ZenoChain<T> Replace(int n, T value)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is negative");
        }
        var offset = 0;
        var masterList2 = new List<List<T>>(_masterList.Count);
        var done = false;
        foreach (var segment in _masterList)
        {
            if (offset + segment.Count > n && !done)
            {
                var replacementSegment = new List<T>(segment.Count);
                replacementSegment.AddRange(segment.GetRange(0, n - offset));
                replacementSegment.Add(value);
                replacementSegment.AddRange(segment.GetRange(n - offset + 1, segment.Count - (n - offset + 1)));
                masterList2.Add(replacementSegment);
                done = true;
            }
            else
            {
                masterList2.Add(segment);
            }
            offset += segment.Count;
        }
        if (!done)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is too large");
        }
        return new ZenoChain<T>(masterList2);
    }

    /// <summary>A chain without the item at position <paramref name="n"/> (from 0).</summary>
    /// <exception cref="ArgumentOutOfRangeException">There's no item at that position.</exception>
    public ZenoChain<T> Remove(int n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is negative");
        }
        var offset = 0;
        var masterList2 = new List<List<T>>(_masterList.Count);
        var done = false;
        foreach (var segment in _masterList)
        {
            if (offset + segment.Count > n && !done)
            {
                if (segment.Count > 1)
                {
                    var replacementSegment = new List<T>(segment.Count - 1);
                    replacementSegment.AddRange(segment.GetRange(0, n - offset));
                    replacementSegment.AddRange(segment.GetRange(n - offset + 1, segment.Count - (n - offset + 1)));
                    masterList2.Add(replacementSegment);
                }
                done = true;
            }
            else
            {
                masterList2.Add(segment);
            }
            offset += segment.Count;
        }
        if (!done)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is too large");
        }
        return new ZenoChain<T>(masterList2);
    }

    /// <summary>A chain with an item inserted at position <paramref name="n"/> (from 0; the size to add at the end).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The position is negative or past the end.</exception>
    public ZenoChain<T> Insert(int n, T value)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is negative");
        }
        if (n == 0)
        {
            return Prepend(value);
        }
        var length = Count;
        if (n == length)
        {
            return Add(value);
        }
        if (n > length)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is too large");
        }
        var offset = 0;
        var masterList2 = new List<List<T>>(_masterList.Count);
        var done = false;
        foreach (var segment in _masterList)
        {
            if (offset + segment.Count > n && !done)
            {
                var replacementSegment = new List<T>(segment.Count + 1);
                replacementSegment.AddRange(segment.GetRange(0, n - offset));
                replacementSegment.Add(value);
                replacementSegment.AddRange(segment.GetRange(n - offset, segment.Count - (n - offset)));
                masterList2.Add(replacementSegment);
                done = true;
            }
            else
            {
                masterList2.Add(segment);
            }
            offset += segment.Count;
        }
        if (!done)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is too large");
        }
        return new ZenoChain<T>(masterList2);
    }

    // Merges each segment no bigger than both its neighbours into the one before it. It changes
    // the master list, which only Concat calls it on, and which no other chain holds yet.
    private ZenoChain<T> Reorganize()
    {
        for (var i = _masterList.Count - 2; i >= 1; i--)
        {
            var priorSize = _masterList[i - 1].Count;
            var segSize = _masterList[i].Count;
            var nextSize = _masterList[i + 1].Count;
            if (segSize <= priorSize && segSize <= nextSize)
            {
                var combinedSegment = new List<T>(priorSize + segSize);
                combinedSegment.AddRange(_masterList[i - 1]);
                combinedSegment.AddRange(_masterList[i]);
                _masterList[i - 1] = combinedSegment;
                _masterList.RemoveAt(i);
            }
        }
        return new ZenoChain<T>(_masterList);
    }

    /// <summary>The item at position <paramref name="n"/> (Java <c>get</c>), from 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There's no item at that position.</exception>
    public T this[int n]
    {
        get
        {
            if (n < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is negative");
            }
            var offset = 0;
            foreach (var segment in _masterList)
            {
                if (offset + segment.Count > n)
                {
                    return segment[n - offset];
                }
                offset += segment.Count;
            }
            throw new ArgumentOutOfRangeException(nameof(n), "Index " + n + " is too large");
        }
    }

    /// <summary>
    /// The items from <paramref name="start"/> up to (not including) <paramref name="end"/>,
    /// counting from 0, as a chain (Java <c>subList</c>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The positions are out of range.</exception>
    public ZenoChain<T> SubList(int start, int end)
    {
        if (start < 0 || start > end)
        {
            throw new ArgumentOutOfRangeException(nameof(start), "start position for subList is out of range");
        }
        var newMaster = new List<List<T>>();
        var offset = 0;
        var remainingLength = end - start;
        var active = false;
        foreach (var segment in _masterList)
        {
            if (active)
            {
                if (remainingLength > segment.Count)
                {
                    remainingLength -= segment.Count;
                    newMaster.Add(segment);
                }
                else
                {
                    newMaster.Add(segment.GetRange(0, remainingLength));
                    return new ZenoChain<T>(newMaster);
                }
            }
            else if (offset + segment.Count > start)
            {
                var localStart = start - offset;
                if (remainingLength > segment.Count - localStart)
                {
                    if (start == 1 && segment.Count > 128)
                    {
                        newMaster.Add(segment.GetRange(localStart, 64));
                        newMaster.Add(segment.GetRange(localStart + 64, segment.Count - (localStart + 64)));
                    }
                    else
                    {
                        newMaster.Add(segment.GetRange(localStart, segment.Count - localStart));
                    }
                    remainingLength -= segment.Count - localStart;
                    active = true;
                }
                else
                {
                    newMaster.Add(segment.GetRange(localStart, remainingLength));
                    return new ZenoChain<T>(newMaster);
                }
            }
            else if (remainingLength == 0)
            {
                break;
            }
            offset += segment.Count;
        }
        if (remainingLength > 0)
        {
            throw new ArgumentOutOfRangeException(nameof(end), "end position for subList is out of range");
        }
        return new ZenoChain<T>(newMaster);
    }

    /// <summary>The number of items (Java <c>size()</c>).</summary>
    public int Count
    {
        get
        {
            var total = 0;
            foreach (var segment in _masterList)
            {
                total += segment.Count;
            }
            return total;
        }
    }

    /// <summary>Whether the chain has no items.</summary>
    public bool IsEmpty => _masterList.Count == 0 || (_masterList.Count == 1 && _masterList[0].Count == 0);

    /// <summary>Whether the chain has exactly one item.</summary>
    public bool IsSingleton => _masterList.Count == 1 && _masterList[0].Count == 1;

    /// <summary>An enumerator over the items (Java <c>iterator()</c>).</summary>
    public ZenoChainIterator<T> GetEnumerator() => new(_masterList);

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The items, each segment in parentheses, such as "(a,b)(c)".</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var segment in _masterList)
        {
            sb.Append('(');
            foreach (var item in segment)
            {
                sb.Append(item).Append(',');
            }
            sb[sb.Length - 1] = ')';
        }
        return sb.ToString();
    }

    /// <summary>The segments' sizes, such as "(64,32,1)", for diagnostics (")" for an empty chain, as in the Java).</summary>
    public string ShowMetrics()
    {
        var sb = new StringBuilder();
        sb.Append('(');
        foreach (var segment in _masterList)
        {
            sb.Append(segment.Count).Append(',');
        }
        sb[sb.Length - 1] = ')';
        return sb.ToString();
    }
}
