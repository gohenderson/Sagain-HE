// Ported from net/sf/saxon/expr/SystemFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>A call on a built-in function (a <see cref="SystemFunction"/>).</summary>
/// <remarks>
/// Not ported: update evaluation, and the Java's special
/// cases for XSLT's <c>regex-group</c> and <c>current-merge-*</c> functions, XQuery Update's
/// <c>put</c> and <c>map:entry</c> in streaming, none of which are ported.
/// </remarks>
internal class SystemFunctionCall : StaticFunctionCall, INegatable
{
    /// <summary>Creates the call.</summary>
    /// <param name="target">The function.</param>
    /// <param name="arguments">The arguments.</param>
    public SystemFunctionCall(SystemFunction target, Expression[] arguments)
        : base(target, arguments)
    {
    }

    /// <inheritdoc/>
    public override void SetRetainedStaticContext(RetainedStaticContext? rsc)
    {
        base.SetRetainedStaticContext(rsc);
        if (rsc is not null)
        {
            TargetFunction.RetainedStaticContext = rsc;
        }
    }

    /// <inheritdoc/>
    public override Expression PreEvaluate(ExpressionVisitor visitor)
    {
        var target = TargetFunction;
        return (target.Details.Properties & BuiltInFunctionSet.Late) == 0 ? base.PreEvaluate(visitor) : this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        CheckFunctionCall(TargetFunction, visitor);
        TargetFunction.SupplyTypeInformation(visitor, contextInfo, GetArguments());
        if ((TargetFunction.Details.Properties & BuiltInFunctionSet.Late) == 0)
        {
            return PreEvaluateIfConstant(visitor);
        }
        return this;
    }

    /// <summary>The function.</summary>
    public new SystemFunction TargetFunction => (SystemFunction)base.TargetFunction;

