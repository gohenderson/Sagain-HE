// Ported from net/sf/saxon/expr/flwor/ReturnClauseIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Om;

namespace Sagain.Expr.Flwor;

/// <summary>Evaluates a FLWOR expression's return clause for each tuple of the stream and gives the items.</summary>
/// <param name="base">The tuple stream.</param>
/// <param name="returnAction">Evaluates the return clause.</param>
/// <param name="context">The dynamic context.</param>
internal sealed class ReturnClauseIterator(TuplePull @base, PullEvaluator returnAction, IXPathContext context) : ISequenceIterator
{
    private ISequenceIterator? _results;

    /// <inheritdoc/>
    public IItem? Next()
    {
        while (true)
        {
            if (_results is not null)
            {
                var nextItem = _results.Next();
                if (nextItem is not null)
                {
                    return nextItem;
                }
                _results = null;
            }
            if (@base.NextTuple(context))
            {
                _results = returnAction(context);
                var nextItem = _results.Next();
                if (nextItem is not null)
                {
                    return nextItem;
                }
                _results = null;
            }
            else
            {
                _results = null;
                return null;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _results?.Dispose();
        @base.Close();
    }
}
