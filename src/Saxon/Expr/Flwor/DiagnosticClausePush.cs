// Ported from net/sf/saxon/expr/flwor/DiagnosticClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The push-mode tuple stream of Saxon's <c>trace</c> clause: writes each tuple's items to the
/// trace function's destination, labelled <c>FLWOR-&gt;</c> (the pull stream's are
/// <c>FLWOR&lt;-</c>), then passes the tuple on.
/// </summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="diagClause">The clause.</param>
internal sealed class DiagnosticClausePush(IOutputter outputter, TuplePush destination, DiagnosticClause diagClause) : TuplePush(outputter)
{
    private int _tupleSeq = 1;

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        // As in DiagnosticClausePull, nothing is written when the trace function's destination
        // is null, where the Java throws NullPointerException (SAXON-BUGS.md 135).
        var output = (context ?? throw new ArgumentNullException(nameof(context))).Controller?.TraceFunctionDestination;
        if (output is not null)
        {
            using var val = diagClause.Evaluator(context);
            var pos = 1;
            while (val.Next() is { } item)
            {
                Functions.Trace.TraceItem(item, "FLWOR-> " + _tupleSeq + "/" + pos++, output);
            }
        }
        destination.ProcessTuple(context);
        _tupleSeq++;
    }

    /// <inheritdoc/>
    public override void Close() => destination.Close();
}
