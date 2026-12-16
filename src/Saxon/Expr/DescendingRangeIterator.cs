// Ported from net/sf/saxon/expr/DescendingRangeIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An iterator over integers from a start down to an end, as for <c>reverse(1 to 10)</c>.
/// (Java <c>DescendingRangeIterator</c>.)
/// </summary>
/// <remarks>
/// <see cref="GetResidue"/> gives the integers not yet read, and <see cref="GetLength"/>
/// counts with the step; the Java's residue includes the integer last read (or one before the
/// start), and its length ignores the step. <see cref="GetReverseIterator"/> runs from the
/// smallest integer up; the Java's starts at the largest and so is empty (SAXON-BUGS.md).
/// </remarks>
internal class DescendingRangeIterator : RangeIterator, IAtomicIterator, IReversibleIterator,
    ILastPositionFinder, ILookaheadIterator
{
    private readonly long _start;
    private readonly long _step;
    private readonly long _limit;
    private long _currentValue;

    /// <summary>
    /// An iterator over the integers from <paramref name="start"/> down to
    /// <paramref name="end"/> by <paramref name="step"/> (positive: the amount to subtract),
    /// stopping at the last one not before the end.
    /// </summary>
    public DescendingRangeIterator(long start, long step, long end)
    {
        _start = start;
        _step = step;
        _currentValue = start + step;
        _limit = step == 1L ? end : start + ((end - start) / step * step);
    }

    /// <summary>True.</summary>
    public override bool IsActuallyGrounded => true;

    /// <summary>All the integers, as an <see cref="IntegerRange"/>.</summary>
    public override IGroundedValue Materialize() => new IntegerRange(_start, -_step, _limit);

    /// <summary>The integers not yet read, as an <see cref="IntegerRange"/>.</summary>
    public override IGroundedValue GetResidue()
    {
        var next = _currentValue - _step;
        return next < _limit ? EmptySequence.Instance : new IntegerRange(next, -_step, _limit);
    }

    /// <inheritdoc/>
    public override IntegerValue First => new Int64Value(_start);

    /// <inheritdoc/>
    public override IntegerValue Last => new Int64Value(_limit);

    /// <inheritdoc/>
    public override IntegerValue Min => new Int64Value(_limit);

    /// <inheritdoc/>
    public override IntegerValue Max => new Int64Value(_start);

    /// <inheritdoc/>
    public override IntegerValue Step => new Int64Value(-_step);

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there are more integers.</summary>
    public bool HasNext => _currentValue - _step >= _limit;

    /// <summary>The next integer, or null at the end.</summary>
    public override IntegerValue? Next()
    {
        _currentValue -= _step;
        if (_currentValue < _limit)
        {
            return null;
        }
        return Int64Value.MakeIntegerValue(_currentValue);
    }

    AtomicValue? IAtomicIterator.Next() => Next();

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of integers.</summary>
    public int GetLength() => (int)((_start - _limit) / _step) + 1;

    /// <summary>An iterator over the same integers, smallest first.</summary>
    public IAtomicIterator GetReverseIterator() => new AscendingRangeIterator(_limit, _step, _start);

    ISequenceIterator IReversibleIterator.GetReverseIterator() => GetReverseIterator();
}
