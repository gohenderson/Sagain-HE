// Ported from net/sf/saxon/expr/ContextMappingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// Applies a mapping function to each item of a sequence, with the item as the context item,
/// and concatenates the results: how the <c>/</c> operator evaluates its right operand.
/// </summary>
internal sealed class ContextMappingIterator : ISequenceIterator
{
    private readonly IFocusIterator _base;
    private readonly ContextMappingFunction _action;
    private readonly IXPathContext _context;
    private ISequenceIterator? _stepIterator;

    /// <summary>Creates the iterator over the context's current iterator.</summary>
    /// <param name="action">The mapping function.</param>
    /// <param name="context">The dynamic context; its current iterator supplies the items to map.</param>
    public ContextMappingIterator(ContextMappingFunction action, IXPathContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _base = context.CurrentIterator ?? throw new ArgumentException("The context has no current iterator", nameof(context));
        _action = action ?? throw new ArgumentNullException(nameof(action));
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        IItem? nextItem;
        while (true)
        {
            if (_stepIterator is not null)
            {
                nextItem = _stepIterator.Next();
                if (nextItem is not null)
                {
                    break;
                }
                _stepIterator = null;
            }
            if (_base.Next() is not null)
            {
                _stepIterator = _action(_context);
                nextItem = _stepIterator.Next();
                if (nextItem is null)
                {
                    _stepIterator = null;
                }
                else
                {
                    break;
                }
            }
            else
            {
                _stepIterator = null;
                return null;
            }
        }
        return nextItem;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        _stepIterator?.Dispose();
    }
}
