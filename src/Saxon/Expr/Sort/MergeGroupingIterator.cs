// Ported from net/sf/saxon/expr/sort/MergeGroupingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>
/// Groups the merged input of <c>xsl:merge</c> by merge key: iterates over the first item of
/// each group, and gives the group (as a whole and for each named source) and its key.
/// </summary>
public sealed class MergeGroupingIterator : IGroupIterator, ILookaheadIterator, ILastPositionFinder
{
    private readonly IMergeInputIterator _baseItr;
    private ItemWithMergeKeys? _currenti;
    private ItemWithMergeKeys? _nextItem;
    private List<IItem>? _currentMembers;
    private Dictionary<string, List<IItem>>? _currentSourceMembers;
    private readonly IComparer<ItemWithMergeKeys> _comparer;
    private readonly ILastPositionFinder? _lastPositionFinder;

    /// <summary>Groups a merged input.</summary>
    /// <param name="p1">The merged input.</param>
    /// <param name="comp">How the merge keys compare.</param>
    /// <param name="lpf">Gives the number of groups, or null.</param>
    public MergeGroupingIterator(IMergeInputIterator p1, IComparer<ItemWithMergeKeys> comp, ILastPositionFinder? lpf)
    {
        _baseItr = p1 ?? throw new ArgumentNullException(nameof(p1));
        _nextItem = p1.Next();
        if (_nextItem is not null)
        {
            CompositeMergeKey = _nextItem.SortKeyValues;
        }
        _comparer = comp ?? throw new ArgumentNullException(nameof(comp));
        _lastPositionFinder = lpf;
    }

    private void Advance()
    {
        _currentMembers = new List<IItem>(20);
        _currentSourceMembers = new Dictionary<string, List<IItem>>(20);
        var currentItem = _currenti!.BaseItem;
        var source = _currenti.SourceName;
        _currentMembers.Add(currentItem);
        if (source is not null)
        {
            _currentSourceMembers[source] = [currentItem];
        }
        while (true)
        {
            var nextCandidate = _baseItr.Next();
            if (nextCandidate is null)
            {
                _nextItem = null;
                return;
            }
            try
            {
                var c = _comparer.Compare(_currenti, nextCandidate);
                if (c == 0)
                {
                    currentItem = nextCandidate.BaseItem;
                    source = nextCandidate.SourceName;
                    _currentMembers.Add(currentItem);
                    if (source is not null)
                    {
                        if (!_currentSourceMembers.TryGetValue(source, out var list))
                        {
                            list = [];
                            _currentSourceMembers[source] = list;
                        }
                        list.Add(currentItem);
                    }
                }
                else if (c > 0)
                {
                    var keys = nextCandidate.SortKeyValues;
                    throw new XPathException(
                        "Merge input for source " + source + " is not ordered according to merge key, detected at key value: " +
                        "[" + string.Join(", ", keys.Select(k => k.ToString())) + "]", "XTDE2220");
                }
                else
                {
                    _nextItem = nextCandidate;
                    return;
                }
            }
            catch (InvalidCastException)
            {
                throw new XPathException("Merge key values are of non-comparable types ("
                                         + SaxonType.DisplayTypeName(currentItem) + " and " +
                                         SaxonType.DisplayTypeName(nextCandidate.BaseItem) + ')', "XTTE2230").AsTypeError();
            }
        }
    }

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => _nextItem is not null;

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_nextItem is null)
        {
            _currenti = null;
            return null;
        }
        _currenti = _nextItem;
        CompositeMergeKey = _nextItem.SortKeyValues;
        Advance();
        return _currenti.BaseItem;
    }

    /// <inheritdoc/>
    public void Dispose() => _baseItr.Dispose();

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    public int GetLength() => _lastPositionFinder!.GetLength();

    /// <summary>Not available: a merge group has a composite merge key instead.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public IAtomicSequence? CurrentGroupingKey => throw new NotSupportedException();

    /// <summary>The merge key of the current group: one value for each <c>xsl:merge-key</c>.</summary>
    public IReadOnlyList<IGroundedValue>? CompositeMergeKey { get; private set; }

    /// <inheritdoc/>
    public IGroundedValue CurrentGroup() => SequenceExtent.MakeSequenceExtent(_currentMembers!);

    /// <summary>The items of the current group that came from a named merge source.</summary>
    /// <param name="source">The source's name.</param>
    public ISequenceIterator IterateCurrentGroup(string source)
    {
        if (_currentSourceMembers is null || !_currentSourceMembers.TryGetValue(source, out var sourceMembers))
        {
            return EmptyIterator.Instance;
        }
        return new ListIterator<IItem>(sourceMembers);
    }
}
