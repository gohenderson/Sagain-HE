// Ported from net/sf/saxon/expr/StaticFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Type;

namespace Saxon.Expr;

/// <summary>A call on a function known at compile time.</summary>
/// <remarks>
/// Export isn't ported, nor are the Java's calls on union and list constructor functions,
/// which come with union and list types.
/// </remarks>
public class StaticFunctionCall : FunctionCall, ICallable
{
    private readonly AbstractFunction _target;

    /// <summary>Creates the call.</summary>
    /// <param name="target">The function.</param>
    /// <param name="arguments">The arguments, one for each of the function's parameters.</param>
    /// <exception cref="ArgumentException">The number of arguments isn't the function's arity.</exception>
    public StaticFunctionCall(AbstractFunction target, Expression[] arguments)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (target.Arity != arguments.Length)
        {
            throw new ArgumentException("Function call to " + target.FunctionName + " with wrong number of arguments (" +
                                        arguments.Length + ")", nameof(arguments));
        }
        SetOperanda(arguments, target.GetOperandRoles());
    }

    /// <summary>The function.</summary>
    public virtual AbstractFunction TargetFunction => _target;

    /// <inheritdoc/>
    public override AbstractFunction GetTargetFunction(IXPathContext context) => _target;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _target.FunctionName;

    /// <inheritdoc/>
    public override bool IsCallOn<T>() => _target is T;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        CheckFunctionCall(_target, visitor);
        return base.TypeCheck(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var args = new Expression[Arity];
        for (var i = 0; i < args.Length; i++)
        {
            args[i] = GetArg(i).Copy(rebindings);
        }
        return new StaticFunctionCall(_target, args);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _target.ResultType.Cardinality;

    /// <inheritdoc/>
    public override IItemType ItemType => _target.ResultType.PrimaryType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        var result = ItemType.UType;
        foreach (var o in Operands())
        {
            if (o.Usage == OperandUsage.Transmission)
            {
                result = result.Intersection(o.ChildExpression.GetStaticUType(contextItemType));
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public virtual ISequence Call(IXPathContext context, ISequence[] arguments) => _target.Call(context, arguments);

    /// <inheritdoc/>
    public override string ExpressionName => "staticFunctionCall";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new StaticFunctionCallElaborator();

    private sealed class StaticFunctionCallElaborator : FunctionCallElaborator
    {
        public override Expression Expression
        {
            get => base.Expression;
            set
            {
                base.Expression = value;
                AllocateArgumentEvaluators((FunctionCall)value, true);
            }
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (StaticFunctionCall)Expression;
            return context => expr.Call(context, EvaluateArguments(context)).Iterate();
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (StaticFunctionCall)Expression;
            return context => expr.Call(context, EvaluateArguments(context)).Head();
        }
    }
}
