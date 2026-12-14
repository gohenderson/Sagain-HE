// Ported from net/sf/saxon/s9api/XdmValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Api.Streams;
using Saxon.Event;
using Saxon.Expr.Sort;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Api;

/// <summary>
/// A value in the XDM data model: a sequence of items, each a node, an atomic value or a
/// function item (including maps and arrays). Values are immutable.
/// </summary>
/// <remarks>
/// The Java's <c>Iterable</c> is <see cref="IEnumerable{T}"/>; its constructors from a Java
/// <c>Iterator</c> and <c>Stream</c> are covered by the one from an <see cref="IEnumerable{T}"/>;
/// <see cref="Stream"/> gives an <see cref="XdmStream{T}"/>, an enumerable. <c>size()</c> is <see cref="Count"/>; the deprecated <c>isEmpty()</c>
/// isn't kept.
/// </remarks>
public class XdmValue : IEnumerable<XdmItem>
{
    private readonly IGroundedValue _value;

    /// <summary>Wraps an underlying value.</summary>
    /// <param name="value">The value.</param>
    public XdmValue(IGroundedValue value)
    {
        _value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Makes a sequence of the items an enumerator gives.</summary>
    /// <param name="items">The items.</param>
    /// <exception cref="SaxonApiException">Reading the items fails.</exception>
    public XdmValue(IEnumerator<XdmItem> items)
        : this(Remaining(items ?? throw new ArgumentNullException(nameof(items))))
    {
    }

    private static IEnumerable<XdmItem> Remaining(IEnumerator<XdmItem> items)
    {
        while (items.MoveNext())
        {
            yield return items.Current;
        }
    }

    /// <summary>Makes a sequence of items.</summary>
    /// <param name="items">The items.</param>
    /// <exception cref="SaxonApiException">Reading the items fails.</exception>
    public XdmValue(IEnumerable<XdmItem> items)
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }
        var values = new List<IItem>();
        try
        {
            foreach (var item in items)
            {
                values.Add(item.UnderlyingValue);
            }
        }
        catch (SaxonApiUncheckedException e)
        {
            throw new SaxonApiException(e.InnerException!);
        }
        _value = new SequenceExtent<IItem>(values);
    }

    /// <summary>
    /// Wraps an underlying sequence as the most specific kind of value: the empty sequence, an
    /// item of the right kind, or a sequence.
    /// </summary>
    /// <param name="value">The sequence, or null for the empty sequence.</param>
    /// <exception cref="SaxonApiUncheckedException">Reading the sequence fails.</exception>
    public static XdmValue Wrap(ISequence? value)
    {
        if (value is null)
        {
            return XdmEmptySequence.Instance;
        }
        IGroundedValue gv;
        try
        {
            gv = value.Materialize();
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
        if (gv.Length == 0)
        {
            return XdmEmptySequence.Instance;
        }
        if (gv.Length == 1)
        {
            return gv.Head() switch
            {
                INodeInfo node => new XdmNode(node),
                AtomicValue atomic => new XdmAtomicValue(atomic),
                MapItem map => new XdmMap(map),
                ArrayItem array => new XdmArray(array),
                IFunctionItem function => new XdmFunctionItem(function),
                IAnyExternalObject external => new XdmExternalObject(external),
                var first => throw new ArgumentException("Unknown item type " + first!.GetType()),
            };
        }
        return new XdmValue(gv);
    }

    /// <summary>Wraps a sequence of atomic values.</summary>
    /// <param name="value">The atomic values.</param>
    public static XdmValue Wrap(IAtomicSequence value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        return value.Length switch
        {
            0 => XdmEmptySequence.Instance,
            1 => new XdmAtomicValue(value.Head()!),
            _ => new XdmValue(value),
        };
    }

    /// <summary>A sequence of this value's items followed by another's.</summary>
    /// <param name="otherValue">The other value.</param>
    public XdmValue Append(XdmValue otherValue)
    {
        if (otherValue is null)
        {
            throw new ArgumentNullException(nameof(otherValue));
        }
        var values = new List<IItem>();
        foreach (var item in this)
        {
            values.Add(item.UnderlyingValue);
        }
        foreach (var item in otherValue)
        {
            values.Add(item.UnderlyingValue);
        }
        return new XdmValue(SequenceExtent.MakeSequenceExtent(values));
    }

    /// <summary>The number of items in the sequence.</summary>
    public virtual int Count => _value.Length;

    /// <summary>Whether the sequence is empty.</summary>
    public bool Empty => _value.Head() is null;

    /// <summary>The item at a position, counted from 0: <see cref="ItemAt"/>.</summary>
    /// <param name="index">The position.</param>
    /// <exception cref="ArgumentOutOfRangeException">There's no item at that position.</exception>
    public XdmItem this[int index] => ItemAt(index);

    /// <summary>The items, as a list.</summary>
    public IList<XdmItem> GetList() => new List<XdmItem>(this);

    /// <summary>At most <paramref name="count"/> items from <paramref name="index"/> (counted from 0) on.</summary>
    /// <param name="index">The first position.</param>
    /// <param name="count">The number of items.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index or count is negative.</exception>
    public XdmValue GetRange(int index, int count)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        return Subsequence(index, count);
    }

    /// <summary>The value atomized: the typed values of its items, in order.</summary>
    /// <exception cref="SaxonApiException">An item can't be atomized (a function item, say).</exception>
    public XdmValue Atomize()
    {
        try
        {
            return Wrap(Expr.Atomizer.Atomize(_value).Materialize());
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>
    /// The value in its simplest form: <see cref="XdmEmptySequence.Instance"/> if it's empty, its
    /// item if it has one, and otherwise itself.
    /// </summary>
    public XdmValue Simplify() => Count switch
    {
        0 => XdmEmptySequence.Instance,
        1 => this is XdmItem ? this : ItemAt(0),
        _ => this,
    };

    /// <summary>The underlying value: <see cref="UnderlyingValue"/>.</summary>
    public IGroundedValue Unwrap() => _value;

    /// <summary>Whether every item is a <typeparamref name="T"/> that satisfies a condition.</summary>
    /// <param name="predicate">The condition.</param>
    /// <typeparam name="T">The kind of item.</typeparam>
    public bool AllMatch<T>(Predicate<T> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        foreach (var item in this)
        {
            if (item is not T t || !predicate(t))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Whether some item is a <typeparamref name="T"/> that satisfies a condition.</summary>
    /// <param name="predicate">The condition.</param>
    /// <typeparam name="T">The kind of item.</typeparam>
    public bool AnyMatch<T>(Predicate<T> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        foreach (var item in this)
        {
            if (item is T t && predicate(t))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>One sequence followed by another.</summary>
    /// <param name="first">The first sequence.</param>
    /// <param name="second">The second sequence.</param>
    /// <typeparam name="TInput">The kind of item.</typeparam>
    public static IEnumerable<TInput> Concat<TInput>(IEnumerable<TInput> first, IEnumerable<TInput> second)
    {
        if (first is null)
        {
            throw new ArgumentNullException(nameof(first));
        }
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        return Concatenate(first, second);

        static IEnumerable<TInput> Concatenate(IEnumerable<TInput> first, IEnumerable<TInput> second)
        {
            foreach (var item in first)
            {
                yield return item;
            }
            foreach (var item in second)
            {
                yield return item;
            }
        }
    }

    /// <summary>The items a step gives from each item of this value that is a <typeparamref name="TInput"/>.</summary>
    /// <param name="step">The step.</param>
    /// <typeparam name="TInput">The kind of item the step takes.</typeparam>
    /// <typeparam name="TResult">The kind of item the step gives.</typeparam>
    public IEnumerable<TResult> Select<TInput, TResult>(Api.Step<TInput, TResult> step)
    {
        if (step is null)
        {
            throw new ArgumentNullException(nameof(step));
        }
        return SelectSteps(step);
    }

    private IEnumerable<TResult> SelectSteps<TInput, TResult>(Api.Step<TInput, TResult> step)
    {
        foreach (var item in this)
        {
            if (item is TInput input)
            {
                foreach (var result in step.Invoke(input))
                {
                    yield return result;
                }
            }
        }
    }

    /// <summary>The items that are a <typeparamref name="T"/> and satisfy a condition.</summary>
    /// <param name="predicate">The condition.</param>
    /// <typeparam name="T">The kind of item.</typeparam>
    public IEnumerable<T> Where<T>(Predicate<T> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return Matching(predicate);
    }

    private IEnumerable<T> Matching<T>(Predicate<T> predicate)
    {
        foreach (var item in this)
        {
            if (item is T t && predicate(t))
            {
                yield return t;
            }
        }
    }

    /// <summary>The item at a position, counted from 0.</summary>
    /// <param name="n">The position.</param>
    /// <exception cref="ArgumentOutOfRangeException">There's no item at that position.</exception>
    public XdmItem ItemAt(int n)
    {
        if (n < 0 || n >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(n), n.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        try
        {
            return XdmItem.WrapItem(SequenceTool.ItemAt(_value, n))!;
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    /// <summary>
    /// The items from <paramref name="start"/> (counted from 0) on, at most
    /// <paramref name="length"/> of them (all of them for a negative length).
    /// </summary>
    /// <param name="start">The first position.</param>
    /// <param name="length">The number of items.</param>
    public XdmValue Subsequence(int start, int length) => new(_value.Subsequence(start, length));

    /// <summary>Enumerates the items.</summary>
    /// <exception cref="SaxonApiUncheckedException">Reading the sequence fails.</exception>
    public IEnumerator<XdmItem> GetEnumerator()
    {
        try
        {
            return new XdmSequenceIterator<XdmItem>(_value.Iterate());
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The underlying value.</summary>
    public IGroundedValue UnderlyingValue => _value;

    /// <summary>
    /// The value serialized with the adaptive output method, indented, with any trailing
    /// newlines removed.
    /// </summary>
    public override string ToString()
    {
        try
        {
            Configuration? config = null;
            var iter = _value.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                if (item is INodeInfo node)
                {
                    config = node.Configuration;
                    iter.Dispose();
                    break;
                }
            }
            config ??= new Configuration();
            var writer = new StringWriter();
            var properties = new SerializationProperties();
            properties.SetProperty(OutputKeys.Method, "adaptive");
            properties.SetProperty(OutputKeys.Indent, "yes");
            properties.SetProperty(OutputKeys.OmitXmlDeclaration, "yes");
            var r = config.SerializerFactory.GetReceiver(new Str.UnicodeWriterToWriter(writer), properties,
                config.MakePipelineConfiguration());
            SequenceCopier.CopySequence(_value.Iterate(), r);
            var output = writer.ToString();
            while (output.EndsWith("\n", StringComparison.Ordinal))
            {
                output = output.Substring(0, output.Length - 1);
            }
            return output;
        }
        catch (XPathException)
        {
            return base.ToString()!;
        }
    }

    /// <summary>
    /// Makes a sequence from .NET objects, each converted by <see cref="MakeValue"/>; an object
    /// that converts to a sequence other than a single item becomes an array.
    /// </summary>
    /// <param name="list">The objects.</param>
    /// <exception cref="ArgumentException">An object can't be converted.</exception>
    public static XdmValue MakeSequence(IEnumerable list)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        var result = new List<IItem>();
        foreach (var o in list)
        {
            var v = MakeValue(o);
            result.Add(v is XdmItem item ? item.UnderlyingValue : new XdmArray((IEnumerable<XdmValue>)v).UnderlyingValue);
        }
        return Wrap(SequenceExtent.MakeSequenceExtent(result));
    }

    /// <summary>
    /// Converts a .NET object to a value: a Saxon <see cref="ISequence"/> or an
    /// <see cref="XdmValue"/> as itself, a dictionary to a map, an <c>object[]</c> to an array,
    /// another enumerable (not a string) to a sequence, and anything else to an atomic value.
    /// </summary>
    /// <param name="o">The object.</param>
    /// <exception cref="ArgumentException">The object can't be converted.</exception>
    public static XdmValue MakeValue(object o) => o switch
    {
        ISequence sequence => Wrap(sequence),
        XdmValue value => value,
        IDictionary map => XdmMap.MakeMap(map),
        object[] array => XdmArray.MakeArray(array),
        IEnumerable enumerable and not string => MakeSequence(enumerable),
        _ => XdmAtomicValue.MakeAtomicValue(o),
    };

    /// <summary>The nodes of the sequence in document order, without duplicates.</summary>
    /// <exception cref="SaxonApiException">The sequence has an item that isn't a node.</exception>
    public XdmValue DocumentOrder()
    {
        try
        {
            var sorted = new DocumentOrderIterator(_value.Iterate(), GlobalOrderComparer.Instance);
            return new XdmValue(SequenceTool.ToGroundedValue(sorted));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        catch (InvalidCastException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The items as a stream.</summary>
    public virtual XdmStream<XdmItem> Stream() => new(this);

    /// <summary>The items a step gives from each item of this value.</summary>
    /// <param name="step">The step.</param>
    /// <typeparam name="T">The kind of item the step gives.</typeparam>
    public XdmStream<T> Select<T>(Step<T> step)
        where T : XdmItem =>
        Stream().Select(step);

    /// <summary>The child elements with a local name, in any namespace, of each node in this value.</summary>
    /// <param name="nodeName">The local name.</param>
    public XdmStream<XdmNode> Select(string nodeName) => Select(Streams.Steps.Child(nodeName));

    /// <summary>The child elements with a namespace URI and local name of each node in this value.</summary>
    /// <param name="uri">The namespace URI.</param>
    /// <param name="localName">The local name.</param>
    public XdmStream<XdmNode> Select(string uri, string localName) => Select(Streams.Steps.Child(uri, localName));

    /// <summary>The items that satisfy a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public XdmValue Where(Func<XdmItem, bool> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return new XdmValue(Filter(predicate));
    }

    private IEnumerable<XdmItem> Filter(Func<XdmItem, bool> predicate)
    {
        foreach (var item in this)
        {
            if (predicate(item))
            {
                yield return item;
            }
        }
    }

    /// <summary>Whether the value matches a sequence type.</summary>
    /// <param name="type">The sequence type.</param>
    public bool Matches(XdmSequenceType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (!Cardinality.OccurrenceIndicatorAllows(type.Occurrence, Count))
        {
            return false;
        }
        var it = type.ItemType;
        foreach (var item in this)
        {
            if (!it.Matches(item))
            {
                return false;
            }
        }
        return true;
    }
}
