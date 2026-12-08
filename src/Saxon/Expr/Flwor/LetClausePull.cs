// Ported from net/sf/saxon/expr/flwor/LetClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Flwor;

/// <summary>The tuple stream of a <c>let</c> clause: each tuple of the base stream, with the variable set.</summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="letClause">The clause.</param>
public sealed class LetClausePull(TuplePull @base, LetClause letClause) : TuplePull
{
    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (!@base.NextTuple(context))
        {
            return false;
        }
        letClause.EvaluateRangeVariable(context);
        return true;
    }

    /// <inheritdoc/>
    public override void Close() => @base.Close();
}
