// Ported from net/sf/saxon/functions/Empty.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:empty()</c>: whether its argument is the empty sequence.</summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal class Empty : Aggregate, IArityOneFunction
{
    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var c = arguments[0].Cardinality;
        if (!Cardinality.AllowsZero(c))
        {
            return Literal.MakeLiteral(BooleanValue.False, arguments[0]);
        }
        if (c == StaticProperty.AllowsZero)
        {
            return Literal.MakeLiteral(BooleanValue.True, arguments[0]);
        }
        var unorderedArg0 = arguments[0].Unordered(false, visitor.IsOptimizeForStreaming);
        if (unorderedArg0 != arguments[0])
        {
            return MakeFunctionCall(unorderedArg0);
        }
        if (arguments[0] is VennExpression v && !visitor.IsOptimizeForStreaming)
        {
            if (v.Operator == OperatorSymbol.Union)
            {
                var e0 = MakeCall("empty", RetainedStaticContext, v.LhsExpression);
                var e1 = MakeCall("empty", RetainedStaticContext, v.RhsExpression);
                return new AndExpression(e0, e1).Optimize(visitor, contextInfo);
            }
        }
        return null;
    }

    private static bool Test(ISequenceIterator iter)
    {
        bool result;
        if (iter is ILookaheadIterator { SupportsHasNext: true } lit)
        {
            result = !lit.HasNext;
        }
        else
        {
            result = iter.Next() is null;
        }
        iter.Dispose();
        return result;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(Test(arguments[0].Iterate()));
    }

    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        return BooleanValue.Get(Test(arg0.Iterate()));
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new EmptyFnElaborator();

    private sealed class EmptyFnElaborator : BooleanElaborator
    {
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            var arg = fnc.GetArg(0);
            if (Cardinality.AllowsMany(arg.Cardinality))
            {
                var puller = arg.MakeElaborator().ElaborateForPull();
                return context => Test(puller(context));
            }
            var eval = arg.MakeElaborator().ElaborateForItem();
            return context => eval(context) is null;
        }
    }
}
