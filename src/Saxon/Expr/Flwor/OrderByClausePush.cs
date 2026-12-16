// Ported from net/sf/saxon/expr/flwor/OrderByClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The push-mode tuple stream of an <c>order by</c> clause: keeps every tuple with its sort key
/// values, and when the stream closes, sorts them and passes them on in order.
/// </summary>
internal sealed class OrderByClausePush : TuplePush
{
    private readonly TuplePush _destination;
    private readonly OrderByClause _orderByClause;
    private readonly TupleExpression _tupleExpr;
    private readonly IAtomicComparer[] _comparers;
    private readonly IXPathContext _context;
    private readonly List<ItemToBeSorted> _tupleArray = new(100);
    private int _position;

    /// <summary>Makes the stream.</summary>
    /// <param name="outputter">The outputter.</param>
    /// <param name="destination">The next clause's stream.</param>
    /// <param name="tupleExpr">The expression that captures a tuple's variables.</param>
    /// <param name="orderBy">The clause.</param>
    /// <param name="context">The dynamic context.</param>
    public OrderByClausePush(IOutputter outputter, TuplePush destination, TupleExpression tupleExpr, OrderByClause orderBy,
        IXPathContext context)
        : base(outputter)
    {
        _destination = destination;
        _tupleExpr = tupleExpr;
        _orderByClause = orderBy ?? throw new ArgumentNullException(nameof(orderBy));
        _context = context;
        // As in OrderByClausePull, the comparers were made at compile time.
        var suppliedComparers = orderBy.AtomicComparers
            ?? throw new InvalidOperationException("The order by clause's comparers weren't made at compile time");
        _comparers = new IAtomicComparer[suppliedComparers.Count];
        for (var n = 0; n < _comparers.Length; n++)
        {
            _comparers[n] = suppliedComparers[n].ProvideContext(context);
        }
    }

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        var tuple = _tupleExpr.EvaluateTuple(context);
        var sortKeyDefinitions = _orderByClause.SortKeyDefinitions;
        var itbs = new ItemToBeSorted(sortKeyDefinitions.Size) { Value = tuple };
        for (var i = 0; i < sortKeyDefinitions.Size; i++)
        {
            itbs.SortKeyValues[i] = _orderByClause.EvaluateSortKey(i, context);
        }
        itbs.OriginalPosition = ++_position;
        _tupleArray.Add(itbs);
    }

    /// <inheritdoc/>
    public override void Close()
    {
        ItemToBeSorted[] sorted;
        try
        {
            // The stable sort OrderByClausePull uses (the Java's List.sort is stable too).
            sorted = Functions.SortBy.StableSort(_tupleArray.ToArray(), (a, b) =>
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
        }
        catch (InvalidCastException e)
        {
            throw new XPathException("Non-comparable types found while sorting: " + e.Message, "XPTY0004").AsTypeError();
        }
        foreach (var itbs in sorted)
        {
            _tupleExpr.SetCurrentTuple(_context, (FlworTuple<ISequence>)itbs.Value!);
            _destination.ProcessTuple(_context);
        }
        _destination.Close();
    }
}
