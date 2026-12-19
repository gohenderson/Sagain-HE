// Ported from net/sf/saxon/expr/sort/SortedIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Expr.Sort;

/// <summary>An iterator over a sequence in sorted order: it reads and sorts the whole sequence first.</summary>
/// <remarks>
/// The sort is the stable merge sort used by <c>fn:sort-by</c>, which makes the same comparisons
/// as the Java's <c>Arrays.sort</c>. Sort keys are evaluated in temporary output state, as in
/// the Java.
/// </remarks>
internal class SortedIterator : ISequenceIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private readonly ISortKeyEvaluator _sortKeyEvaluator;
    private readonly IAtomicComparer[] _comparators;
    private ObjectToBeSorted[] _values = [];
    private int _count = -1;
    private readonly IXPathContext _context;
    private HostLanguage _hostLanguage;

    /// <summary>Makes the iterator.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="base">The sequence to sort.</param>
    /// <param name="sortKeyEvaluator">What evaluates the sort keys.</param>
    /// <param name="comparators">A comparer for each sort key.</param>
    /// <param name="createNewContext">Whether the sort keys are evaluated with each item as the context item.</param>
    public SortedIterator(IXPathContext context, ISequenceIterator @base, ISortKeyEvaluator sortKeyEvaluator,
        IAtomicComparer[] comparators, bool createNewContext)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (comparators is null)
        {
            throw new ArgumentNullException(nameof(comparators));
        }
        if (createNewContext)
        {
            var minor = context.NewMinorContext();
            minor.TemporaryOutputState = StandardNames.XslSort;
            _context = minor;
            _base = minor.TrackFocus(@base);
        }
        else
        {
            _context = context;
            _base = @base;
        }
        _sortKeyEvaluator = sortKeyEvaluator;
        _comparators = new IAtomicComparer[comparators.Length];
        for (var n = 0; n < comparators.Length; n++)
        {
            _comparators[n] = comparators[n].ProvideContext(context);
        }
    }

    /// <summary>Sets the host language, which decides the error code for values that can't be compared.</summary>
    /// <param name="language">The language.</param>
    public void SetHostLanguage(HostLanguage language) => _hostLanguage = language;

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext
    {
        get
        {
            if (Position < 0)
            {
                return false;
            }
            if (_count < 0)
            {
                if (_base is ILookaheadIterator { SupportsHasNext: true } la)
                {
                    return la.HasNext;
                }
                DoSort();
                return _count > 0;
            }
            return Position < _count;
        }
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (Position < 0)
        {
            return null;
        }
        if (_count < 0)
        {
            DoSort();
        }
        if (Position < _count)
        {
            return (IItem?)_values[Position++].Value;
        }
        Position = -1;
        return null;
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    public int GetLength()
    {
        if (_count < 0)
        {
            DoSort();
        }
        return _count;
    }

    /// <summary>The iterator over the items to sort.</summary>
    protected ISequenceIterator BaseIterator => _base;

    /// <summary>The dynamic context the sort keys are evaluated in.</summary>
    protected IXPathContext Context => _context;

    /// <summary>The comparers, one for each sort key.</summary>
    protected IReadOnlyList<IAtomicComparer> Comparators => _comparators;

    /// <summary>What evaluates the sort keys.</summary>
    protected ISortKeyEvaluator SortKeyEvaluator => _sortKeyEvaluator;

    /// <summary>The position of the item last returned (1-based), or -1 once the end is reached.</summary>
    protected int Position { get; private set; }

    /// <summary>The value at a position of the sorted array (0-based).</summary>
    /// <param name="index">The position.</param>
    protected ObjectToBeSorted GetValue(int index) => _values[index];

    /// <summary>
    /// Reads the items, with their sort keys, into the array to be sorted (Java
    /// <c>buildArray</c>, which sets the fields <c>values</c> and <c>count</c>).
    /// </summary>
    /// <returns>The objects to sort.</returns>
    protected virtual IList<ObjectToBeSorted> BuildArray()
    {
        var list = new List<ObjectToBeSorted>(SequenceTool.SupportsGetLength(_base) ? SequenceTool.GetLength(_base) : 100);
        IItem? item;
        while ((item = _base.Next()) is not null)
        {
            var itbs = new ItemToBeSorted(_comparators.Length) { Value = item };
            for (var n = 0; n < _comparators.Length; n++)
            {
                itbs.SortKeyValues[n] = _sortKeyEvaluator.EvaluateSortKey(n, _context);
            }
            itbs.OriginalPosition = list.Count;
            list.Add(itbs);
        }
        return list;
    }

    private void DoSort()
    {
        var list = BuildArray();
        _values = new ObjectToBeSorted[list.Count];
        list.CopyTo(_values, 0);
        _count = _values.Length;
        if (_count < 2)
        {
            return;
        }
        try
        {
            _values = Functions.SortBy.StableSort(_values, (a, b) =>
            {
                for (var i = 0; i < _comparators.Length; i++)
                {
                    var comp = _comparators[i].CompareAtomicValues(a.SortKeyValues[i], b.SortKeyValues[i]);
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
            throw new XPathException("Non-comparable types found while sorting: " + e.Message)
                .WithErrorCode(_hostLanguage == HostLanguage.XSLT ? "XTDE1030" : "XPTY0004");
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
