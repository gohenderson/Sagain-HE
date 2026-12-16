// Ported from net/sf/saxon/om/AtomicArray.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;
using Sagain.Expr.Parser;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>A sequence of atomic values held in a list. (Java <c>AtomicArray</c>.)</summary>
/// <remarks>
/// <see cref="Subsequence"/> follows <see cref="IGroundedValue.Subsequence"/>: the Java throws
/// for a start past the end, a negative length, or a length that overflows when added to the
/// start, such as <see cref="int.MaxValue"/> for "the rest" (SAXON-BUGS.md).
/// </remarks>
internal class AtomicArray : IAtomicSequence
{
    private readonly IReadOnlyList<AtomicValue> _content;

    /// <summary>An empty sequence of atomic values (Java <c>EMPTY_ATOMIC_ARRAY</c>).</summary>
    public static readonly AtomicArray EmptyAtomicArray = new(Array.Empty<AtomicValue>());

    /// <summary>A sequence of a list's values; the list is held, not copied, so don't change it.</summary>
    public AtomicArray(IReadOnlyList<AtomicValue> content)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>A sequence of the atomic values an iterator delivers, which it reads to the end.</summary>
    /// <exception cref="Trans.XPathException">Reading the iterator failed.</exception>
    /// <exception cref="InvalidCastException">An item isn't atomic.</exception>
    public AtomicArray(ISequenceIterator iter)
    {
        var list = new List<AtomicValue>(10);
        SequenceTool.Supply(iter, item => list.Add((AtomicValue)item));
        _content = list;
    }

    /// <summary>The first value, or null if there are none.</summary>
    public AtomicValue? Head() => _content.Count == 0 ? null : _content[0];

    IItem? ISequence.Head() => Head();

    /// <summary>An iterator over the values.</summary>
    public IAtomicIterator Iterate() => new AtomicListIterator<AtomicValue>(_content);

    ISequenceIterator ISequence.Iterate() => Iterate();

    /// <summary>The value at a position counted from 0, or null if there is none.</summary>
    public AtomicValue? ItemAt(int n) => n >= 0 && n < _content.Count ? _content[n] : null;

    IItem? IGroundedValue.ItemAt(int n) => ItemAt(n);

    /// <summary>The number of values.</summary>
    public int Length => _content.Count;

    /// <summary>
    /// The values from <paramref name="start"/> (counted from 0) for <paramref name="length"/>
    /// values, or as many as there are.
    /// </summary>
    public AtomicArray Subsequence(int start, int length)
    {
        if (start < 0)
        {
            start = 0;
        }
        var size = _content.Count;
        if (start >= size || length <= 0)
        {
            return EmptyAtomicArray;
        }
        if ((long)start + length > size)
        {
            length = size - start;
        }
        return new AtomicArray(new ReadOnlyListSlice<AtomicValue>(_content, start, length));
    }

    IGroundedValue IGroundedValue.Subsequence(int start, int length) => Subsequence(start, length);

    /// <summary>The string value.</summary>
    public UnicodeString CanonicalLexicalRepresentation => UnicodeStringValue;

    /// <summary>The values' string values, separated by spaces.</summary>
    public UnicodeString UnicodeStringValue
    {
        get
        {
            var ub = new UnicodeBuilder();
            var first = true;
            foreach (var av in _content)
            {
                if (!first)
                {
                    ub.Append(' ');
                }
                else
                {
                    first = false;
                }
                ub.Append(av.UnicodeStringValue);
            }
            return ub.ToUnicodeString();
        }
    }

    /// <summary>The values' string values, separated by spaces.</summary>
    public string StringValue
    {
        get
        {
            var sb = new StringBuilder(64);
            var first = true;
            foreach (var av in _content)
            {
                if (!first)
                {
                    sb.Append(' ');
                }
                else
                {
                    first = false;
                }
                sb.Append(av.StringValue);
            }
            return sb.ToString();
        }
    }

    /// <summary>The effective boolean value, by XPath's rules.</summary>
    /// <exception cref="Trans.XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public bool EffectiveBooleanValue() => ExpressionTool.EffectiveBooleanValue(Iterate());

    /// <summary>The empty sequence, the single value, or this sequence.</summary>
    public IGroundedValue Reduce()
    {
        switch (Length)
        {
            case 0:
                return Value.EmptySequence.Instance;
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

    /// <summary>The values.</summary>
    public IEnumerator<AtomicValue> GetEnumerator() => _content.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
