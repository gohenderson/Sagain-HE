// Ported from net/sf/saxon/expr/flwor/ForClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>The tuple stream of a <c>for</c> clause: each tuple of the base stream, once for each item.</summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="forClause">The clause.</param>
internal class ForClausePull(TuplePull @base, ForClause forClause) : TuplePull
{
    /// <summary>The stream of the clauses before it.</summary>
    protected TuplePull Base { get; } = @base;

    /// <summary>The clause.</summary>
    protected ForClause ForClause { get; } = forClause;

    /// <summary>The iteration over the sequence for the current base tuple, or null.</summary>
    protected IFocusIterator? CurrentIteration { get; set; }

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        while (true)
        {
            if (CurrentIteration is null)
            {
                if (!Base.NextTuple(context))
                {
                    return false;
                }
                CurrentIteration = SequenceTool.FocusTracker(ForClause.GetIterator(context));
            }
            var next = CurrentIteration.Next();
            if (next is not null)
            {
                context.SetLocalVariable(ForClause.RangeVariable.LocalSlotNumber, next);
                if (ForClause.PositionVariable is not null)
                {
                    context.SetLocalVariable(ForClause.PositionVariable.LocalSlotNumber, new Int64Value(CurrentIteration.Position));
                }
                return true;
            }
            CurrentIteration = null;
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        Base.Close();
        CurrentIteration?.Dispose();
    }
}
