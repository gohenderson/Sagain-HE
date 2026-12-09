// Ported from net/sf/saxon/expr/sort/SortedIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree.Iter;

namespace Saxon.Expr.Sort;

/// <summary>An iterator over a sequence in sorted order: it reads and sorts the whole sequence first.</summary>
/// <remarks>
/// The sort is the stable merge sort used by <c>fn:sort-by</c>, which makes the same comparisons
/// as the Java's <c>Arrays.sort</c>. The Java's temporary output state (which stops
/// <c>xsl:sort</c> keys writing to the result) isn't ported.
/// </remarks>
public class SortedIterator : ISequenceIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private readonly ISortKeyEvaluator _sortKeyEvaluator;
    private readonly IAtomicComparer[] _comparators;
    private ObjectToBeSorted[] _values = [];
    private int _count = -1;
    private int _position;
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
            if (_position < 0)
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
            return _position < _count;
        }
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_position < 0)
        {
            return null;
        }
        if (_count < 0)
        {
            DoSort();
        }
        if (_position < _count)
        {
            return (IItem?)_values[_position++].Value;
        }
        _position = -1;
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

    private void BuildArray()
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
        _values = list.ToArray();
        _count = _values.Length;
    }

    private void DoSort()
    {
        BuildArray();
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
                .WithErrorCode(_hostLanguage == HostLanguage.Xslt ? "XTDE1030" : "XPTY0004");
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
