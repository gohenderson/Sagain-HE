// Ported from net/sf/saxon/functions/BooleanFn.java (Saxon-HE 13.1).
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
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:boolean()</c>: the effective boolean value of its argument.</summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal class BooleanFn : SystemFunction, IArityOneFunction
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

    /// <summary>
    /// Rewrites an expression whose effective boolean value is wanted into a quicker one with
    /// the same effective boolean value, or returns null if there's none.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">What is known about the context item.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public static Expression? RewriteEffectiveBooleanValue(Expression exp, ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var forStreaming = visitor.IsOptimizeForStreaming;
        var e2 = ExpressionTool.UnsortedIfHomogeneous(exp, forStreaming);
        var changed = e2 != exp;
        exp = e2;
        if (exp is Literal lit)
        {
            var val = lit.GroundedValue;
            if (val is BooleanValue)
            {
                return exp;
            }
            return Literal.MakeLiteral(BooleanValue.Get(ExpressionTool.EffectiveBooleanValue(val.Iterate())), exp);
        }
        if (exp is ValueComparison vc)
        {
            vc.ResultWhenEmpty ??= BooleanValue.False;
            return exp;
        }
        if (exp.IsCallOn<BooleanFn>())
        {
            return ((SystemFunctionCall)exp).GetArg(0);
        }
        if (BuiltInAtomicType.Boolean.HasSubType(exp.ItemType) && exp.Cardinality == StaticProperty.ExactlyOne)
        {
            return exp;
        }
        if (exp.IsCallOn<Count>())
        {
            var exists = SystemFunction.MakeCall("exists", exp.RetainedStaticContext, ((SystemFunctionCall)exp).GetArg(0));
            ExpressionTool.CopyLocationInfo(exp, exists);
            return exists.Optimize(visitor, contextItemType);
        }
        if (exp.ItemType is INodeTest)
        {
            var exists = SystemFunction.MakeCall("exists", exp.RetainedStaticContext, exp);
            ExpressionTool.CopyLocationInfo(exp, exists);
            return exists.Optimize(visitor, contextItemType);
        }
        return changed ? exp : null;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(ExpressionTool.EffectiveBooleanValue(arguments[0].Iterate()));
    }

    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        return BooleanValue.Get(ExpressionTool.EffectiveBooleanValue(arg0.Iterate()));
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new BooleanFnCall(this, arguments);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new BooleanFnElaborator();

    /// <summary>A call on <c>boolean()</c>, which optimizes its argument for its effective boolean value. (An anonymous class in the Java.)</summary>
    private sealed class BooleanFnCall : SystemFunctionCall
    {
        public BooleanFnCall(BooleanFn fn, Expression[] arguments)
            : base(fn, arguments)
        {
        }

        public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
        {
            var e = base.Optimize(visitor, contextInfo);
            if (e == this)
            {
                var ebv = RewriteEffectiveBooleanValue(GetArg(0), visitor, contextInfo);
                if (ebv is not null)
                {
                    ebv = ebv.Optimize(visitor, contextInfo);
                    if (ReferenceEquals(ebv.ItemType, BuiltInAtomicType.Boolean) && ebv.Cardinality == StaticProperty.ExactlyOne)
                    {
                        ebv.ParentExpression = ParentExpression;
                        return ebv;
                    }
                    SetArg(0, ebv);
                    AdoptChildExpression(ebv);
                    return this;
                }
            }
            return e;
        }

        public override bool EffectiveBooleanValue(IXPathContext context)
        {
            try
            {
                return GetArg(0).EffectiveBooleanValue(context);
            }
            catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(Location).MaybeWithContext(context)))
            {
                throw;
            }
        }

        public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));
    }

    /// <summary>Evaluates <c>boolean(E)</c> as the effective boolean value of E.</summary>
    public class BooleanFnElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            return fnc.GetArg(0).MakeElaborator().ElaborateForBoolean();
        }
    }
}
