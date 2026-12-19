// Ported from net/sf/saxon/om/ZeroOrMore.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>A sequence of zero or more items of a type, held in a list. (Java <c>ZeroOrMore</c>.)</summary>
/// <remarks>
/// <see cref="Subsequence"/> follows <see cref="IGroundedValue.Subsequence"/>: the Java throws
/// when the length goes past the end (even <see cref="int.MaxValue"/>, for "the rest") or is
/// negative (SAXON-BUGS.md).
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
internal class ZeroOrMore<T> : IGroundedValue, IEnumerable<T>
    where T : class, IItem
{
    /// <summary>A sequence of a list's items; the list is held, not copied, so don't change it.</summary>
    public ZeroOrMore(IReadOnlyList<T> list)
    {
        Value = list ?? throw new ArgumentNullException(nameof(list));
    }

    /// <summary>The list of items.</summary>
    protected IReadOnlyList<T> Value { get; }

    /// <summary>The items' string values, separated by spaces.</summary>
    /// <exception cref="Trans.XPathException">An item has no string value (a function item, say).</exception>
    public UnicodeString UnicodeStringValue => SequenceTool.GetStringValue(this);

    /// <summary>The items' string values, separated by spaces.</summary>
    /// <exception cref="Trans.XPathException">An item has no string value (a function item, say).</exception>
    public string StringValue => SequenceTool.Stringify(this);

    /// <summary>The first item, or null.</summary>
    public T? Head() => ItemAt(0);

    IItem? ISequence.Head() => Head();

    /// <summary>The number of items.</summary>
    public int Length => Value.Count;

    /// <summary>
    /// The cardinality, as a <see cref="Expr.StaticProperty"/> code: empty, exactly one, or one
    /// or more. (Java <c>getCardinality()</c>.)
    /// </summary>
    public int Cardinality => Value.Count switch
    {
        0 => Expr.StaticProperty.Empty,
        1 => Expr.StaticProperty.ExactlyOne,
        _ => Expr.StaticProperty.AllowsOneOrMore,
    };

    /// <summary>The item at a position counted from 0, or null if there is none.</summary>
    public T? ItemAt(int n) => n < 0 || n >= Length ? null : Value[n];

    IItem? IGroundedValue.ItemAt(int n) => ItemAt(n);

    /// <summary>An iterator over the items.</summary>
    public ListIterator<T> Iterate() => new(Value);

    ISequenceIterator ISequence.Iterate() => Iterate();

    /// <summary>An iterator over the items, last first.</summary>
    public ISequenceIterator ReverseIterate() => Reverse.ReverseIterator(Value);

    /// <summary>
    /// False if empty, true if the first item is a node, a single atomic value's own effective
    /// boolean value, and otherwise XPath's rules.
    /// </summary>
    /// <exception cref="Trans.XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public bool EffectiveBooleanValue()
    {
        var len = Length;
        if (len == 0)
        {
            return false;
        }
        var first = Value[0];
        // The Java tests for a NodeInfo; every NodeInfo is an XNode.
        if (first.Genre == Genre.XNode)
        {
            return true;
        }
        if (len == 1 && first is AtomicValue)
        {
            return first.EffectiveBooleanValue();
        }
        return ExpressionTool.EffectiveBooleanValue(Iterate());
    }

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length)
    {
        if (start < 0)
        {
            start = 0;
        }
        var size = Value.Count;
        if (start > size || length <= 0)
        {
            return EmptySequence.Instance;
        }
        var limit = (long)start + length > size ? size : start + length;
        return new SequenceExtent<T>(new ReadOnlyListSlice<T>(Value, start, limit - start)).Reduce();
    }

    /// <summary>The items' <see cref="object.ToString"/>, in parentheses, separated by commas.</summary>
    /// <remarks>An empty sequence is ")", as in the Java.</remarks>
    public override string ToString()
    {
        var fsb = new StringBuilder(64);
        for (var i = 0; i < Value.Count; i++)
        {
            fsb.Append(i == 0 ? "(" : ", ");
            fsb.Append(Value[i]);
        }
        fsb.Append(')');
        return fsb.ToString();
    }

    /// <summary>The empty sequence, the single item, or this sequence.</summary>
    public IGroundedValue Reduce()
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

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <summary>This sequence.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>This sequence.</summary>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <summary>The items.</summary>
    public IEnumerator<T> GetEnumerator() => Value.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Helpers for <see cref="ZeroOrMore{T}"/>.</summary>
internal static class ZeroOrMore
{
    /// <summary>A sequence of the items an iterator delivers, which it reads to the end.</summary>
    /// <exception cref="Trans.XPathException">Reading the iterator failed.</exception>
    /// <exception cref="InvalidCastException">An item isn't a <typeparamref name="T"/>.</exception>
    public static ZeroOrMore<T> FromSequenceIterator<T>(ISequenceIterator iter)
        where T : class, IItem
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        var list = new List<T>();
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            list.Add((T)item);
        }
        return new ZeroOrMore<T>(list);
    }
}
