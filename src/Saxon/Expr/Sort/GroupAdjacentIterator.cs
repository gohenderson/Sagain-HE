// Ported from net/sf/saxon/expr/sort/GroupAdjacentIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>The groups of <c>group-adjacent</c>: runs of adjacent items with equal keys.</summary>
internal class GroupAdjacentIterator : IGroupIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly PullEvaluator _select;
    private readonly IFocusIterator _population;
    private readonly Expression _keyExpression;
    private readonly IStringCollator? _collator;
    private readonly IXPathContext _baseContext;
    private readonly XPathContextMinor _runningContext;
    private CompositeAtomicKey? _currentComparisonKey;
    private IAtomicSequence? _currentKey;
    private List<IItem>? _currentMembers;
    private CompositeAtomicKey? _nextComparisonKey;
    private List<AtomicValue>? _nextKey;
    private IItem? _nextItem;
    private IItem? _current;
    private readonly bool _composite;

    /// <summary>Creates the iterator, reading the first item.</summary>
    /// <param name="select">The evaluator of the population.</param>
    /// <param name="keyExpression">The grouping key.</param>
    /// <param name="baseContext">The dynamic context.</param>
    /// <param name="collator">The collation for string keys.</param>
    /// <param name="composite">Whether the key is composite.</param>
    public GroupAdjacentIterator(PullEvaluator select, Expression keyExpression, IXPathContext baseContext,
                                 IStringCollator? collator, bool composite)
    {
        _select = select ?? throw new ArgumentNullException(nameof(select));
        _keyExpression = keyExpression;
        _baseContext = baseContext ?? throw new ArgumentNullException(nameof(baseContext));
        _runningContext = baseContext.NewMinorContext();
        _population = _runningContext.TrackFocus(select(baseContext));
        _collator = collator;
        _composite = composite;
        _nextItem = _population.Next();
        if (_nextItem is not null)
        {
            _nextKey = GetKey(_runningContext);
            _nextComparisonKey = GetComparisonKey(_nextKey, _baseContext);
        }
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    /// <remarks>Counts the groups with a second iterator.</remarks>
    public int GetLength() =>
        Count.SteppingCount(new GroupAdjacentIterator(_select, _keyExpression, _baseContext, _collator, _composite));

    private List<AtomicValue> GetKey(IXPathContext context)
    {
        var key = new List<AtomicValue>();
        var iter = _keyExpression.Iterate(context);
        AtomicValue? val;
        while ((val = (AtomicValue?)iter.Next()) is not null)
        {
            key.Add(val);
        }
        return key;
    }

    private CompositeAtomicKey GetComparisonKey(List<AtomicValue> key, IXPathContext keyContext)
    {
        var ckey = new List<IAtomicMatchKey>(key.Count);
        foreach (var aKey in key)
        {
            ckey.Add(aKey.IsNaN
                ? AtomicSortComparer.CollationKeyNaN
                : aKey.GetXPathMatchKey(_collator!, keyContext.ImplicitTimezone, 31)!);
        }
        return new CompositeAtomicKey(ckey);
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
            var newKey = GetKey(_runningContext);
            var newComparisonKey = GetComparisonKey(newKey, _baseContext);
            try
            {
                if (newComparisonKey.Equals(_currentComparisonKey))
                {
                    _currentMembers.Add(nextCandidate);
                }
                else
                {
                    _nextItem = nextCandidate;
                    _nextComparisonKey = newComparisonKey;
                    _nextKey = newKey;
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
        _nextKey = null;
    }

    /// <inheritdoc/>
    public IAtomicSequence? CurrentGroupingKey => _currentKey;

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
        _currentKey = _nextKey!.Count == 1 ? _nextKey[0] : new AtomicArray(_nextKey);
        _currentComparisonKey = _nextComparisonKey;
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
