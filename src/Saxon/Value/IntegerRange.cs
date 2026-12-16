// Ported from net/sf/saxon/value/IntegerRange.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Globalization;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>
/// A sequence of integers from a start to an end with a step, such as <c>1 to 10</c>, held as
/// the three numbers rather than the integers. (Java <c>IntegerRange</c>.)
/// </summary>
/// <remarks>
/// The Java's step other than 1 is broken in several ways, none of which XPath reaches (Saxon
/// makes ranges with a step of 1 or -1): its constructor doesn't move the end back to the last
/// integer in the range, its .NET-style enumeration ignores the step, and
/// <see cref="Subsequence"/> ignores the step and fails for a descending range. The port does
/// what the documentation says in each case (SAXON-BUGS.md).
/// </remarks>
internal class IntegerRange : IAtomicSequence
{
    /// <summary>
    /// A range from <paramref name="start"/> to <paramref name="end"/> by
    /// <paramref name="step"/>; the end is moved back to the last integer of the range.
    /// </summary>
    /// <exception cref="ArgumentException">The step is 0, or the end is before the start in the step's direction.</exception>
    /// <exception cref="XPathException">The range has 2^31 - 1 integers or more (SXLM0002).</exception>
    public IntegerRange(long start, long step, long end)
    {
        if (step == 0)
        {
            throw new ArgumentException("step = 0 in IntegerRange", nameof(step));
        }
        if (end != start && end > start != step > 0)
        {
            throw new ArgumentException("end before start in IntegerRange", nameof(end));
        }
        if (Math.Abs((end - start) / step) >= int.MaxValue)
        {
            throw new XPathException("Maximum length of sequence in Saxon is " + int.MaxValue, "SXLM0002");
        }
        Start = start;
        Step = step;
        End = start + ((end - start) / step * step);
    }

    /// <summary>The first integer.</summary>
    public long Start { get; }

    /// <summary>The step from one integer to the next.</summary>
    public long Step { get; }

    /// <summary>The last integer.</summary>
    public long End { get; }

    /// <summary>An iterator over the integers.</summary>
    public IAtomicIterator Iterate()
    {
        if (Step > 0)
        {
            return new AscendingRangeIterator(Start, Step, End);
        }
        return new DescendingRangeIterator(Start, -Step, End);
    }

    ISequenceIterator ISequence.Iterate() => Iterate();

    /// <summary>The integer at a position counted from 0, or null if there is none.</summary>
    public IntegerValue? ItemAt(int n)
    {
        if (n < 0 || n >= Length)
        {
            return null;
        }
        return Int64Value.MakeIntegerValue(Start + (n * Step));
    }

    AtomicValue? IAtomicSequence.ItemAt(int n) => ItemAt(n);

    IItem? IGroundedValue.ItemAt(int n) => ItemAt(n);

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length)
    {
        if (length <= 0)
        {
            return EmptySequence.Instance;
        }
        var from = Math.Max(start, 0);
        var size = Length;
        if (from >= size)
        {
            return EmptySequence.Instance;
        }
        var count = Math.Min((long)length, size - from);
        var newStart = Start + (from * Step);
        return new IntegerRange(newStart, Step, newStart + ((count - 1) * Step));
    }

    /// <summary>The number of integers.</summary>
    public int Length => (int)((End - Start) / Step) + 1;

    /// <summary>The first integer.</summary>
    public IntegerValue Head() => new Int64Value(Start);

    AtomicValue IAtomicSequence.Head() => Head();

    IItem ISequence.Head() => Head();

    /// <summary>The string value.</summary>
    public UnicodeString CanonicalLexicalRepresentation => UnicodeStringValue;

    /// <summary>The integers, separated by spaces.</summary>
    public UnicodeString UnicodeStringValue => SequenceTool.GetStringValue(this);

    /// <summary>The integers, separated by spaces.</summary>
    public string StringValue => SequenceTool.Stringify(this);

    /// <summary>The effective boolean value: the integer's if there's one, otherwise an error.</summary>
    /// <exception cref="XPathException">There's more than one integer (FORG0006).</exception>
    public bool EffectiveBooleanValue() => ExpressionTool.EffectiveBooleanValue(Iterate());

    /// <summary>The single integer if there's one, otherwise this range.</summary>
    public IGroundedValue Reduce() => Start == End ? ItemAt(0)! : this;

    /// <summary>The range, such as "(1 to 10)" or "(1 by 2 to 9)".</summary>
    public override string ToString() =>
        "(" + Start.ToString(CultureInfo.InvariantCulture)
            + (Step == 1 ? string.Empty : " by " + Step.ToString(CultureInfo.InvariantCulture))
            + " to " + End.ToString(CultureInfo.InvariantCulture) + ")";

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <summary>This range.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>This range.</summary>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <summary>The integers.</summary>
    public IEnumerator<AtomicValue> GetEnumerator()
    {
        for (var i = 0; i < Length; i++)
        {
            yield return new Int64Value(Start + (i * Step));
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
