// Ported from net/sf/saxon/expr/flwor/CountClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>The push-mode tuple stream of a <c>count</c> clause: numbers the tuples from 1.</summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="countClause">The clause.</param>
internal sealed class CountClausePush(IOutputter outputter, TuplePush destination, CountClause countClause) : TuplePush(outputter)
{
    private readonly int _slot = (countClause ?? throw new ArgumentNullException(nameof(countClause))).RangeVariable.LocalSlotNumber;
    private int _count;

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        context.SetLocalVariable(_slot, new Int64Value(++_count));
        destination.ProcessTuple(context);
    }

    /// <inheritdoc/>
    public override void Close() => destination.Close();
}
