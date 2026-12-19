// Ported from net/sf/saxon/value/SequenceExtent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;
using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>
/// A sequence held in memory as a list of items. (Java <c>SequenceExtent</c>; the concrete
/// class is <see cref="SequenceExtent{T}"/>, Java <c>SequenceExtent.Of</c>.)
/// </summary>
internal abstract class SequenceExtent : IGroundedValue
{
    /// <summary>A sequence of the items an iterator delivers from where it is, which it reads to the end.</summary>
    /// <exception cref="Trans.XPathException">Reading the iterator failed.</exception>
    public static SequenceExtent<IItem> From(ISequenceIterator iter)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        var list = new List<IItem>(!SequenceTool.SupportsGetLength(iter) ? 20 : ((ILastPositionFinder)iter).GetLength());
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            list.Add(item);
        }
        return new SequenceExtent<IItem>(list);
    }

    /// <summary>
    /// The items an iterator hasn't delivered yet: its residue if it's grounded (which doesn't
    /// move it), otherwise read to the end.
    /// </summary>
    /// <exception cref="Trans.XPathException">Reading the iterator failed.</exception>
    public static IGroundedValue MakeResidue(ISequenceIterator iter)
    {
        if (iter is IGroundedIterator gi && gi.IsActuallyGrounded)
        {
            return gi.GetResidue();
        }
        return From(iter).Reduce();
    }

    /// <summary>
    /// The simplest sequence of a list's items: the empty sequence, the item itself, or a
    /// <see cref="SequenceExtent{T}"/> holding the list.
    /// </summary>
    public static IGroundedValue MakeSequenceExtent<T>(IReadOnlyList<T> input)
        where T : class, IItem
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        switch (input.Count)
        {
            case 0:
                return EmptySequence.Instance;
            case 1:
                return input[0];
            default:
                return new SequenceExtent<T>(input);
        }
    }

    /// <summary>An iterator over the items, last first.</summary>
    public abstract ISequenceIterator ReverseIterate();

    /// <inheritdoc/>
    public abstract IItem? Head();

    /// <inheritdoc/>
    public abstract ISequenceIterator Iterate();

    /// <summary>This sequence.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>This sequence.</summary>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public abstract IItem? ItemAt(int n);

    /// <inheritdoc/>
    public abstract IGroundedValue Subsequence(int start, int length);

    /// <inheritdoc/>
    public abstract int Length { get; }

    /// <inheritdoc/>
    public abstract bool EffectiveBooleanValue();

    /// <inheritdoc/>
    public abstract UnicodeString UnicodeStringValue { get; }

    /// <inheritdoc/>
    public abstract string StringValue { get; }

    /// <inheritdoc/>
    public abstract IGroundedValue Reduce();

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}

/// <summary>A sequence held in memory as a list of items. (Java <c>SequenceExtent.Of</c>.)</summary>
/// <remarks>
/// <see cref="Subsequence"/> gives the empty sequence for a negative length, as
/// <see cref="IGroundedValue.Subsequence"/> says; the Java throws (SAXON-BUGS.md).
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
internal class SequenceExtent<T> : SequenceExtent, IEnumerable<T>
    where T : class, IItem
{
    private readonly IReadOnlyList<T> _items;

    /// <summary>A sequence of a list's items; the list is held, not copied, so don't change it.</summary>
    public SequenceExtent(IReadOnlyList<T> list)
    {
        _items = list ?? throw new ArgumentNullException(nameof(list));
    }

    /// <summary>
    /// A sequence of <paramref name="length"/> items of another from <paramref name="start"/>
    /// (counted from 0), sharing its list.
    /// </summary>
    public SequenceExtent(SequenceExtent<T> ext, int start, int length)
    {
        if (ext is null)
        {
            throw new ArgumentNullException(nameof(ext));
        }
        _items = new ReadOnlyListSlice<T>(ext._items, start, length);
    }

    /// <summary>An iterator over the items.</summary>
    public override ISequenceIterator Iterate() => new ListIterator<T>(_items);

    /// <summary>An iterator over the items, last first.</summary>
    public override ISequenceIterator ReverseIterate() => Reverse.ReverseIterator(_items);

    /// <summary>
    /// False if empty, true if the first item is a node, a single atomic value's own effective
    /// boolean value, and otherwise XPath's rules.
    /// </summary>
    /// <exception cref="Trans.XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public override bool EffectiveBooleanValue()
    {
        var len = Length;
        if (len == 0)
        {
            return false;
        }
        var first = _items[0];
        // The Java tests for a NodeInfo; every NodeInfo is an XNode.
        if (first.Genre == Genre.XNode)
        {
            return true;
        }
        if (len == 1 && first is AtomicValue)
        {
            return first.EffectiveBooleanValue();
        }
        return Expr.Parser.ExpressionTool.EffectiveBooleanValue(Iterate());
    }

    /// <inheritdoc/>
    public override IItem? ItemAt(int n) => n >= 0 && n < _items.Count ? _items[n] : null;

    /// <inheritdoc/>
    public override IItem? Head() => _items.Count == 0 ? null : _items[0];

    /// <inheritdoc/>
    public override int Length => _items.Count;

    /// <summary>The items' string values, separated by spaces.</summary>
    /// <exception cref="Trans.XPathException">An item has no string value (a function item, say).</exception>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            switch (Length)
            {
                case 0:
                    return EmptyUnicodeString.Instance;
                case 1:
                    return Head()!.UnicodeStringValue;
                default:
                    var builder = new UnicodeBuilder();
                    UnicodeString separator = EmptyUnicodeString.Instance;
                    foreach (var item in _items)
                    {
                        builder.Append(separator);
                        separator = StringConstants.SingleSpace;
                        builder.Append(item.StringValue);
                    }
                    return builder.ToUnicodeString();
            }
        }
    }

    /// <summary>The items' string values, separated by spaces.</summary>
    /// <exception cref="Trans.XPathException">An item has no string value (a function item, say).</exception>
    public override string StringValue
    {
        get
        {
            switch (Length)
            {
                case 0:
                    return string.Empty;
                case 1:
                    return Head()!.StringValue;
                default:
                    var builder = new StringBuilder();
                    var separator = string.Empty;
                    foreach (var item in _items)
                    {
                        builder.Append(separator);
                        separator = " ";
                        builder.Append(item.StringValue);
                    }
                    return builder.ToString();
            }
        }
    }

    /// <inheritdoc/>
    public override IGroundedValue Subsequence(int start, int length)
    {
        if (start < 0)
        {
            start = 0;
        }
        var size = Length;
        if (start > size || length <= 0)
        {
            return EmptySequence.Instance;
        }
        var limit = (long)start + length > size ? size : start + length;
        return new SequenceExtent<T>(new ReadOnlyListSlice<T>(_items, start, limit - start)).Reduce();
    }

    /// <summary>The items' <see cref="object.ToString"/>, in parentheses, separated by commas.</summary>
    public override string ToString()
    {
        var fsb = new StringBuilder(64);
        fsb.Append('(');
        for (var i = 0; i < Length; i++)
        {
            fsb.Append(i == 0 ? string.Empty : ", ");
            fsb.Append(_items[i]);
        }
        fsb.Append(')');
        return fsb.ToString();
    }

    /// <summary>The empty sequence, the single item, or this sequence.</summary>
    public override IGroundedValue Reduce()
    {
        switch (Length)
        {
            case 0:
                return EmptySequence.Instance;
            case 1:
                return ItemAt(0)!;
            default:
                return this;
        }
    }

    /// <summary>The items.</summary>
    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
