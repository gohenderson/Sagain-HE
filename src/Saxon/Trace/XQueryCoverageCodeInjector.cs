// Ported from net/sf/saxon/trace/XQueryCoverageCodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Trace;

/// <summary>
/// The code injector for coverage of a query (the command line's <c>-TC</c>): wraps every
/// expression for tracing, and records the lines that can be executed.
/// </summary>
internal class XQueryCoverageCodeInjector : TraceCodeInjector
{
    /// <summary>The lines that can be executed, by module.</summary>
    public Dictionary<string, CoverageRecord> Histograms { get; } = [];

    /// <inheritdoc/>
    protected override bool IsApplicable(Expression exp)
    {
        if (exp is not null)
        {
            GatherTracePoints(exp);
            // Bug 110: the Java wraps every expression, including the step of a
            // SimpleStepExpression, which must stay an AxisExpression, so any query with a path
            // such as //item fails with a ClassCastException. The port leaves that step alone.
            return !(exp.ParentExpression is SimpleStepExpression s && ReferenceEquals(s.Step, exp));
        }
        return false;
    }

    private void GatherTracePoints(Expression expr)
    {
        if (expr is TraceExpression te)
        {
            if (te.Body is ComponentTracer ct)
            {
                GatherTracePoints(ct.Body);
            }
            else
            {
                var loc = expr.Location;
                if (loc?.SystemId is not null && loc.LineNumber > 0)
                {
                    if (!Histograms.TryGetValue(loc.SystemId, out var record))
                    {
                        record = new CoverageRecord();
                        Histograms[loc.SystemId] = record;
                    }
                    record.AddLocation(loc.LineNumber);
                }
            }
        }
        foreach (var o in expr.Operands())
        {
            GatherTracePoints(o.ChildExpression);
        }
    }
}
