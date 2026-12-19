// Ported from net/sf/saxon/expr/sort/GroupMatchingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>The groups of <c>group-starting-with</c> or <c>group-ending-with</c>: groups delimited by items matching a pattern.</summary>
internal abstract class GroupMatchingIterator : ILookaheadIterator, ILastPositionFinder, IGroupIterator
{
    /// <summary>Creates the iterator, reading the first item.</summary>
    /// <param name="select">The evaluator of the population.</param>
    /// <param name="pattern">The pattern.</param>
    /// <param name="context">The dynamic context.</param>
    protected GroupMatchingIterator(PullEvaluator select, Pattern.MatchPattern pattern, IXPathContext context)
    {
        Select = select ?? throw new ArgumentNullException(nameof(select));
        Pattern = pattern;
        BaseContext = context ?? throw new ArgumentNullException(nameof(context));
        RunningContext = context.NewMinorContext();
        Population = RunningContext.TrackFocus(select(context));
        NextItem = Population.Next();
    }

    /// <summary>The evaluator of the population.</summary>
    protected PullEvaluator Select { get; }

    /// <summary>The items being grouped.</summary>
    protected IFocusIterator Population { get; }

    /// <summary>The pattern that starts or ends a group.</summary>
    protected Pattern.MatchPattern Pattern { get; }

    /// <summary>The context the iterator was made in.</summary>
    protected IXPathContext BaseContext { get; }

    /// <summary>The context the pattern is matched in.</summary>
    protected IXPathContext RunningContext { get; }

    /// <summary>The members of the current group.</summary>
    protected List<IItem>? CurrentMembers { get; set; }

    /// <summary>The first item of the next group, or null.</summary>
    protected IItem? NextItem { get; set; }

    /// <summary>The first item of the current group.</summary>
    protected IItem? Current { get; private set; }

    /// <summary>Reads the rest of the current group, setting <see cref="CurrentMembers"/> and <see cref="NextItem"/>.</summary>
    protected abstract void Advance();

    /// <inheritdoc/>
    public IAtomicSequence? CurrentGroupingKey => null;

    /// <inheritdoc/>
    public IGroundedValue CurrentGroup() => SequenceExtent.MakeSequenceExtent(CurrentMembers!);

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => NextItem is not null;

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (NextItem is not null)
        {
            Current = NextItem;
            Advance();
            return Current;
        }
        Current = null;
        return null;
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    public abstract int GetLength();

    /// <inheritdoc/>
    public void Dispose()
    {
        Population.Dispose();
        GC.SuppressFinalize(this);
    }
}
