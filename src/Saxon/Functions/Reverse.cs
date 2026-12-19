// Ported from net/sf/saxon/functions/Reverse.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:reverse()</c>.</summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal class Reverse : SystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var baseProps = arguments[0].SpecialProperties;
        if ((baseProps & StaticProperty.ReverseDocumentOrder) != 0)
        {
            return (baseProps & ~StaticProperty.ReverseDocumentOrder) | StaticProperty.OrderedNodeset;
        }
        if ((baseProps & StaticProperty.OrderedNodeset) != 0)
        {
            return (baseProps & ~StaticProperty.OrderedNodeset) | StaticProperty.ReverseDocumentOrder;
        }
        return baseProps;
    }

    /// <summary>
    /// An iterator over the remaining items of <paramref name="forwards"/>, last first: the
    /// iterator's own reverse if it's an <see cref="IReversibleIterator"/>, otherwise its items
    /// read into memory first.
    /// </summary>
    /// <param name="forwards">The iterator.</param>
    public static ISequenceIterator GetReverseIterator(ISequenceIterator forwards) =>
        forwards is IReversibleIterator r
            ? r.GetReverseIterator()
            : SequenceExtent.From(forwards).ReverseIterate();

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var input = arguments[0] as SequenceExtent ?? SequenceExtent.From(arguments[0].Iterate());
        return SequenceTool.ToLazySequence(input.ReverseIterate());
    }

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Cardinality == StaticProperty.AllowsZeroOrOne)
        {
            return arguments[0];
        }
        return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
    }

    /// <summary>An iterator over the items of a list, last first.</summary>
    /// <param name="list">The list.</param>
    public static ISequenceIterator ReverseIterator<T>(IReadOnlyList<T> list)
        where T : class, IItem =>
        new ReverseListIterator<T>(list);
}

/// <summary>An iterator over the items of a list, last first. (Java <c>Reverse.ReverseListIterator</c>.)</summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class ReverseListIterator<T> : ILastPositionFinder, IReversibleIterator
    where T : class, IItem
{
    private readonly IReadOnlyList<T> _list;
    private int _index;

    /// <summary>An iterator over the list's items, last first.</summary>
    /// <param name="list">The list.</param>
    public ReverseListIterator(IReadOnlyList<T> list)
    {
        _list = list ?? throw new ArgumentNullException(nameof(list));
        _index = list.Count;
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of items in the list.</summary>
    public int GetLength() => _list.Count;

    /// <summary>The previous item of the list, or null at its start.</summary>
    public IItem? Next() => _index > 0 ? _list[--_index] : null;

    /// <summary>An iterator over the list in its own order.</summary>
    public ISequenceIterator GetReverseIterator() => new ListIterator<T>(_list);

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
