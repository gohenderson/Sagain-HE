// Ported from net/sf/saxon/expr/sort/GroupBreakingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// The groups of XSLT 4.0's <c>split-when</c>: a new group starts where a function, given the
/// current group and the next item, returns true.
/// </summary>
internal class GroupBreakingIterator : ILookaheadIterator, IGroupIterator
{
    private readonly IFocusIterator _population;
    private readonly IFunctionItem _breakWhen;
    private readonly XPathContextMinor _runningContext;
    private List<IItem>? _currentMembers;
    private IItem? _nextItem;
    private IItem? _current;

    /// <summary>Creates the iterator, reading the first item.</summary>
    /// <param name="select">The evaluator of the population.</param>
    /// <param name="breakWhen">The function that says where a group ends.</param>
    /// <param name="baseContext">The dynamic context.</param>
    public GroupBreakingIterator(PullEvaluator select, IFunctionItem breakWhen, IXPathContext baseContext)
    {
        if (select is null)
        {
            throw new ArgumentNullException(nameof(select));
        }
        if (baseContext is null)
        {
            throw new ArgumentNullException(nameof(baseContext));
        }
        _breakWhen = breakWhen;
        _runningContext = baseContext.NewMinorContext();
        _population = _runningContext.TrackFocus(select(baseContext));
        _nextItem = _population.Next();
    }

    private void Advance()
    {
        _currentMembers = new List<IItem>(20) { _current! };
        while (true)
        {
            var nextCandidate = _population.Next();
            if (nextCandidate is null)
            {
                break;
            }
            var result = _breakWhen.Call(_runningContext, [SequenceExtent.MakeSequenceExtent(_currentMembers), nextCandidate]).Head();
            try
            {
                if (!((BooleanValue)result!).BoolValue)
                {
                    _currentMembers.Add(nextCandidate);
                }
                else
                {
                    _nextItem = nextCandidate;
                    return;
                }
            }
            catch (InvalidCastException)
            {
                throw new XPathException("Grouping key values are of non-comparable types")
                    .AsTypeError()
                    .WithXPathContext(_runningContext);
            }
        }
        _nextItem = null;
    }

    /// <inheritdoc/>
    public IAtomicSequence? CurrentGroupingKey => null;

    /// <inheritdoc/>
    public IGroundedValue CurrentGroup() => SequenceExtent.MakeSequenceExtent(_currentMembers!);

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => _nextItem is not null;

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_nextItem is null)
        {
            _current = null;
            return null;
        }
        _current = _nextItem;
        Advance();
        return _current;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _population.Dispose();
        GC.SuppressFinalize(this);
    }
}
