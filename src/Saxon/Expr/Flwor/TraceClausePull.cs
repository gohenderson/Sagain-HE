// Ported from net/sf/saxon/expr/flwor/TraceClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Expr.Flwor;

/// <summary>The tuple stream of a <see cref="TraceClause"/>: tells the trace listener as each tuple is read.</summary>
/// <param name="base">The stream of the clause traced.</param>
/// <param name="traceClause">The trace clause.</param>
/// <param name="baseClause">The clause traced.</param>
public sealed class TraceClausePull(TuplePull @base, TraceClause traceClause, Clause baseClause) : TuplePull
{
    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        if (controller.IsTracing)
        {
            var baseInfo = new ClauseInfo(baseClause) { NamespaceResolver = traceClause.NamespaceResolver };
            controller.TraceListener!.Enter(baseInfo, baseClause.GetTraceInfo(), context);
            var b = @base.NextTuple(context);
            controller.TraceListener!.Leave(baseInfo);
            return b;
        }
        return @base.NextTuple(context);
    }

    /// <inheritdoc/>
    public override void Close() => @base.Close();
}
