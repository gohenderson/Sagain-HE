// Ported from net/sf/saxon/expr/flwor/ForClauseOuterPull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The tuple stream of a <c>for ... allowing empty</c> clause: as a <c>for</c> clause, except
/// that an empty sequence gives one tuple with the variable empty (and the position 0).
/// </summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="forClause">The clause.</param>
internal class ForClauseOuterPull(TuplePull @base, ForClause forClause) : ForClausePull(@base, forClause)
{
    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        while (true)
        {
            IItem? next;
            if (CurrentIteration is null)
            {
                if (!Base.NextTuple(context))
                {
                    return false;
                }
                CurrentIteration = SequenceTool.FocusTracker(
                    ForClause.Sequence.MakeElaborator().ElaborateForPull()(context));
                next = CurrentIteration.Next();
                if (next is null)
                {
                    context.SetLocalVariable(ForClause.RangeVariable.LocalSlotNumber, EmptySequence.Instance);
                    if (ForClause.PositionVariable is not null)
                    {
                        context.SetLocalVariable(ForClause.PositionVariable.LocalSlotNumber, Int64Value.Zero);
                    }
                    CurrentIteration = null;
                    return true;
                }
            }
            else
            {
                next = CurrentIteration.Next();
            }
            if (next is not null)
            {
                context.SetLocalVariable(ForClause.RangeVariable.LocalSlotNumber, next);
                if (ForClause.PositionVariable is not null)
                {
                    context.SetLocalVariable(ForClause.PositionVariable.LocalSlotNumber,
                        new Int64Value(CurrentIteration.Position, BuiltInAtomicType.NonNegativeInteger));
                }
                return true;
            }
            CurrentIteration = null;
        }
    }
}
