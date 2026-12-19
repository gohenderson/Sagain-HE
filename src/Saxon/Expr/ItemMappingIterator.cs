// Ported from net/sf/saxon/expr/ItemMappingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>
/// Applies a function to each item of a sequence, giving one item or none for each: a simpler
/// and faster <see cref="MappingIterator"/>.
/// </summary>
internal class ItemMappingIterator : ILookaheadIterator, ILastPositionFinder
{
    private readonly ISequenceIterator _base;
    private readonly ItemMappingFunction _action;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="action">The mapping function.</param>
    public ItemMappingIterator(ISequenceIterator @base, ItemMappingFunction action)
        : this(@base, action, false)
    {
    }

    /// <summary>Creates the iterator, saying whether every item maps to exactly one item.</summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="action">The mapping function.</param>
    /// <param name="oneToOne">Whether every item maps to exactly one item (so length and lookahead pass through).</param>
    public ItemMappingIterator(ISequenceIterator @base, ItemMappingFunction action, bool oneToOne)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        IsOneToOne = oneToOne;
    }

    /// <summary>Creates the iterator (Java <c>map</c>).</summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="mappingExpression">The mapping function.</param>
    public static ItemMappingIterator Map(ISequenceIterator @base, ItemMappingFunction mappingExpression) =>
        new(@base, mappingExpression);

    /// <summary>
    /// Creates an iterator over the items of a sequence that satisfy a predicate (Java <c>filter</c>;
    /// the Java's <c>ItemFilter</c> interface is a <see cref="Func{T, TResult}"/> here).
    /// </summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="filterExpression">The predicate.</param>
    public static ItemMappingIterator Filter(ISequenceIterator @base, Func<IItem, bool> filterExpression)
    {
        if (filterExpression is null)
        {
            throw new ArgumentNullException(nameof(filterExpression));
        }
        return new(@base, item => filterExpression(item) ? item : null);
    }

    /// <summary>Whether every item maps to exactly one item.</summary>
    public bool IsOneToOne { get; set; }

    /// <summary>The input iterator.</summary>
    protected ISequenceIterator BaseIterator => _base;

    /// <summary>The mapping function.</summary>
    protected ItemMappingFunction MappingFunction => _action;

    /// <inheritdoc/>
    public bool SupportsHasNext => IsOneToOne && _base is ILookaheadIterator { SupportsHasNext: true };

    /// <inheritdoc/>
    public bool HasNext => ((ILookaheadIterator)_base).HasNext;

    /// <inheritdoc/>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Saxon's iterator protocol, Java next(); it clashes only with VB's Next.")]
    public virtual IItem? Next()
    {
        while (true)
        {
            var nextSource = _base.Next();
            if (nextSource is null)
            {
                return null;
            }
            var current = _action(nextSource);
            if (current is not null)
            {
                return current;
            }
        }
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => IsOneToOne && SequenceTool.SupportsGetLength(_base);

    /// <inheritdoc/>
    public int GetLength() => SequenceTool.GetLength(_base);

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
