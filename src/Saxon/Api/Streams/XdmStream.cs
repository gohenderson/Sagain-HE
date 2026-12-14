// Ported from net/sf/saxon/s9api/streams/XdmStream.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Api.Streams;

/// <summary>
/// A sequence of items read one at a time, with operations for XDM values: selecting with
/// steps, and getting the result as a value, a list, a single node or atomic value, or a string.
/// </summary>
/// <remarks>
/// The Java's <c>XdmStream</c> wraps a <c>java.util.stream.Stream</c> and has its operations;
/// here it is an <see cref="IEnumerable{T}"/>. The operations that give an <c>XdmStream</c> in
/// the Java are kept, so that the stream's own operations can follow them: <c>filter</c>
/// (<see cref="Where"/>), <c>distinct</c>, <c>sorted</c>, <c>peek</c>, <c>limit</c> and
/// <c>skip</c>. Not ported: the rest of <c>java.util.stream.Stream</c>, which are LINQ's
/// (<c>map</c> is <c>Select</c>, <c>flatMap</c> is <c>SelectMany</c>, <c>reduce</c> is
/// <c>Aggregate</c>, <c>collect</c>, <c>toArray</c>, <c>min</c>, <c>max</c>, <c>count</c>,
/// <c>anyMatch</c>, <c>allMatch</c>, <c>noneMatch</c>, <c>findFirst</c>, <c>findAny</c>,
/// <c>forEach</c> and <c>forEachOrdered</c> have LINQ or <c>foreach</c> equivalents, and
/// <c>asIterable</c> is the stream itself), the primitive streams (<c>mapToInt</c>,
/// <c>mapToLong</c>, <c>mapToDouble</c>, <c>flatMapToInt</c>, <c>flatMapToLong</c>,
/// <c>flatMapToDouble</c>), and the parallel-stream and closing members (<c>spliterator</c>,
/// <c>isParallel</c>, <c>sequential</c>, <c>parallel</c>, <c>unordered</c>, <c>onClose</c>,
/// <c>close</c>): an <see cref="IEnumerable{T}"/> is sequential and has nothing to close. The
/// XDM-specific methods, and those of
/// <see cref="XdmCollectors"/>, are kept; where the Java returns an <c>Optional</c>, these return
/// null for none. <see cref="UntilFirstInclusive"/> and <see cref="UntilFirstExclusive"/> stop at
/// the first item that satisfies the condition, as documented; the Java's don't stop (bug 88,
/// SAXON-BUGS.md).
/// </remarks>
/// <typeparam name="T">The kind of item.</typeparam>
public class XdmStream<T> : IEnumerable<T>
    where T : XdmItem
{
    private readonly IEnumerable<T> _base;

    /// <summary>A stream of the items of a sequence.</summary>
    /// <param name="base">The items.</param>
    public XdmStream(IEnumerable<T> @base)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>A stream of one item, or none for null.</summary>
    /// <param name="input">The item, or null.</param>
    public XdmStream(T? input)
    {
        _base = input is null ? [] : [input];
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => _base.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The items that satisfy a condition. (Java <c>filter</c>.)</summary>
    /// <param name="predicate">The condition.</param>
    public XdmStream<T> Where(Func<T, bool> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return new(Filter(_base, predicate));
    }

    private static IEnumerable<T> Filter(IEnumerable<T> items, Func<T, bool> predicate)
    {
        foreach (var item in items)
        {
            if (predicate(item))
            {
                yield return item;
            }
        }
    }

    /// <summary>The items without duplicates (by <see cref="object.Equals(object)"/>), in order of
    /// their first appearance. (Java <c>distinct()</c>.)</summary>
    public XdmStream<T> Distinct() => new(DistinctItems(_base));

    private static IEnumerable<T> DistinctItems(IEnumerable<T> items)
    {
        var seen = new HashSet<T>();
        foreach (var item in items)
        {
            if (seen.Add(item))
            {
                yield return item;
            }
        }
    }

    /// <summary>The items in their natural order, which they must have
    /// (<see cref="IComparable{T}"/> or <see cref="IComparable"/>). (Java <c>sorted()</c>.)</summary>
    /// <exception cref="InvalidOperationException">The items can't be compared, when the
    /// stream is read.</exception>
    public XdmStream<T> Sorted() => Sorted(Comparer<T>.Default);

    /// <summary>The items in the order a comparer gives; equal items keep their order. (Java
    /// <c>sorted(Comparator)</c>.)</summary>
    /// <param name="comparer">The comparer.</param>
    public XdmStream<T> Sorted(IComparer<T> comparer)
    {
        if (comparer is null)
        {
            throw new ArgumentNullException(nameof(comparer));
        }
        return new(SortedItems(_base, comparer));
    }

    // Sorted when first read, stably, as the Java's Stream.sorted.
    private static IEnumerable<T> SortedItems(IEnumerable<T> items, IComparer<T> comparer)
    {
        var array = new List<T>(items).ToArray();
        try
        {
            array = Functions.SortBy.StableSort(array, comparer.Compare);
        }
        catch (Exception e) when (e is not InvalidOperationException)
        {
            throw new InvalidOperationException("Failed to compare two elements in the array.", e);
        }
        foreach (var item in array)
        {
            yield return item;
        }
    }

    /// <summary>The same items, calling an action on each as it is read. (Java <c>peek</c>.)</summary>
    /// <param name="action">The action.</param>
    public XdmStream<T> Peek(Action<T> action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }
        return new(PeekItems(_base, action));
    }

    private static IEnumerable<T> PeekItems(IEnumerable<T> items, Action<T> action)
    {
        foreach (var item in items)
        {
            action(item);
            yield return item;
        }
    }

    /// <summary>At most the first <paramref name="maxSize"/> items. (Java <c>limit</c>; LINQ's
    /// <c>Take</c>, keeping the stream's own operations.)</summary>
    /// <param name="maxSize">How many items to keep.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxSize"/> is negative, as
    /// the Java's <c>IllegalArgumentException</c>.</exception>
    public XdmStream<T> Limit(long maxSize)
    {
        if (maxSize < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSize), maxSize, "The size must not be negative");
        }
        return new(TakeLong(_base, maxSize));
    }

    /// <summary>The items after the first <paramref name="n"/>. (Java <c>skip</c>; LINQ's
    /// <c>Skip</c>, keeping the stream's own operations.)</summary>
    /// <param name="n">How many items to skip.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is negative, as the
    /// Java's <c>IllegalArgumentException</c>.</exception>
    public XdmStream<T> Skip(long n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), n, "The count must not be negative");
        }
        return new(SkipLong(_base, n));
    }

    private static IEnumerable<T> TakeLong(IEnumerable<T> items, long count)
    {
        if (count == 0)
        {
            yield break;
        }
        foreach (var item in items)
        {
            yield return item;
            if (--count == 0)
            {
                yield break;
            }
        }
    }

    private static IEnumerable<T> SkipLong(IEnumerable<T> items, long count)
    {
        foreach (var item in items)
        {
            if (count > 0)
            {
                count--;
                continue;
            }
            yield return item;
        }
    }

    /// <summary>The items a step gives from each item.</summary>
    /// <param name="mapper">The step.</param>
    public XdmStream<TU> Select<TU>(Step<TU> mapper)
        where TU : XdmItem
    {
        if (mapper is null)
        {
            throw new ArgumentNullException(nameof(mapper));
        }
        return new XdmStream<TU>(FlatMap(_base, mapper));
    }

    private static IEnumerable<TU> FlatMap<TU>(IEnumerable<T> items, Step<TU> mapper)
        where TU : XdmItem
    {
        foreach (var item in items)
        {
            foreach (var result in mapper.Apply(item))
            {
                yield return result;
            }
        }
    }

    /// <summary>Same as <see cref="Select{TU}(Step{TU})"/>.</summary>
    /// <param name="mapper">The step.</param>
    public XdmStream<TU> FlatMapToXdm<TU>(Step<TU> mapper)
        where TU : XdmItem =>
        Select(mapper);

    /// <summary>The child elements with a local name, in any namespace, of each item.</summary>
    /// <param name="nodeName">The local name.</param>
    public XdmStream<XdmNode> Select(string nodeName) => Select(Steps.Child(nodeName));

    /// <summary>The child elements with a namespace URI and local name of each item.</summary>
    /// <param name="uri">The namespace URI.</param>
    /// <param name="localName">The local name.</param>
    public XdmStream<XdmNode> Select(string uri, string localName) => Select(Steps.Child(uri, localName));

    /// <summary>The child elements with a name of each item.</summary>
    /// <param name="name">The name.</param>
    public XdmStream<XdmNode> Select(QName name) => Select(Steps.Child(name));

    /// <summary>The items as a value.</summary>
    public XdmValue AsXdmValue() => new(_base);

    /// <summary>The items as a list.</summary>
    public IList<T> AsList() => new List<T>(_base);

    /// <summary>The items, which must be nodes, as a list.</summary>
    /// <exception cref="InvalidCastException">An item isn't a node.</exception>
    public IList<XdmNode> AsListOfNodes() => XdmCollectors.AsListOfNodes(_base);

    /// <summary>The only item, which must be a node, or null if there's none.</summary>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    /// <exception cref="InvalidCastException">The item isn't a node.</exception>
    public XdmNode? AsOptionalNode() => XdmCollectors.AsOptionalNode(_base);

    /// <summary>The only item, which must be a node.</summary>
    /// <exception cref="InvalidOperationException">There are no items.</exception>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    /// <exception cref="InvalidCastException">The item isn't a node.</exception>
    public XdmNode AsNode() => XdmCollectors.AsNode(_base);

    /// <summary>The items, which must be atomic values, as a list.</summary>
    /// <exception cref="InvalidCastException">An item isn't an atomic value.</exception>
    public IList<XdmAtomicValue> AsListOfAtomic() => XdmCollectors.AsListOfAtomic(_base);

    /// <summary>The only item, which must be an atomic value, or null if there's none.</summary>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    /// <exception cref="InvalidCastException">The item isn't an atomic value.</exception>
    public XdmAtomicValue? AsOptionalAtomic() => XdmCollectors.AsOptionalAtomic(_base);

    /// <summary>The only item, which must be an atomic value.</summary>
    /// <exception cref="InvalidOperationException">There are no items.</exception>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    /// <exception cref="InvalidCastException">The item isn't an atomic value.</exception>
    public XdmAtomicValue AsAtomic() => XdmCollectors.AsAtomic(_base);

    /// <summary>The string value of the only item, or null if there's none.</summary>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    public string? AsOptionalString() => XdmCollectors.AsOptionalString(_base);

    /// <summary>The string value of the only item.</summary>
    /// <exception cref="InvalidOperationException">There are no items.</exception>
    /// <exception cref="XdmCollectors.MultipleItemException">There's more than one item.</exception>
    public string AsString() => XdmCollectors.AsString(_base);

    /// <summary>A stream of the first item, if any.</summary>
    public XdmStream<T> First() => new(FirstItem());

    /// <summary>The first item, or null if there's none.</summary>
    public T? FirstItem()
    {
        foreach (var item in _base)
        {
            return item;
        }
        return null;
    }

    /// <summary>Whether there are any items.</summary>
    public bool Exists()
    {
        using var e = _base.GetEnumerator();
        return e.MoveNext();
    }

    /// <summary>A stream of the last item, if any.</summary>
    public XdmStream<T> Last() => new(LastItem());

    /// <summary>The last item, or null if there's none.</summary>
    public T? LastItem()
    {
        T? last = null;
        foreach (var item in _base)
        {
            last = item;
        }
        return last;
    }

    /// <summary>The item at a position (counted from 0), or null if there's none.</summary>
    /// <param name="position">The position.</param>
    public T? At(int position)
    {
        foreach (var item in _base)
        {
            if (position-- <= 0)
            {
                return item;
            }
        }
        return null;
    }

    /// <summary>The items from position <paramref name="start"/> up to but not including <paramref name="end"/> (counted from 0).</summary>
    /// <param name="start">The first position.</param>
    /// <param name="end">The position after the last.</param>
    public XdmStream<T> SubStream(int start, int end)
    {
        if (start < 0)
        {
            start = 0;
        }
        if (end <= start)
        {
            return new XdmStream<T>(Array.Empty<T>());
        }
        return new XdmStream<T>(TakeLong(SkipLong(_base, start), end - start));
    }

    /// <summary>The items up to and including the first that satisfies a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public XdmStream<T> UntilFirstInclusive(Func<XdmItem, bool> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return new XdmStream<T>(UntilFirst(_base, predicate, true));
    }

    /// <summary>The items before the first that satisfies a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public XdmStream<T> UntilFirstExclusive(Func<XdmItem, bool> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return new XdmStream<T>(UntilFirst(_base, predicate, false));
    }

    private static IEnumerable<T> UntilFirst(IEnumerable<T> items, Func<XdmItem, bool> predicate, bool inclusive)
    {
        foreach (var item in items)
        {
            if (predicate(item))
            {
                if (inclusive)
                {
                    yield return item;
                }
                yield break;
            }
            yield return item;
        }
    }
}
