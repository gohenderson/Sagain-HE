// Ported from net/sf/saxon/om/ZeroOrOne.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>A sequence of zero or one items of a type. (Java <c>ZeroOrOne</c>.)</summary>
/// <typeparam name="T">The type of the item.</typeparam>
internal class ZeroOrOne<T> : IGroundedValue
    where T : class, IItem
{
    private readonly T? _item;

    /// <summary>A sequence of the item, or the empty sequence for null.</summary>
    public ZeroOrOne(T? item)
    {
        _item = item;
    }

    /// <summary>The item's string value, or the zero-length string.</summary>
    public UnicodeString UnicodeStringValue => _item is null ? EmptyUnicodeString.Instance : _item.UnicodeStringValue;

    /// <summary>The item's string value, or the zero-length string.</summary>
    public string StringValue => _item is null ? string.Empty : _item.StringValue;

    /// <summary>The item, or null.</summary>
    public T? Head() => _item;

    IItem? ISequence.Head() => _item;

    /// <summary>1 or 0.</summary>
    public int Length => _item is null ? 0 : 1;

    /// <summary>The item at position 0, otherwise null.</summary>
    public T? ItemAt(int n) => n == 0 && _item is not null ? _item : null;

    IItem? IGroundedValue.ItemAt(int n) => ItemAt(n);

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) =>
        _item is not null && start <= 0 && start + length > 0 ? this : EmptySequence.Instance;

    /// <summary>An iterator over the item, if there is one.</summary>
    public ISequenceIterator Iterate() => SingletonIterator.MakeIterator(_item);

    /// <summary>The item's effective boolean value, or false.</summary>
    /// <exception cref="Trans.XPathException">The item has no effective boolean value (FORG0006).</exception>
    public bool EffectiveBooleanValue() => ExpressionTool.EffectiveBooleanValue(_item);

    /// <summary>The item's <see cref="object.ToString"/>, or "null".</summary>
    public override string ToString() => _item is null ? "null" : _item.ToString() ?? string.Empty;

    /// <summary>The item, or the empty sequence.</summary>
    public IGroundedValue Reduce() => _item is null ? EmptySequence.Instance : _item;

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <summary>This sequence.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>This sequence.</summary>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}

/// <summary>Helpers for <see cref="ZeroOrOne{T}"/>.</summary>
internal static class ZeroOrOne
{
    /// <summary>An empty <see cref="ZeroOrOne{T}"/> (Java <c>ZeroOrOne.empty()</c>).</summary>
    public static ZeroOrOne<T> Empty<T>()
        where T : class, IItem => EmptyHolder<T>.Instance;

    private static class EmptyHolder<T>
        where T : class, IItem
    {
        public static readonly ZeroOrOne<T> Instance = new(null);
    }
}
