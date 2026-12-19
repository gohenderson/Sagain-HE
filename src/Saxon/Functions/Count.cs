// Ported from net/sf/saxon/functions/Count.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:count()</c>.</summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal class Count : SystemFunction, IArityOneFunction
{
    /// <summary>The number of items an iterator gives, reading them all unless it knows its length (Java <c>count</c>, the name of the class here).</summary>
    /// <param name="iter">The iterator.</param>
    public static int CountItems(ISequenceIterator iter)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        if (SequenceTool.SupportsGetLength(iter))
        {
            return SequenceTool.GetLength(iter);
        }
        return SteppingCount(iter);
    }

    /// <summary>The number of items an iterator gives, reading them all.</summary>
    /// <param name="iter">The iterator.</param>
    public static int SteppingCount(ISequenceIterator iter)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        var n = 0;
        while (iter.Next() is not null)
        {
            n++;
        }
        return n;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return Call1(context, arguments[0]);
    }

    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        var size = arg0 is IGroundedValue g ? g.Length : CountItems(arg0.Iterate());
        return Int64Value.MakeIntegerValue(size);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CountFnElaborator();

    /// <summary>Evaluates <c>count(E)</c> by counting the items of E.</summary>
    public class CountFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var puller = fnc.GetArg(0).MakeElaborator().ElaborateForPull();
            return context => Int64Value.MakeIntegerValue(CountItems(puller(context)));
        }
    }
}
