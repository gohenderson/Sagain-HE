// Ported from net/sf/saxon/expr/flwor/WhereClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;

namespace Sagain.Expr.Flwor;

/// <summary>The tuple stream of a <c>where</c> clause: the tuples of the base stream for which the condition is true.</summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="predicate">The condition.</param>
internal sealed class WhereClausePull(TuplePull @base, BooleanEvaluator predicate) : TuplePull
{
    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        while (@base.NextTuple(context))
        {
            if (predicate(context))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override void Close() => @base.Close();
}
