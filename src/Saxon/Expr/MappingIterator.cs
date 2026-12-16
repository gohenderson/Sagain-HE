// Ported from net/sf/saxon/expr/MappingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// Applies a mapping function to each item of a sequence, and concatenates the sequences that
/// result (a "flat map").
/// </summary>
internal class MappingIterator : ISequenceIterator
{
    private readonly ISequenceIterator _base;
    private readonly MappingFunction _action;
    private ISequenceIterator? _results;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="action">The mapping function.</param>
    public MappingIterator(ISequenceIterator @base, MappingFunction action)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _action = action ?? throw new ArgumentNullException(nameof(action));
    }

    /// <summary>Creates the iterator (Java <c>map</c>).</summary>
    /// <param name="base">The input sequence.</param>
    /// <param name="mappingExpression">The mapping function.</param>
    public static MappingIterator Map(ISequenceIterator @base, MappingFunction mappingExpression) =>
        new(@base, mappingExpression);

    /// <inheritdoc/>
    public IItem? Next()
    {
        IItem? nextItem;
        while (true)
        {
            if (_results is not null)
            {
                nextItem = _results.Next();
                if (nextItem is not null)
                {
                    break;
                }
                _results = null;
            }
            var nextSource = _base.Next();
            if (nextSource is not null)
            {
                var obj = _action(nextSource);
                if (obj is not null)
                {
                    _results = obj;
                    nextItem = _results.Next();
                    if (nextItem is null)
                    {
                        _results = null;
                    }
                    else
                    {
                        break;
                    }
                }
            }
            else
            {
                _results = null;
                return null;
            }
        }
        return nextItem;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _results?.Dispose();
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
