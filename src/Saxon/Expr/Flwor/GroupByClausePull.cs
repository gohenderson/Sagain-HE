// Ported from net/sf/saxon/expr/flwor/GroupByClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Flwor;

/// <summary>
/// The tuple stream of a <c>group by</c> clause: reads every tuple of the base stream, groups
/// them by their keys, and gives one tuple for each group. The groups come in the order of
/// their first tuples; the Java's come in its <c>HashMap</c>'s order (the order is
/// implementation-dependent: ARCHITECTURE.md, "Differences").
/// </summary>
/// <param name="source">The stream of the clauses before it.</param>
/// <param name="groupByClause">The clause.</param>
public sealed class GroupByClausePull(TuplePull source, GroupByClause groupByClause) : TuplePull
{
    private List<List<GroupByClause.ObjectToBeGrouped>>? _groups;
    private int _next;

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (_groups is null)
        {
            var groupingTupleExpr = groupByClause.GroupingTupleExpression;
            var retainedTupleExpr = groupByClause.RetainedTupleExpression;
            var map = new Dictionary<GroupByClause.TupleComparisonKey, List<GroupByClause.ObjectToBeGrouped>>();
            var groups = new List<List<GroupByClause.ObjectToBeGrouped>>();
            while (source.NextTuple(context))
            {
                var groupingValues = groupingTupleExpr.EvaluateItemAllAtomic(context).Values;
                var otbg = new GroupByClause.ObjectToBeGrouped(
                    new FlworTuple<Value.AtomicValue>(groupingValues), retainedTupleExpr.EvaluateTuple(context));
                var key = groupByClause.GetComparisonKey(otbg.GroupingValues, context);
                if (map.TryGetValue(key, out var group))
                {
                    group.Add(otbg);
                }
                else
                {
                    group = [otbg];
                    map[key] = group;
                    groups.Add(group);
                }
            }
            _groups = groups;
        }
        if (_next < _groups.Count)
        {
            groupByClause.ProcessGroup(_groups[_next++], context);
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override void Close()
    {
        source.Close();
        _groups = null;
    }
}
