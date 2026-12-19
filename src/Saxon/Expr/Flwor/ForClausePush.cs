// Ported from net/sf/saxon/expr/flwor/ForClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>The push-mode tuple stream of a <c>for</c> clause: one tuple for each item of the sequence, for each incoming tuple.</summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="forClause">The clause.</param>
internal class ForClausePush(IOutputter outputter, TuplePush destination, ForClause forClause) : TuplePush(outputter)
{
    /// <summary>The next clause's stream.</summary>
    protected TuplePush Destination { get; } = destination;

    /// <summary>The clause.</summary>
    protected ForClause ForClause { get; } = forClause ?? throw new ArgumentNullException(nameof(forClause));

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var iter = ForClause.GetIterator(context);
        var pos = 0;
        for (var next = iter.Next(); next is not null; next = iter.Next())
        {
            context.SetLocalVariable(ForClause.RangeVariable.LocalSlotNumber, next);
            if (ForClause.PositionVariable is not null)
            {
                context.SetLocalVariable(ForClause.PositionVariable.LocalSlotNumber, Int64Value.MakeIntegerValue(++pos));
            }
            Destination.ProcessTuple(context);
        }
    }

    /// <inheritdoc/>
    public override void Close() => Destination.Close();
}
