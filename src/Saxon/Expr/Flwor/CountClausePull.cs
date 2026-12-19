// Ported from net/sf/saxon/expr/flwor/CountClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>The tuple stream of a <c>count</c> clause: each tuple of the base stream, numbered from 1.</summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="countClause">The clause.</param>
internal sealed class CountClausePull(TuplePull @base, CountClause countClause) : TuplePull
{
    private readonly int _slot = countClause.RangeVariable.LocalSlotNumber;
    private int _count;

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (!@base.NextTuple(context))
        {
            _count = 0;
            context.SetLocalVariable(_slot, Int64Value.Zero);
            return false;
        }
        context.SetLocalVariable(_slot, new Int64Value(++_count));
        return true;
    }

    // (The Java's doesn't close the base stream either.)
}
