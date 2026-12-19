// Ported from net/sf/saxon/expr/flwor/GroupByClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The push-mode tuple stream of a <c>group by</c> clause: puts each tuple in its group, and when
/// the stream closes, passes on one tuple for each group.
/// </summary>
/// <remarks>The groups come in the order of their first tuples, as from
/// <see cref="GroupByClausePull"/>; the Java's come from a <c>HashMap</c> (ARCHITECTURE.md,
/// <c>net.sf.saxon.expr.flwor</c>, "Differences").
/// Not ported: <c>addToGroup</c>, a few lines inlined in <see cref="ProcessTuple"/>.</remarks>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="groupBy">The clause.</param>
/// <param name="context">The dynamic context.</param>
internal sealed class GroupByClausePush(IOutputter outputter, TuplePush destination, GroupByClause groupBy, IXPathContext context)
    : TuplePush(outputter)
{
    private readonly Dictionary<GroupByClause.TupleComparisonKey, List<GroupByClause.ObjectToBeGrouped>> _map = [];
    private readonly List<List<GroupByClause.ObjectToBeGrouped>> _groups = [];

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        var groupingTupleExpr = groupBy.GroupingTupleExpression;
        var retainedTupleExpr = groupBy.RetainedTupleExpression;
        var groupingValues = groupingTupleExpr.EvaluateItemAllAtomic(context).Values;
        var otbg = new GroupByClause.ObjectToBeGrouped(
            new FlworTuple<Value.AtomicValue>(groupingValues), retainedTupleExpr.EvaluateTuple(context));
        var key = groupBy.GetComparisonKey(otbg.GroupingValues, context);
        if (_map.TryGetValue(key, out var group))
        {
            group.Add(otbg);
        }
        else
        {
            group = [otbg];
            _map[key] = group;
            _groups.Add(group);
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        foreach (var group in _groups)
        {
            groupBy.ProcessGroup(group, context);
            destination.ProcessTuple(context);
        }
        destination.Close();
    }
}
