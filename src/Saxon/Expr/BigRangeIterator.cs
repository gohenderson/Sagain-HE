// Ported from net/sf/saxon/expr/BigRangeIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An iterator over a range of integers some of which don't fit in a <see cref="long"/>.
/// (Java <c>BigRangeIterator</c>.)
/// </summary>
/// <remarks>
/// <see cref="GetResidue"/> reads the rest from a copy of the iterator; the Java's calls
/// itself until the stack overflows (SAXON-BUGS.md).
/// </remarks>
internal class BigRangeIterator : RangeIterator, IAtomicIterator, ILastPositionFinder, ILookaheadIterator
{
    private readonly BigInteger _start;
    private readonly BigInteger _step;
    private readonly BigInteger _limit;
    private readonly bool _descending;
    private BigInteger _currentValue;

    /// <summary>An iterator over the integers from <paramref name="start"/> to <paramref name="end"/> by <paramref name="step"/>.</summary>
    /// <exception cref="XPathException">The sequence would have more than 2^31 items (XPDY0130).</exception>
    public BigRangeIterator(BigInteger start, BigInteger step, BigInteger end)
    {
        if (BigInteger.Divide(end - start, step).CompareTo(new BigInteger(int.MaxValue)) > 0)
        {
            throw new XPathException("Saxon limit on sequence length exceeded (2^31)", "XPDY0130");
        }
        _start = start;
        _step = step;
        _currentValue = start - step;
        _limit = end;
        _descending = step.Sign < 0;
    }

    /// <summary>The integers not yet read.</summary>
    public override IGroundedValue GetResidue() =>
        SequenceExtent.From(new BigRangeIterator(_currentValue + _step, _step, _limit)).Reduce();

    /// <inheritdoc/>
    public override IntegerValue First => IntegerValue.MakeIntegerValue(_start);

    /// <inheritdoc/>
    public override IntegerValue Last => IntegerValue.MakeIntegerValue(_limit);

    /// <inheritdoc/>
    public override IntegerValue Min => _descending ? Last : First;

    /// <inheritdoc/>
    public override IntegerValue Max => _descending ? First : Last;

    /// <inheritdoc/>
    public override IntegerValue Step => IntegerValue.MakeIntegerValue(_step);

    private bool Test(BigInteger value) => _descending ? value.CompareTo(_limit) >= 0 : value.CompareTo(_limit) <= 0;

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there are more integers.</summary>
    public bool HasNext => Test(_currentValue + _step);

    /// <summary>The next integer, or null at the end.</summary>
    public override IntegerValue? Next()
    {
        _currentValue += _step;
        if (!Test(_currentValue))
        {
            return null;
        }
        return IntegerValue.MakeIntegerValue(_currentValue);
    }

    AtomicValue? IAtomicIterator.Next() => Next();

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of integers.</summary>
    /// <exception cref="XPathException">There are more than 2^31 - 1.</exception>
    public int GetLength()
    {
        var len = BigInteger.Divide(_limit - _start, _step);
        if (len.CompareTo(new BigInteger(int.MaxValue)) > 0)
        {
            throw new XPathException("Sequence exceeds Saxon limit (32-bit integer)");
        }
        return (int)len + 1;
    }

    /// <summary>True.</summary>
    public override bool IsActuallyGrounded => true;

    /// <summary>All the integers (the Java's default: the integers read from here on).</summary>
    public override IGroundedValue Materialize() => SequenceExtent.From(this).Reduce();
}
