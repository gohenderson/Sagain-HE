// Ported from net/sf/saxon/functions/Remove.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions.Hof;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:remove()</c>.</summary>
/// <remarks>Java's <c>IntSet</c> of positions is a <see cref="HashSet{T}"/>.</remarks>
internal class Remove : SystemFunction
{
    /// <inheritdoc/>
    /// <remarks>
    /// With a literal position: the sequence itself for a position of 0 or less, and
    /// <c>tail()</c> for 1.
    /// </remarks>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (Literal.IsAtomic(arguments[1]))
        {
            var index = ((Literal)arguments[1]).GroundedValue;
            if (index is IntegerValue iv)
            {
                try
                {
                    var value = iv.ToLong();
                    if (value <= 0)
                    {
                        return arguments[0];
                    }
                    else if (value == 1)
                    {
                        return new TailExpression(arguments[0], 2);
                    }
                }
                catch (Trans.XPathException)
                {
                    // too big for a long: make an ordinary call
                }
            }
        }
        return base.MakeFunctionCall(arguments);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        Func<int, bool> isRemoved;
        if (arguments[1] is AtomicValue)
        {
            var n = (NumericValue)arguments[1].Head()!;
            var pos = unchecked((int)n.ToLong());
            if (pos < 1)
            {
                return arguments[0];
            }
            isRemoved = p => p == pos;
        }
        else
        {
            var positions = new HashSet<int>();
            var iter = arguments[1].Iterate();
            NumericValue? n;
            while ((n = (NumericValue?)iter.Next()) is not null)
            {
                var pos = unchecked((int)n.ToLong());
                if (pos >= 1)
                {
                    positions.Add(pos);
                }
            }
            if (positions.Count == 0)
            {
                return arguments[0];
            }
            isRemoved = positions.Contains;
        }
        return SequenceTool.ToLazySequence(
            new FilterFn.PositionalFilterIterator(arguments[0].Iterate(), (_, pos) => !isRemoved(pos)));
    }
}
