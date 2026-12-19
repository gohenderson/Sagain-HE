// Ported from net/sf/saxon/functions/NotFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:not()</c>.</summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal class NotFn : SystemFunction, IArityOneFunction
{
    /// <inheritdoc/>
    public override void SupplyTypeInformation(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType, Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        TypeChecker.EbvTypeCheck(arguments[0], visitor);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(!ExpressionTool.EffectiveBooleanValue(arguments[0].Iterate()));
    }

    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        return BooleanValue.Get(!ExpressionTool.EffectiveBooleanValue(arg0.Iterate()));
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new NotFnCall(this, arguments);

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
        var th = visitor.StaticContext.Configuration.TypeHierarchy;
        if (arguments[0] is INegatable neg && neg.IsNegatable(th))
        {
            return neg.Negate();
        }
        if (arguments[0].ItemType is INodeTest)
        {
            var empty = MakeFunction("empty", RetainedStaticContext, 1);
            return empty.MakeFunctionCall(arguments[0]).Optimize(visitor, contextInfo);
        }
        return null;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NotFnElaborator();

    /// <summary>A call on <c>not()</c>. (An anonymous class in the Java.)</summary>
    private sealed class NotFnCall : SystemFunctionCall
    {
        public NotFnCall(NotFn fn, Expression[] arguments)
            : base(fn, arguments)
        {
        }

        public override bool EffectiveBooleanValue(IXPathContext context)
        {
            try
            {
                return !GetArg(0).EffectiveBooleanValue(context);
            }
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location).MaybeWithContext(context)))
            {
                throw;
            }
        }
    }

    /// <summary>Evaluates <c>not(E)</c> as the negated effective boolean value of E.</summary>
    public class NotFnElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForBoolean();
            return context => !argEval(context);
        }
    }
}
