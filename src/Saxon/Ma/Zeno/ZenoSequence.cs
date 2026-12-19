// Ported from net/sf/saxon/ma/zeno/ZenoSequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Ma.Zeno;

/// <summary>
/// A sequence held in a <see cref="ZenoChain{T}"/>, so that adding items at either end and
/// taking subsequences are cheap. (Java <c>ZenoSequence</c>.)
/// </summary>
internal class ZenoSequence : IGroundedValue
{
    private readonly ZenoChain<IItem> _chain;

    /// <summary>An empty sequence.</summary>
    public ZenoSequence()
    {
        _chain = new ZenoChain<IItem>();
    }

    /// <summary>A sequence held in a chain.</summary>
    public ZenoSequence(ZenoChain<IItem> chain)
    {
        _chain = chain ?? throw new ArgumentNullException(nameof(chain));
    }

    /// <summary>A sequence of a list's items.</summary>
    public static ZenoSequence FromList(IEnumerable<IItem> items) => new(new ZenoChain<IItem>().AddAll(items));

    /// <summary>A sequence of a grounded value's items: the value itself if it's a <see cref="ZenoSequence"/>.</summary>
    public static ZenoSequence FromGroundedValue(IGroundedValue items)
    {
        if (items is ZenoSequence zs)
        {
            return zs;
        }
        return new ZenoSequence(new ZenoChain<IItem>().AddAll(items.Items()));
    }

    /// <summary>An iterator over the items.</summary>
    public ISequenceIterator Iterate() => new ZenoSequenceIterator(this);

    /// <summary>The item at a position counted from 0, or null if there is none.</summary>
    public IItem? ItemAt(int n)
    {
        if (n < 0 || n >= _chain.Count)
        {
            return null;
        }
        return _chain[n];
    }

    /// <summary>The first item, or null.</summary>
    public IItem? Head() => _chain.IsEmpty ? null : _chain[0];

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length)
    {
        if (start < 0)
        {
            start = 0;
        }
        var size = _chain.Count;
        if (start >= size || length <= 0)
        {
            return EmptySequence.Instance;
        }
        if ((long)start + length > size)
        {
            length = size - start;
        }
        if (length == 1)
        {
            return ItemAt(start)!;
        }
        return new ZenoSequence(_chain.SubList(start, start + length));
    }

    /// <summary>The number of items.</summary>
    public int Length => _chain.Count;

    /// <summary>The items' string values, separated by spaces.</summary>
    /// <exception cref="Trans.XPathException">An item has no string value (a function item, say).</exception>
    public UnicodeString UnicodeStringValue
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
                    foreach (var item in _chain)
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
    public string StringValue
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
                    foreach (var item in _chain)
                    {
                        builder.Append(separator);
                        separator = " ";
                        builder.Append(item.StringValue);
                    }
                    return builder.ToString();
            }
        }
    }

    /// <summary>This sequence with an item added at the end.</summary>
    public ZenoSequence Append(IItem item) => new(_chain.Add(item));

    /// <summary>This sequence with another's items added at the end.</summary>
    public ZenoSequence AppendSequence(IGroundedValue items)
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }
        if (_chain.IsEmpty && items is ZenoSequence zs0)
        {
            return zs0;
        }
        switch (items.Length)
        {
            case 0:
                return this;
            case 1:
                return new ZenoSequence(_chain.Add(items.Head()!));
            default:
                if (items is ZenoSequence zs)
                {
                    return new ZenoSequence(_chain.Concat(zs._chain));
                }
                return new ZenoSequence(_chain.AddAll(items.Items()));
        }
    }

    /// <summary>A sequence of the items of several sequences, in order.</summary>
    public static ZenoSequence Join(IEnumerable<IGroundedValue> segments)
    {
        if (segments is null)
        {
            throw new ArgumentNullException(nameof(segments));
        }
        var list = new ZenoChain<IItem>();
        foreach (var val in segments)
        {
            if (val is ZenoSequence zs)
            {
                list = list.Concat(zs._chain);
            }
            else
            {
                foreach (var item in val.Items())
                {
                    list = list.Add(item);
                }
            }
        }
        return new ZenoSequence(list);
    }

    /// <summary>The effective boolean value, by XPath's rules.</summary>
    /// <exception cref="Trans.XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public bool EffectiveBooleanValue() => GroundedValueDefaults.EffectiveBooleanValue(this);

    /// <summary>This sequence.</summary>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <summary>This sequence.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>This sequence.</summary>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    internal ZenoChainIterator<IItem> ChainIterator() => _chain.GetEnumerator();
}

/// <summary>An iterator over a <see cref="ZenoSequence"/>. (Java <c>ZenoSequence.ZenoSequenceIterator</c>.)</summary>
internal sealed class ZenoSequenceIterator : IGroundedIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly ZenoSequence _sequence;
    private readonly ZenoChainIterator<IItem> _chainIterator;
    private int _position;

    /// <summary>An iterator over a sequence, from its start.</summary>
    public ZenoSequenceIterator(ZenoSequence sequence)
    {
        _sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
        _chainIterator = sequence.ChainIterator();
    }

    /// <summary>The next item, or null at the end.</summary>
    public IItem? Next()
    {
        _position++;
        return _chainIterator.HasNext ? _chainIterator.Next() : null;
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of items.</summary>
    public int GetLength() => _sequence.Length;

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>The items not yet read.</summary>
    public IGroundedValue GetResidue() => _sequence.Subsequence(_position, int.MaxValue);

    /// <summary>The sequence.</summary>
    public IGroundedValue Materialize() => _sequence;

    /// <summary>True (Saxonica's .NET build says false).</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there are more items.</summary>
    public bool HasNext => _chainIterator.HasNext;

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
