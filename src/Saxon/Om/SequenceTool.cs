// Ported from net/sf/saxon/om/SequenceTool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>Utility methods for sequences.</summary>
/// <remarks>
/// <para>New in the port: the extension methods <see cref="AsEnumerable(ISequenceIterator)"/>
/// and <see cref="Items(IGroundedValue)"/> (Java <c>GroundedValue.asIterable()</c>), which let
/// .NET code read a sequence with <c>foreach</c> and LINQ.</para>
/// <para><c>getItemType</c> is <see cref="Sagain.Type.SaxonType.GetItemType(ISequence, Sagain.Type.TypeHierarchy)"/>
/// here, beside the other item-type helpers. Not ported: <c>convertToJava</c> (Java objects).
/// <c>makeSequenceArray</c> and
/// <c>fromItems</c> aren't needed: C# makes arrays of interfaces itself.</para>
/// </remarks>
internal static class SequenceTool
{
    /// <summary>
    /// The answer of a comparison when two values have no defined order, such as some pairs of
    /// durations under XML Schema's rules. (Java <c>INDETERMINATE_ORDERING</c>.)
    /// </summary>
    public const int IndeterminateOrdering = int.MinValue;

    /// <summary>
    /// An attribute map holding a list of attributes, of the kind that suits its size: empty,
    /// a single attribute, small (up to <see cref="SmallAttributeMap.Limit"/>) or large.
    /// </summary>
    public static IAttributeMap AttributeMapFromList(IList<AttributeInfo> list)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        var n = list.Count;
        if (n == 0)
        {
            return EmptyAttributeMap.Instance;
        }
        if (n == 1)
        {
            return SingletonAttributeMap.Of(list[0]);
        }
        if (n <= SmallAttributeMap.Limit)
        {
            return new SmallAttributeMap(list);
        }
        return new LargeAttributeMap(list);
    }

    /// <summary>Writes the items of a sequence to an outputter, each with all its namespaces.</summary>
    /// <param name="value">The sequence.</param>
    /// <param name="output">The destination.</param>
    /// <param name="locationId">The location, for errors.</param>
    /// <exception cref="XPathException">Reading the sequence or writing an item failed.</exception>
    public static void Process(ISequence value, Event.IOutputter output, Sagain.Api.ILocation locationId)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        try
        {
            using var iter = value.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                output.Append(item, locationId, Event.ReceiverOption.AllNamespaces);
            }
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(locationId)))
        {
            throw;
        }
    }

    /// <summary>
    /// A grounded value of the items an iterator delivers: the iterator's own if it's grounded,
    /// otherwise read to the end.
    /// </summary>
    /// <exception cref="XPathException">Reading the iterator failed.</exception>
    public static IGroundedValue ToGroundedValue(ISequenceIterator iterator)
    {
        if (iterator is IGroundedIterator gi && gi.IsActuallyGrounded)
        {
            return gi.Materialize();
        }
        return SequenceExtent.From(iterator).Reduce();
    }

    /// <summary>
    /// A sequence of the items an iterator delivers, read as needed and kept in case they're
    /// needed again (a <see cref="MemoSequence"/>), unless the iterator is grounded already.
    /// </summary>
    /// <exception cref="XPathException">Reading the iterator failed.</exception>
    public static ISequence ToMemoSequence(ISequenceIterator iterator)
    {
        if (iterator is EmptyIterator)
        {
            return EmptySequence.Instance;
        }
        if (iterator is IGroundedIterator gi && gi.IsActuallyGrounded)
        {
            return ToGroundedValue(iterator);
        }
        return new MemoSequence(iterator);
    }

    /// <summary>
    /// A sequence of the items an iterator delivers, without reading and keeping them (a
    /// <see cref="LazySequence"/>), unless the iterator is grounded already (and isn't over a
    /// range of integers, which would be expanded).
    /// </summary>
    /// <exception cref="XPathException">Reading the iterator failed.</exception>
    public static ISequence ToLazySequence(ISequenceIterator iterator)
    {
        if (iterator is IGroundedIterator gi && gi.IsActuallyGrounded
            && iterator is not AscendingRangeIterator
            && iterator is not DescendingRangeIterator)
        {
            return ToGroundedValue(iterator);
        }
        return new LazySequence(iterator);
    }

    /// <summary>Whether an iterator can say how many items it has (<see cref="ILastPositionFinder"/>).</summary>
    public static bool SupportsGetLength(ISequenceIterator iterator) =>
        iterator is ILastPositionFinder lpf && lpf.SupportsGetLength;

    /// <summary>
    /// The number of items an iterator has, wherever it is; asking doesn't move it. Call it only
    /// when <see cref="SupportsGetLength"/> is true.
    /// </summary>
    /// <exception cref="NotSupportedException">The iterator can't say.</exception>
    public static int GetLength(ISequenceIterator iterator) =>
        iterator is ILastPositionFinder lpf
            ? lpf.GetLength()
            : throw new NotSupportedException("getLength() not available in " + iterator?.GetType());

    /// <summary>Gives each of the items an iterator has left to an action, in turn.</summary>
    /// <exception cref="XPathException">Reading the iterator or the action failed.</exception>
    public static void Supply(ISequenceIterator iter, Action<IItem> consumer)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        if (consumer is null)
        {
            throw new ArgumentNullException(nameof(consumer));
        }
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            consumer(item);
        }
    }

    /// <summary>Whether a sequence can be read only once: a lazy sequence, or a closure that doesn't remember its items.</summary>
    public static bool IsUnrepeatable(ISequence seq) =>
        seq is LazySequence || (seq is Closure && seq is not (MemoClosure or SingletonClosure));

    /// <summary>The cardinality of a sequence (<see cref="StaticProperty.Empty"/>, <see cref="StaticProperty.ExactlyOne"/> or <see cref="StaticProperty.AllowsOneOrMore"/>).</summary>
    /// <param name="sequence">The sequence.</param>
    public static int GetCardinality(ISequence sequence)
    {
        switch (sequence)
        {
            case IItem:
                return StaticProperty.ExactlyOne;
            case IGroundedValue grounded:
                return grounded.Length switch
                {
                    0 => StaticProperty.AllowsZero,
                    1 => StaticProperty.ExactlyOne,
                    _ => StaticProperty.AllowsOneOrMore,
                };
            case null:
                throw new ArgumentNullException(nameof(sequence));
        }
        try
        {
            var iter = sequence.Iterate();
            var item = iter.Next();
            if (item is null)
            {
                return StaticProperty.AllowsZero;
            }
            item = iter.Next();
            return item is null ? StaticProperty.ExactlyOne : StaticProperty.AllowsOneOrMore;
        }
        catch (XPathException)
        {
            return StaticProperty.AllowsOneOrMore;
        }
    }

    /// <summary>The number of items in a sequence, counting them if need be.</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public static int GetLength(ISequence sequence)
    {
        if (sequence is IGroundedValue gv)
        {
            return gv.Length;
        }
        var iter = (sequence ?? throw new ArgumentNullException(nameof(sequence))).Iterate();
        // Java Count.count(iter).
        if (SupportsGetLength(iter))
        {
            return GetLength(iter);
        }
        var n = 0;
        while (iter.Next() is not null)
        {
            n++;
        }
        return n;
    }

    /// <summary>
    /// Whether an iterator has exactly <paramref name="length"/> items, reading no further than
    /// it must.
    /// </summary>
    /// <exception cref="XPathException">Reading the iterator failed.</exception>
    public static bool HasLength(ISequenceIterator iter, int length)
    {
        if (SupportsGetLength(iter))
        {
            return ((ILastPositionFinder)iter).GetLength() == length;
        }
        var n = 0;
        while (iter.Next() is not null)
        {
            if (n++ == length)
            {
                iter.Dispose();
                return false;
            }
        }
        return length == 0;
    }

    /// <summary>
    /// Whether two iterators have the same number of items, reading the longer no further than
    /// the length of the shorter. It uses up both.
    /// </summary>
    /// <exception cref="XPathException">Reading an iterator failed.</exception>
    public static bool SameLength(ISequenceIterator a, ISequenceIterator b)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        if (SupportsGetLength(a) && SupportsGetLength(b))
        {
            return ((ILastPositionFinder)a).GetLength() == ((ILastPositionFinder)b).GetLength();
        }
        while (true)
        {
            var itA = a.Next();
            var itB = b.Next();
            if (itA is null || itB is null)
            {
                if (itA is not null)
                {
                    a.Dispose();
                }
                if (itB is not null)
                {
                    b.Dispose();
                }
                return itA is null && itB is null;
            }
        }
    }

    /// <summary>The item at a position counted from 0, or null if there is none.</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public static IItem? ItemAt(ISequence sequence, int index)
    {
        if (sequence is IItem item && index == 0)
        {
            return item;
        }
        return (sequence ?? throw new ArgumentNullException(nameof(sequence))).Materialize().ItemAt(index);
    }

    /// <summary>The single item of a sequence, or null if it's empty.</summary>
    /// <exception cref="XPathException">The sequence has more than one item, or evaluating it failed.</exception>
    public static IItem? AsItem(ISequence sequence)
    {
        if (sequence is IItem item)
        {
            return item;
        }
        var iter = (sequence ?? throw new ArgumentNullException(nameof(sequence))).Iterate();
        var first = iter.Next();
        if (first is null)
        {
            return null;
        }
        if (iter.Next() is not null)
        {
            throw new XPathException("Sequence contains more than one item");
        }
        return first;
    }

    /// <summary>An iterator that keeps track of the focus: the iterator itself if it does already.</summary>
    public static IFocusIterator FocusTracker(ISequenceIterator basis) =>
        basis as IFocusIterator ?? new FocusTrackingIterator(basis);

    /// <summary>The string value of a sequence: its items' string values, separated by spaces.</summary>
    /// <exception cref="XPathException">An item has no string value (a function item, say), or evaluating the sequence failed.</exception>
    public static UnicodeString GetStringValue(ISequence sequence)
    {
        var ub = new UnicodeBuilder();
        Supply((sequence ?? throw new ArgumentNullException(nameof(sequence))).Iterate(), item =>
        {
            if (!ub.IsEmpty)
            {
                ub.Append(' ');
            }
            ub.Append(item.UnicodeStringValue);
        });
        return ub.ToUnicodeString();
    }

    /// <summary>The string value of a sequence as a .NET string: its items' string values, separated by spaces.</summary>
    /// <exception cref="XPathException">An item has no string value (a function item, say), or evaluating the sequence failed.</exception>
    public static string Stringify(ISequence sequence)
    {
        var sb = new StringBuilder(64);
        Supply((sequence ?? throw new ArgumentNullException(nameof(sequence))).Iterate(), item =>
        {
            if (sb.Length != 0)
            {
                sb.Append(' ');
            }
            sb.Append(item.StringValue);
        });
        return sb.ToString();
    }

    /// <summary>The item, or the empty sequence for null.</summary>
    public static IGroundedValue ItemOrEmpty(IItem? item) => item is null ? EmptySequence.Instance : item;

    /// <summary>
    /// A sequence type for a value: the type of its items, with the cardinality <c>?</c> for
    /// up to one item and <c>+</c> for more.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="th">The type hierarchy.</param>
    public static SequenceType GetSequenceType(IGroundedValue value, Type.TypeHierarchy th)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var it = Type.SaxonType.GetItemType(value, th);
        var cardinality = value.Length <= 1 ? StaticProperty.AllowsZeroOrOne : StaticProperty.AllowsOneOrMore;
        return SequenceType.MakeSequenceType(it, cardinality);
    }

    /// <summary>
    /// The UType of a sequence's items: their lowest common supertype, or
    /// <see cref="Type.UType.Void"/> for the empty sequence; <see cref="Type.UType.Any"/> for a
    /// sequence that isn't grounded, which isn't read.
    /// </summary>
    /// <param name="sequence">The sequence.</param>
    public static Type.UType GetUType(ISequence sequence)
    {
        if (sequence is IItem item)
        {
            return Type.UType.GetUType(item);
        }
        if (sequence is IGroundedValue)
        {
            var type = Type.UType.Void;
            var iter = sequence.Iterate();
            for (var next = iter.Next(); next is not null; next = iter.Next())
            {
                type = type.Union(Type.UType.GetUType(next));
                if (type == Type.UType.Any)
                {
                    break;
                }
            }
            return type;
        }
        return Type.UType.Any;
    }

    /// <summary>A lazy sequence of the items of several sequences, one after another.</summary>
    /// <param name="sequences">The sequences.</param>
    public static ISequence JoinSequences(ISequence[] sequences) =>
        new LazySequence(new MultiSequenceIterator(sequences));

    /// <summary>An iterator over the items of several sequences, one after another.</summary>
    public sealed class MultiSequenceIterator : Expr.Instruct.AbstractBlockIterator
    {
        private readonly ISequence[] _sequences;

        /// <summary>An iterator over the items of <paramref name="sequences"/>.</summary>
        /// <param name="sequences">The sequences.</param>
        public MultiSequenceIterator(ISequence[] sequences)
        {
            _sequences = sequences ?? throw new ArgumentNullException(nameof(sequences));
            Init(sequences.Length);
        }

        /// <inheritdoc/>
        public override ISequenceIterator GetNthChildIterator(int n) => _sequences[n].Iterate();
    }

    /// <summary>
    /// The items an iterator has left, as a lazy .NET enumerable for <c>foreach</c> and LINQ.
    /// It can be enumerated once; stopping early closes the iterator. (New in the port, like
    /// Java's <c>tree.jiter.WrappingJavaIterator</c>.)
    /// </summary>
    /// <exception cref="XPathException">Reading the iterator failed (when enumerated).</exception>
    public static IEnumerable<IItem> AsEnumerable(this ISequenceIterator iterator)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        return Enumerate(iterator);

        static IEnumerable<IItem> Enumerate(ISequenceIterator iterator)
        {
            using (iterator)
            {
                for (IItem? item; (item = iterator.Next()) is not null;)
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>
    /// The items of a grounded value, as a .NET enumerable, which can be enumerated any number
    /// of times. (Java <c>GroundedValue.asIterable()</c> and <c>GroundedValueAsIterable</c>.)
    /// </summary>
    public static IEnumerable<IItem> Items(this IGroundedValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        return Enumerate(value);

        static IEnumerable<IItem> Enumerate(IGroundedValue value)
        {
            foreach (var item in value.Iterate().AsEnumerable())
            {
                yield return item;
            }
        }
    }
}
