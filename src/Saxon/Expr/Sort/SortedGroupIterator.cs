// Ported from net/sf/saxon/expr/sort/SortedGroupIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr.Sort;

/// <summary>Groups sorted by the <c>xsl:sort</c> keys of an <c>xsl:for-each-group</c>.</summary>
internal class SortedGroupIterator : SortedIterator, IGroupIterator
{
    /// <summary>Creates the iterator.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="base">The unsorted groups.</param>
    /// <param name="sortKeyEvaluator">What evaluates the sort keys.</param>
    /// <param name="comparators">The comparers, one for each sort key.</param>
    public SortedGroupIterator(IXPathContext context, IGroupIterator @base, ISortKeyEvaluator sortKeyEvaluator,
                               IAtomicComparer[] comparators)
        : base(context, @base, sortKeyEvaluator, comparators, true)
    {
        SetHostLanguage(HostLanguage.XSLT);
    }

    /// <inheritdoc/>
    /// <remarks>Each sort key is evaluated with the group current, and the group and its key are kept.</remarks>
    protected override IList<ObjectToBeSorted> BuildArray()
    {
        var @base = BaseIterator;
        var values = new List<ObjectToBeSorted>(SequenceTool.SupportsGetLength(@base) ? SequenceTool.GetLength(@base) : 100);
        var c2 = Context.NewContext();
        c2.CurrentIterator = (IFocusIterator)@base;
        var groupIter = (IGroupIterator)((FocusTrackingIterator)@base).UnderlyingIterator;
        c2.SetCurrentGroupIterator(groupIter);
        IItem? item;
        while ((item = @base.Next()) is not null)
        {
            var gtbs = new GroupToBeSorted(Comparators.Count) { Value = item };
            for (var n = 0; n < Comparators.Count; n++)
            {
                gtbs.SortKeyValues[n] = SortKeyEvaluator.EvaluateSortKey(n, c2);
            }
            gtbs.OriginalPosition = values.Count;
            gtbs.CurrentGroupingKey = groupIter.CurrentGroupingKey;
            gtbs.CurrentGroup = groupIter.CurrentGroup();
            values.Add(gtbs);
        }
        return values;
    }

    /// <inheritdoc/>
    public IAtomicSequence? CurrentGroupingKey => ((GroupToBeSorted)GetValue(Position - 1)).CurrentGroupingKey;

    /// <inheritdoc/>
    public IGroundedValue CurrentGroup() => ((GroupToBeSorted)GetValue(Position - 1)).CurrentGroup!;
}
