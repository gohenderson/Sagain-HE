// Ported from net/sf/saxon/expr/sort/GroupByIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Lib;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// The groups of <c>group-by</c>: every group is formed when the iterator is made, in the order
/// of the first appearance of each key.
/// </summary>
internal class GroupByIterator : IGroupIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _population;
    private readonly IStringCollator? _collator;
    private readonly IXPathContext _keyContext;
    private int _position;
    private readonly object _lock = new();

    /// <summary>Creates the iterator, forming the groups.</summary>
    /// <param name="population">The items to group.</param>
    /// <param name="keyExpression">The grouping key, evaluated with each item as the context item.</param>
    /// <param name="keyContext">The dynamic context.</param>
    /// <param name="collator">The collation for string keys.</param>
    /// <param name="composite">Whether the key is composite.</param>
    public GroupByIterator(ISequenceIterator population, Expression keyExpression, IXPathContext keyContext,
                           IStringCollator? collator, bool composite)
    {
        _population = population;
        KeyExpression = keyExpression;
        _keyContext = keyContext ?? throw new ArgumentNullException(nameof(keyContext));
        _collator = collator;
        Composite = composite;
        if (composite)
        {
            BuildIndexedGroupsComposite();
        }
        else
        {
            BuildIndexedGroups();
        }
    }

    /// <summary>The grouping key.</summary>
    protected Expression KeyExpression { get; }

    /// <summary>The groups, in order.</summary>
    protected List<List<IItem>> Groups { get; } = new(40);

    /// <summary>The groups' keys, in the same order.</summary>
    protected List<IAtomicSequence?> GroupKeys { get; } = new(40);

    /// <summary>Whether the key is composite.</summary>
    protected bool Composite { get; }

    // An item with several key values goes in several groups
    private void BuildIndexedGroups()
    {
        var index = new Dictionary<IAtomicMatchKey, List<IItem>>(40);
        var c2 = _keyContext.NewMinorContext();
        var focus = c2.TrackFocus(_population);
        var implicitTimezone = c2.ImplicitTimezone;
        IItem? item;
        while ((item = focus.Next()) is not null)
        {
            var keys = KeyExpression.Iterate(c2);
            var firstKey = true;
            while (true)
            {
                var key = (AtomicValue?)keys.Next();
                if (key is null)
                {
                    break;
                }
                var comparisonKey = key.IsNaN
                    ? AtomicSortComparer.CollationKeyNaN
                    : key.GetXPathMatchKey(_collator!, implicitTimezone, 40)!;
                if (!index.TryGetValue(comparisonKey, out var g))
                {
                    var newGroup = new List<IItem>(20) { item };
                    Groups.Add(newGroup);
                    GroupKeys.Add(key);
                    index[comparisonKey] = newGroup;
                }
                else if (firstKey)
                {
                    g.Add(item);
                }
                else if (!ReferenceEquals(g[g.Count - 1], item))
                {
                    // if this is not the first key value for this item, we need to avoid adding
                    // the item to the same group twice
                    g.Add(item);
                }
                firstKey = false;
            }
        }
    }

    // An item goes in the group for the sequence of its key values
    private void BuildIndexedGroupsComposite()
    {
        var index = new Dictionary<CompositeAtomicKey, List<IItem>>(40);
        var c2 = _keyContext.NewMinorContext();
        var focus = c2.TrackFocus(_population);
        var implicitTimezone = c2.ImplicitTimezone;
        IItem? item;
        while ((item = focus.Next()) is not null)
        {
            var keys = KeyExpression.Iterate(c2);
            var ckList = new List<IAtomicMatchKey>();
            var compositeKey = new List<AtomicValue>();
            while (true)
            {
                var key = (AtomicValue?)keys.Next();
                if (key is null)
                {
                    break;
                }
                compositeKey.Add(key);
                ckList.Add(key.IsNaN
                    ? AtomicSortComparer.CollationKeyNaN
                    : key.GetXPathMatchKey(_collator!, implicitTimezone, 31)!);
            }
            var cak = new CompositeAtomicKey(ckList);
            if (!index.TryGetValue(cak, out var g))
            {
                var newGroup = new List<IItem>(20) { item };
                Groups.Add(newGroup);
                GroupKeys.Add(new AtomicArray(compositeKey));
                index[cak] = newGroup;
            }
            else
            {
                g.Add(item);
            }
        }
    }

    /// <inheritdoc/>
    public IAtomicSequence? CurrentGroupingKey
    {
        get
        {
            lock (_lock)
            {
                return GroupKeys[_position - 1] ?? AtomicArray.EmptyAtomicArray;
            }
        }
    }

    /// <inheritdoc/>
    public IGroundedValue CurrentGroup() => SequenceExtent.MakeSequenceExtent(Groups[_position - 1]);

    /// <summary>The items of the current group, as a list.</summary>
    public IReadOnlyList<IItem> GetCurrentGroup() => Groups[_position - 1];

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => _position < Groups.Count;

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_position >= 0 && _position < Groups.Count)
        {
            _position++;
            return _position < 1 ? null : Groups[_position - 1][0];
        }
        _position = -1;
        return null;
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    public int GetLength() => Groups.Count;

    /// <inheritdoc/>
    public void Dispose() => GC.SuppressFinalize(this);
}
