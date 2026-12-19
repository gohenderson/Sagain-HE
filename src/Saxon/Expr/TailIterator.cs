// Ported from net/sf/saxon/expr/TailIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>Iterates over a sequence from a given position to the end.</summary>
internal class TailIterator : ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private readonly int _start;

    private TailIterator(ISequenceIterator @base, int start)
    {
        _base = @base;
        _start = start;
    }

    /// <summary>An iterator over the items of <paramref name="base"/> from position <paramref name="start"/> (1-based).</summary>
    /// <param name="base">The sequence; it may be read past the items skipped.</param>
    /// <param name="start">The position of the first item delivered.</param>
    public static ISequenceIterator Make(ISequenceIterator @base, int start)
    {
        if (@base is null)
        {
            throw new ArgumentNullException(nameof(@base));
        }
        if (start <= 1)
        {
            return @base;
        }
        if (@base is ArrayIterator array)
        {
            return array.MakeSliceIterator(start, int.MaxValue);
        }
        if (@base is IGroundedIterator { IsActuallyGrounded: true })
        {
            var value = SequenceTool.ToGroundedValue(@base);
            return start > value.Length ? EmptyIterator.Instance : new ValueTailIterator(value, start - 1);
        }
        for (var i = 0; i < start - 1; i++)
        {
            if (@base.Next() is null)
            {
                return EmptyIterator.Instance;
            }
        }
        return new TailIterator(@base, start);
    }

    /// <inheritdoc/>
    public IItem? Next() => _base.Next();

    /// <inheritdoc/>
    public bool SupportsHasNext => _base is ILookaheadIterator { SupportsHasNext: true };

    /// <inheritdoc/>
    public bool HasNext => ((ILookaheadIterator)_base).HasNext;

    /// <inheritdoc/>
    public bool SupportsGetLength => SequenceTool.SupportsGetLength(_base);

    /// <inheritdoc/>
    public int GetLength() => Math.Max(SequenceTool.GetLength(_base) - _start + 1, 0);

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
