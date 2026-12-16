// Ported from net/sf/saxon/expr/SubsequenceIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>Iterates over the items of a sequence between two positions.</summary>
/// <remarks>
/// A minimum below 1 is taken as 1. The Java clamps it only for skipping and keeps the original
/// for <c>getLength</c>, which then counts positions before the first item (SAXON-BUGS.md, 29);
/// the port clamps it for both. No caller in Saxon passes a minimum below 1:
/// <c>fn:subsequence</c> and the positional filters clamp it first.
/// </remarks>
internal class SubsequenceIterator : ILastPositionFinder, ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private int _basePosition;
    private readonly int _min;
    private readonly int _max;
    private IItem? _nextItem;

    private SubsequenceIterator(ISequenceIterator @base, int min, int max)
    {
        _base = @base;
        if (min < 1)
        {
            min = 1;
        }
        _min = min; // the Java keeps the unclamped minimum here (SAXON-BUGS.md, 29)
        _max = max;
        if (max < min)
        {
            _nextItem = null;
            return;
        }
        var i = 1;
        while (i++ <= min)
        {
            _nextItem = @base.Next();
            _basePosition++;
            if (_nextItem is null)
            {
                break;
            }
        }
    }

    /// <summary>An iterator over the items at positions <paramref name="min"/> to <paramref name="max"/> (1-based, inclusive).</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="min">The first position.</param>
    /// <param name="max">The last position (<see cref="int.MaxValue"/> for the rest).</param>
    public static ISequenceIterator Make(ISequenceIterator @base, int min, int max)
    {
        if (@base is null)
        {
            throw new ArgumentNullException(nameof(@base));
        }
        if (@base is ArrayIterator array)
        {
            return array.MakeSliceIterator(min, max);
        }
        if (max == int.MaxValue)
        {
            return TailIterator.Make(@base, min);
        }
        if (@base is IGroundedIterator { IsActuallyGrounded: true } && min > 4)
        {
            var value = SequenceTool.ToGroundedValue(@base);
            return value.Subsequence(min - 1, max - min + 1).Iterate();
        }
        return new SubsequenceIterator(@base, min, max);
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
            return null;
        }
        var current = _nextItem;
        if (_basePosition < _max)
        {
            _nextItem = _base.Next();
            _basePosition++;
        }
        else
        {
            _nextItem = null;
            _base.Dispose();
        }
        return current;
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
    public int GetLength()
    {
        var lastBase = SequenceTool.GetLength(_base);
        var z = Math.Min(lastBase, _max);
        return Math.Max(z - _min + 1, 0);
    }
}
