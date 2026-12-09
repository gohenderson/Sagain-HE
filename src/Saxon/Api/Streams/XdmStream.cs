// Ported from net/sf/saxon/s9api/streams/XdmStream.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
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
/// here it is an <see cref="IEnumerable{T}"/>, and the general operations (<c>map</c>,
/// <c>reduce</c>, <c>count</c> and so on) are LINQ's. The XDM-specific methods, and those of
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

    /// <summary>The items that satisfy a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public XdmStream<T> Where(Func<T, bool> predicate) => new(Enumerable.Where(_base, predicate));

    /// <summary>The items a step gives from each item.</summary>
    /// <param name="mapper">The step.</param>
    public XdmStream<TU> Select<TU>(Step<TU> mapper)
        where TU : XdmItem
    {
        if (mapper is null)
        {
            throw new ArgumentNullException(nameof(mapper));
        }
        return new XdmStream<TU>(_base.SelectMany(mapper.Apply));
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
    public XdmValue AsXdmValue() => new(_base.Cast<XdmItem>());

    /// <summary>The items as a list.</summary>
    public IList<T> AsList() => _base.ToList();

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
    public T? FirstItem() => _base.FirstOrDefault();

    /// <summary>Whether there are any items.</summary>
    public bool Exists() => _base.Any();

    /// <summary>A stream of the last item, if any.</summary>
    public XdmStream<T> Last() => new(LastItem());

    /// <summary>The last item, or null if there's none.</summary>
    public T? LastItem() => _base.LastOrDefault();

    /// <summary>The item at a position (counted from 0), or null if there's none.</summary>
    /// <param name="position">The position.</param>
    public T? At(int position) => _base.Skip(position).FirstOrDefault();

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
            return new XdmStream<T>(Enumerable.Empty<T>());
        }
        return new XdmStream<T>(_base.Skip(start).Take(end - start));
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
