// Ported from net/sf/saxon/expr/flwor/OrderByClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The tuple stream of an <c>order by</c> clause: reads every tuple of the base stream,
/// sorts them by their keys (stably), and gives them in that order.
/// </summary>
internal sealed class OrderByClausePull : TuplePull
{
    private readonly TuplePull _base;
    private readonly OrderByClause _orderByClause;
    private readonly TupleExpression _tupleExpr;
    private readonly IAtomicComparer[] _comparers;
    private readonly List<ItemToBeSorted> _tupleArray = new(100);
    private int _currentPosition = -1;

    /// <summary>Creates the stream.</summary>
    /// <param name="source">The stream of the clauses before it.</param>
    /// <param name="tupleExpr">The variables of the tuples.</param>
    /// <param name="orderBy">The clause.</param>
    /// <param name="context">The dynamic context.</param>
    public OrderByClausePull(TuplePull source, TupleExpression tupleExpr, OrderByClause orderBy, IXPathContext context)
    {
        _base = source;
        _tupleExpr = tupleExpr;
        _orderByClause = orderBy ?? throw new ArgumentNullException(nameof(orderBy));
        // As in the Java, the comparers were made at compile time (XQuery's keys are always fixed).
        var suppliedComparers = orderBy.AtomicComparers
            ?? throw new InvalidOperationException("The order by clause's comparers weren't made at compile time");
        _comparers = new IAtomicComparer[suppliedComparers.Count];
        for (var n = 0; n < _comparers.Length; n++)
        {
            _comparers[n] = suppliedComparers[n].ProvideContext(context);
        }
    }

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        if (_currentPosition < 0)
        {
            _currentPosition = 0;
            var position = 0;
            while (_base.NextTuple(context))
            {
                var tuple = _tupleExpr.EvaluateTuple(context);
                var sortKeyDefinitions = _orderByClause.SortKeyDefinitions;
                var itbs = new ItemToBeSorted(sortKeyDefinitions.Size) { Value = tuple };
                for (var i = 0; i < sortKeyDefinitions.Size; i++)
                {
                    itbs.SortKeyValues[i] = _orderByClause.EvaluateSortKey(i, context);
                }
                itbs.OriginalPosition = ++position;
                _tupleArray.Add(itbs);
            }
            try
            {
                // The stable sort of fn:sort-by, which makes the same comparisons as the Java's
                // List.sort, so values that can't be compared give the same message.
                var sorted = Functions.SortBy.StableSort(_tupleArray.ToArray(), (a, b) =>
                {
                    for (var i = 0; i < _comparers.Length; i++)
                    {
                        var comp = _comparers[i].CompareAtomicValues(a.SortKeyValues[i], b.SortKeyValues[i]);
                        if (comp != 0)
                        {
                            return comp;
                        }
                    }
                    return a.OriginalPosition - b.OriginalPosition;
                });
                _tupleArray.Clear();
                _tupleArray.AddRange(sorted);
            }
            catch (InvalidCastException e)
            {
                throw new XPathException("Non-comparable types found while sorting: " + e.Message, "XPTY0004").AsTypeError();
            }
        }
        if (_currentPosition < _tupleArray.Count)
        {
            _tupleExpr.SetCurrentTuple(context, (FlworTuple<ISequence>)_tupleArray[_currentPosition++].Value!);
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override void Close() => _base.Close();
}
