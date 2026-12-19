// Ported from net/sf/saxon/functions/Subsequence_2.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:subsequence()</c> with two arguments.</summary>
internal class Subsequence_2 : SystemFunction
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
    public override int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        return args[0].Cardinality | StaticProperty.AllowsZeroOrOne;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(SubSequence(arguments[0].Iterate(), (NumericValue)arguments[1].Head()!));
    }

    /// <summary>An iterator over the items of a sequence from a position.</summary>
    /// <param name="seq">The sequence.</param>
    /// <param name="startVal">The position (from 1), rounded.</param>
    public static ISequenceIterator SubSequence(ISequenceIterator seq, NumericValue startVal)
    {
        if (seq is null)
        {
            throw new ArgumentNullException(nameof(seq));
        }
        if (startVal is null)
        {
            throw new ArgumentNullException(nameof(startVal));
        }
        long lstart;
        if (startVal is Int64Value)
        {
            lstart = startVal.ToLong();
            if (lstart <= 1)
            {
                return seq;
            }
        }
        else if (startVal.IsNaN)
        {
            return EmptyIterator.Instance;
        }
        else
        {
            startVal = startVal.Round(0);
            if (startVal.CompareTo(Int64Value.PlusOne) <= 0)
            {
                return seq;
            }
            else if (startVal.CompareTo(Int64Value.MaxLong) > 0)
            {
                return EmptyIterator.Instance;
            }
            lstart = startVal.ToLong();
        }
        if (lstart > int.MaxValue)
        {
            return EmptyIterator.Instance;
        }
        return TailIterator.Make(seq, (int)lstart);
    }

    /// <inheritdoc/>
    /// <remarks>With a literal start, the call is a <see cref="TailExpression"/> (or the sequence itself).</remarks>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        try
        {
            if (Literal.IsAtomic(arguments[1]) && arguments[0] is not ErrorExpression)
            {
                var start = (NumericValue)((Literal)arguments[1]).GroundedValue;
                start = start.Round(0);
                var intStart = start.ToLong();
                if (intStart > int.MaxValue)
                {
                    return base.MakeFunctionCall(arguments);
                }
                if (intStart <= 0)
                {
                    return arguments[0];
                }
                return new TailExpression(arguments[0], (int)intStart);
            }
        }
#pragma warning disable CA1031 // As in the Java: anything wrong (a start that isn't a number, NaN) gives an ordinary call.
        catch (Exception)
#pragma warning restore CA1031
        {
            // fall through
        }
        return base.MakeFunctionCall(arguments);
    }
}
