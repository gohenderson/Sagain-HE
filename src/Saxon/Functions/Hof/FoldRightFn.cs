// Ported from net/sf/saxon/functions/hof/FoldRightFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>The function <c>fn:fold-right()</c>, a standard function in XQuery 1.1.</summary>
internal class FoldRightFn : SystemFunction
{
    /// <summary>The result item type: the result item type of the function argument, where known.</summary>
    /// <param name="args">The actual arguments.</param>
    public override IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        // Item type of the result is the same as the result item type of the function
        var functionArgType = args[2].ItemType;
        // will always be a function type once the query has been successfully type-checked
        return functionArgType is AnyFunctionType aft ? aft.ResultType.PrimaryType : AnyItemType.Instance;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return EvalFoldRight((IFunctionItem)arguments[2].Head()!, arguments[1].Materialize(), arguments[0].Iterate(), context);
    }

    private static ISequence EvalFoldRight(IFunctionItem function, ISequence zero, ISequenceIterator @base, IXPathContext context)
    {
        var input = SequenceTool.ToGroundedValue(@base);
        var arity = function.Arity;
        var args = new ISequence[arity];
        for (var i = input.Length; i >= 1; i--)
        {
            args[0] = input.ItemAt(i - 1)!;
            args[1] = zero.Materialize();
            if (arity == 3)
            {
                args[2] = Int64Value.MakeIntegerValue(i);
            }
            try
            {
                zero = DynamicCall(function, context, args);
            }
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithContext(context)))
            {
                throw;
            }
        }
        return zero;
    }
}