    /// <inheritdoc/>
    public override int IntrinsicDependencies
    {
        get
        {
            var properties = TargetFunction.Details.Properties;
            var dep = 0;
            if ((properties & BuiltInFunctionSet.Late) != 0)
            {
                dep = StaticProperty.DependsOnRuntimeEnvironment;
            }
            if ((properties & BuiltInFunctionSet.Focus) != 0)
            {
                if ((properties & BuiltInFunctionSet.CDoc) != 0)
                {
                    dep |= StaticProperty.DependsOnContextDocument;
                }
                if ((properties & BuiltInFunctionSet.CItem) != 0)
                {
                    dep |= StaticProperty.DependsOnContextItem;
                }
                if ((properties & BuiltInFunctionSet.Posn) != 0)
                {
                    dep |= StaticProperty.DependsOnPosition;
                }
                if ((properties & BuiltInFunctionSet.Last) != 0)
                {
                    dep |= StaticProperty.DependsOnLast;
                }
            }
            if ((properties & BuiltInFunctionSet.Base) != 0)
            {
                dep |= StaticProperty.DependsOnStaticContext;
            }
            if ((properties & BuiltInFunctionSet.DColl) != 0)
            {
                dep |= StaticProperty.DependsOnStaticContext;
            }
            // (The Java also adds it for XSLT 4.0's current-merge-key-array(), which isn't ported.)
            if (IsCallOn<RegexGroup>() || IsCallOn<CurrentMergeGroup>() || IsCallOn<CurrentMergeKey>())
            {
                dep |= StaticProperty.DependsOnCurrentGroup;
            }
            return dep;
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => TargetFunction.GetCardinality(GetArguments());

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => TargetFunction.GetSpecialProperties(GetArguments());

    /// <inheritdoc/>
    public override int NetCost => TargetFunction.NetCost;

    /// <inheritdoc/>
    /// <remarks>
    /// Calls on <c>current-merge-group()</c> and <c>current-merge-key()</c> aren't liftable
    /// (Saxon bug 3652).
    /// </remarks>
    public override bool IsLiftable(bool forStreaming) =>
        base.IsLiftable(forStreaming) && !IsCallOn<CurrentMergeGroup>() && !IsCallOn<CurrentMergeKey>();

    /// <inheritdoc/>
    /// <remarks>A call on <c>regex-group()</c> is scoped by the innermost <c>xsl:analyze-string</c>.</remarks>
    public override Expression? ScopingExpression
    {
        get
        {
            if (!IsCallOn<RegexGroup>())
            {
                return base.ScopingExpression;
            }
            var parent = ParentExpression;
            while (parent is not null)
            {
                if (parent is Instruct.AnalyzeString)
                {
                    return parent;
                }
                parent = parent.ParentExpression;
            }
            return null;
        }
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var properties = TargetFunction.Details.Properties;
        if ((properties & BuiltInFunctionSet.Ctrl) != 0)
        {
            var sfo = TargetFunction.MakeOptimizedFunctionCall(visitor, contextInfo, GetArguments());
            if (sfo is not null)
            {
                sfo.ParentExpression = ParentExpression;
                ExpressionTool.CopyLocationInfo(this, sfo);
                return sfo;
            }
        }
        var sf = base.Optimize(visitor, contextInfo);
        if (sf == this)
        {
            var sfo = TargetFunction.MakeOptimizedFunctionCall(visitor, contextInfo, GetArguments());
            if (sfo is not null)
            {
                sfo.ParentExpression = ParentExpression;
                ExpressionTool.CopyLocationInfo(this, sfo);
                return sfo;
            }
        }
        var opt = visitor.ObtainOptimizer();
        if (sf is SystemFunctionCall sfc && opt.IsOptionSet(OptimizerOptions.ConstantFolding))
        {
            var details = sfc.TargetFunction.Details;
            if ((details.Properties & BuiltInFunctionSet.Uo) != 0)
            {
                SetArg(0, GetArg(0).Unordered(true, visitor.IsOptimizeForStreaming));
            }
            if (Arity <= details.ResultIfEmpty.Length)
            {
                for (var i = 0; i < Arity; i++)
                {
                    if (Literal.IsEmptySequence(GetArg(i)) && details.ResultIfEmpty[i] is { } r)
                    {
                        return Literal.MakeLiteral(r.Materialize(), this);
                    }
                }
            }
        }
        return sf;
    }

    /// <inheritdoc/>
    public override bool IsVacuousExpression => IsCallOn<Error>();

    /// <inheritdoc/>
    public override IItemType ItemType => TargetFunction.GetResultItemType(GetArguments());

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        if (TargetFunction is Root_1)
        {
            if (GetArg(0) is ContextItemExpression ||
                (GetArg(0) is ItemChecker checker && checker.BaseExpression is ContextItemExpression))
            {
                return new Pattern.NodeSetPattern(this);
            }
        }
        return base.ToPattern(config, firstInPath);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var args = new Expression[Arity];
        for (var i = 0; i < args.Length; i++)
        {
            args[i] = GetArg(i).Copy(rebindings);
        }
        var target = TargetFunction;
        if (target is IStatefulSystemFunction stateful)
        {
            target = stateful.Copy();
        }
        var e = target.MakeFunctionCall(args);
        ExpressionTool.CopyLocationInfo(this, e);
        return e;
    }

    /// <inheritdoc/>
    public bool IsNegatable(TypeHierarchy th) =>
        IsCallOn<NotFn>() || IsCallOn<BooleanFn>() || IsCallOn<Empty>() || IsCallOn<Exists>();

    /// <inheritdoc/>
    public Expression Negate()
    {
        var fn = TargetFunction;
        if (fn is NotFn)
        {
            var arg = GetArg(0);
            if (ReferenceEquals(arg.ItemType, BuiltInAtomicType.Boolean) && arg.Cardinality == StaticProperty.ExactlyOne)
            {
                return arg;
            }
            return SystemFunction.MakeCall("boolean", RetainedStaticContext, arg);
        }
        if (fn is BooleanFn)
        {
            return SystemFunction.MakeCall("not", RetainedStaticContext, GetArg(0));
        }
        if (fn is Exists)
        {
            return SystemFunction.MakeCall("empty", RetainedStaticContext, GetArg(0));
        }
        if (fn is Empty)
        {
            return SystemFunction.MakeCall("exists", RetainedStaticContext, GetArg(0));
        }
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        var fn = TargetFunction;
        if (fn is Reverse)
        {
            return GetArg(0);
        }
        if (fn is TreatFn)
        {
            SetArg(0, GetArg(0).Unordered(retainAllNodes, forStreaming));
        }
        return this;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "sysFuncCall";

    /// <summary>A call that optimizing leaves alone, for calls that are already optimized.</summary>
    public abstract class Optimized : SystemFunctionCall
    {
        /// <summary>Creates the call.</summary>
        /// <param name="target">The function.</param>
        /// <param name="arguments">The arguments.</param>
        protected Optimized(SystemFunction target, Expression[] arguments)
            : base(target, arguments)
        {
        }

        /// <inheritdoc/>
        public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
            this; // prevent infinite optimization
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => TargetFunction.GetElaborator() ?? new SystemFunctionCallElaborator();

    /// <summary>
    /// Evaluates a call by calling the function, through its one-, two- or three-argument
    /// entry point where it has one.
    /// </summary>
    internal class SystemFunctionCallElaborator : FunctionCallElaborator
    {
        /// <inheritdoc/>
        public override Expression Expression
        {
            get => base.Expression;
            set
            {
                base.Expression = value;
                AllocateArgumentEvaluators((FunctionCall)value, false);
            }
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (SystemFunctionCall)Expression;
            var arity = expr.Arity;
            var fn = expr.TargetFunction;
            var evals = ArgumentEvaluators;
            Func<IXPathContext, ISequence> call;
            if (arity == 0 && fn is IArityZeroFunction fn0)
            {
                call = fn0.Call0;
            }
            else if (arity == 1 && fn is IArityOneFunction fn1)
            {
                var eval0 = evals[0];
                call = context => fn1.Call1(context, eval0.Evaluate(context));
            }
            else if (arity == 2 && fn is IArityTwoFunction fn2)
            {
                var eval0 = evals[0];
                var eval1 = evals[1];
                call = context => fn2.Call2(context, eval0.Evaluate(context), eval1.Evaluate(context));
            }
            else
            {
                call = context => fn.Call(context, EvaluateArguments(context));
            }
            return context =>
            {
                try
                {
                    return call(context).Iterate();
                }
                catch (XPathException err)
                    when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (SystemFunctionCall)Expression;
            var arity = expr.Arity;
            var fn = expr.TargetFunction;
            var evals = ArgumentEvaluators;
            Func<IXPathContext, ISequence> call;
            if (arity == 0 && fn is IArityZeroFunction fn0)
            {
                call = fn0.Call0;
            }
            else if (arity == 1 && fn is IArityOneFunction fn1)
            {
                var eval0 = evals[0];
                call = context => fn1.Call1(context, eval0.Evaluate(context));
            }
            else if (arity == 2 && fn is IArityTwoFunction fn2)
            {
                var eval0 = evals[0];
                var eval1 = evals[1];
                call = context => fn2.Call2(context, eval0.Evaluate(context), eval1.Evaluate(context));
            }
            else
            {
                call = context => fn.Call(context, EvaluateArguments(context));
            }
            return context =>
            {
                try
                {
                    return call(context).Head();
                }
                catch (XPathException err)
                    when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
            };
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (SystemFunctionCall)Expression;
            var fn = expr.TargetFunction;
            if (fn is IPushableFunction pushable)
            {
                return (output, context) =>
                {
                    var actualArgs = EvaluateArguments(context);
                    try
                    {
                        pushable.Process(output, context, actualArgs);
                    }
                    catch (XPathException e)
                        when (StackGuard.PassOn(e.MaybeWithLocation(expr.Location).MaybeWithFailingExpression(expr).MaybeWithContext(context)))
                    {
                        throw;
                    }
                    return null;
                };
            }
            return base.ElaborateForPush();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        var name = FunctionName!;
        if (name.HasUri(NamespaceUri.Fn))
        {
            output.StartElement("fn", this);
            var localPart = name.LocalPart;
            output.EmitAttribute("name", localPart);
            TargetFunction.ExportAttributes(output);
            if (localPart == "concat" && output.Options.Target == "JS" && output.Options.TargetVersion >= 2 &&
                Arity == 1 && GetArg(0) is Instruct.Block block)
            {
                // concat has been reduced to one sequence-valued argument: SaxonJS needs it spread out
                // into separate arguments again (Saxon bug 5383)
                foreach (var o in block.Operands())
                {
                    if (o.ChildExpression is Literal lit)
                    {
                        foreach (var it in lit.GroundedValue.Items())
                        {
                            Literal.ExportValue(it, output);
                        }
                    }
                    else
                    {
                        o.ChildExpression.Export(output);
                    }
                }
            }
            else
            {
                foreach (var o in Operands())
                {
                    o.ChildExpression.Export(output);
                }
            }
            TargetFunction.ExportAdditionalArguments(this, output);
            output.EndElement();
        }
        else
        {
            // written as an IntegratedFunctionCall was in Saxon 9.7
            output.StartElement("ifCall", this);
            output.EmitAttribute("name", name);
            output.EmitAttribute("type", TargetFunction.FunctionItemType.ResultType.ToAlphaCode());
            TargetFunction.ExportAttributes(output);
            foreach (var o in Operands())
            {
                o.ChildExpression.Export(output);
            }
            TargetFunction.ExportAdditionalArguments(this, output);
            output.EndElement();
        }
    }
}
