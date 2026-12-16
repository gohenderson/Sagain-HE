// Ported from net/sf/saxon/functions/Subsequence_3.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:subsequence()</c> with three arguments.</summary>
internal class Subsequence_3 : SystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return arguments[0].SpecialProperties;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(SubSequence(
            arguments[0].Iterate(),
            (NumericValue)arguments[1].Head()!,
            (NumericValue?)arguments[2].Head(),
            context));
    }

    /// <summary>An iterator over the items of a sequence from a position, for a length.</summary>
    /// <param name="seq">The sequence.</param>
    /// <param name="startVal">The position (from 1), rounded.</param>
    /// <param name="lengthVal">The length, rounded, or null for the rest of the sequence.</param>
    /// <param name="context">The dynamic context.</param>
    /// <remarks>
    /// The Java casts the last position to an int without checking it fits, so a length near
    /// <see cref="int.MaxValue"/> gives an empty sequence; here the last position is at most
    /// <see cref="int.MaxValue"/> (SAXON-BUGS.md, 26).
    /// </remarks>
    public static ISequenceIterator SubSequence(ISequenceIterator seq, NumericValue startVal, NumericValue? lengthVal,
                                                IXPathContext context)
    {
        if (seq is null)
        {
            throw new ArgumentNullException(nameof(seq));
        }
        if (startVal is null)
        {
            throw new ArgumentNullException(nameof(startVal));
        }
        if (lengthVal is null)
        {
            return Subsequence_2.SubSequence(seq, startVal);
        }
        if (startVal is Int64Value && lengthVal is Int64Value)
        {
            var lstart = startVal.ToLong();
            if (lstart > int.MaxValue)
            {
                return EmptyIterator.Instance;
            }
            var llength = lengthVal.ToLong();
            if (llength > int.MaxValue)
            {
                llength = int.MaxValue;
            }
            if (llength < 1)
            {
                return EmptyIterator.Instance;
            }
            var lend = lstart + llength - 1;
            if (lend < 1)
            {
                return EmptyIterator.Instance;
            }
            var start = lstart < 1 ? 1 : (int)lstart;
            return SubsequenceIterator.Make(seq, start, (int)Math.Min(lend, int.MaxValue));
        }
        else
        {
            if (startVal.IsNaN)
            {
                return EmptyIterator.Instance;
            }
            if (startVal.CompareTo(Int64Value.MaxLong) > 0)
            {
                return EmptyIterator.Instance;
            }
            startVal = startVal.Round(0);
            if (lengthVal.IsNaN)
            {
                return EmptyIterator.Instance;
            }
            lengthVal = lengthVal.Round(0);
            if (lengthVal.CompareTo(Int64Value.Zero) <= 0)
            {
                return EmptyIterator.Instance;
            }
            var rend = (NumericValue)ArithmeticExpression.Compute(startVal, Calculator.PlusOp, lengthVal, context);
            if (rend.IsNaN)
            {
                return EmptyIterator.Instance;
            }
            rend = (NumericValue)ArithmeticExpression.Compute(rend, Calculator.MinusOp, Int64Value.PlusOne, context);
            if (rend.CompareTo(Int64Value.Zero) <= 0)
            {
                return EmptyIterator.Instance;
            }
            long lstart;
            if (startVal.CompareTo(Int64Value.PlusOne) <= 0)
            {
                lstart = 1;
            }
            else
            {
                lstart = startVal.ToLong();
            }
            if (lstart > int.MaxValue)
            {
                return EmptyIterator.Instance;
            }
            long lend;
            if (rend.CompareTo(Int64Value.MaxLong) >= 0)
            {
                lend = int.MaxValue;
            }
            else
            {
                lend = rend.ToLong();
            }
            return SubsequenceIterator.Make(seq, (int)lstart, (int)Math.Min(lend, int.MaxValue));
        }
    }
}
