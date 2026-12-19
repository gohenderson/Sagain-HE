// Ported from net/sf/saxon/expr/flwor/TraceClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The push-mode tuple stream of a tracing clause, which the tracing code injector puts after
/// each clause: tells the trace listener as each tuple passes.
/// </summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="traceClause">The tracing clause.</param>
/// <param name="baseClause">The clause being traced.</param>
internal sealed class TraceClausePush(IOutputter outputter, TuplePush destination, TraceClause traceClause, Clause baseClause)
    : TuplePush(outputter)
{
    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        if (controller.IsTracing)
        {
            var baseInfo = new ClauseInfo(baseClause) { NamespaceResolver = traceClause.NamespaceResolver };
            controller.TraceListener!.Enter(baseInfo, baseClause.GetTraceInfo(), context);
            destination.ProcessTuple(context);
            controller.TraceListener!.Leave(baseInfo);
        }
        else
        {
            destination.ProcessTuple(context);
        }
    }

    /// <inheritdoc/>
    public override void Close() => destination.Close();
}
