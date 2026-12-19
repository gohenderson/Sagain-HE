// Ported from net/sf/saxon/expr/flwor/DiagnosticClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Expr.Flwor;

/// <summary>
/// The tuple stream of a <see cref="DiagnosticClause"/>: for each tuple of the base stream, writes the
/// items of the clause's expression to the trace function's destination, labelled
/// <c>FLWOR&lt;- tuple/item</c>.
/// </summary>
/// <param name="base">The stream of the clauses before it.</param>
/// <param name="diagClause">The trace clause.</param>
internal sealed class DiagnosticClausePull(TuplePull @base, DiagnosticClause diagClause) : TuplePull
{
    private int _tupleSeq = 1;

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (!@base.NextTuple(context))
        {
            return false;
        }
        // The Java writes to the destination without testing for null, so a query with a trace
        // clause fails with NullPointerException when the trace function's destination is set to
        // null (SAXON-BUGS.md 135). The port writes nothing then, as fn:trace does.
        var output = (context ?? throw new ArgumentNullException(nameof(context))).Controller?.TraceFunctionDestination;
        if (output is not null)
        {
            using var val = diagClause.Evaluator(context);
            var pos = 1;
            while (val.Next() is { } item)
            {
                Functions.Trace.TraceItem(item, "FLWOR<- " + _tupleSeq + "/" + pos++, output);
            }
        }
        _tupleSeq++;
        return true;
    }

    /// <inheritdoc/>
    public override void Close() => @base.Close();
}
