// Ported from net/sf/saxon/expr/ItemCheckingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>Passes each item of a sequence to a check (which throws if the item fails) as it is read.</summary>
internal class ItemCheckingIterator : ILookaheadIterator, ILastPositionFinder
{
    private readonly ISequenceIterator _base;
    private readonly Action<IItem> _action;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="action">The check applied to each item.</param>
    public ItemCheckingIterator(ISequenceIterator @base, Action<IItem> action)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _action = action ?? throw new ArgumentNullException(nameof(action));
    }

    /// <inheritdoc/>
    public bool SupportsHasNext => _base is ILookaheadIterator { SupportsHasNext: true };

    /// <inheritdoc/>
    public bool HasNext => ((ILookaheadIterator)_base).HasNext;

    /// <inheritdoc/>
    public IItem? Next()
    {
        var nextSource = _base.Next();
        if (nextSource is null)
        {
            return null;
        }
        _action(nextSource);
        return nextSource;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => SequenceTool.SupportsGetLength(_base);

    /// <inheritdoc/>
    public int GetLength() => SequenceTool.GetLength(_base);
}
