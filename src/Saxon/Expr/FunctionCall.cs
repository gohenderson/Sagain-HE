// Ported from net/sf/saxon/expr/FunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A call on a function, with its arguments as operands. The subclasses say what the function
/// is: <see cref="StaticFunctionCall"/> for a function known statically.
/// </summary>
/// <remarks>
/// The Java's <c>adjustRequiredType</c> (for Java extension functions) isn't ported.
/// The target of a call is an <see cref="AbstractFunction"/>, not a function item: function
/// items come with higher-order functions (ARCHITECTURE.md).
/// </remarks>
internal abstract class FunctionCall : Expression
{
    private Operand[] _operanda = [];

    /// <summary>The arguments, as operands.</summary>
    protected Operand[] Operanda => _operanda;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <summary>The function called, given a dynamic context (for dynamic calls).</summary>
    /// <param name="context">The dynamic context.</param>
    public abstract IFunctionItem GetTargetFunction(IXPathContext context);

    /// <summary>The name of the function, or null for an anonymous function.</summary>
    public abstract StructuredQName? FunctionName { get; }

    /// <summary>The number of arguments.</summary>
    public int Arity => _operanda.Length;

    /// <summary>Sets the arguments, with the default operand role (navigation).</summary>
    /// <param name="args">The arguments.</param>
    public void SetArguments(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        _operanda = new Operand[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            _operanda[i] = new Operand(this, args[i], OperandRole.Navigate);
        }
    }

    /// <summary>Sets the arguments, with their operand roles.</summary>
    /// <param name="args">The arguments.</param>
    /// <param name="roles">The role of each.</param>
    protected void SetOperanda(Expression[] args, OperandRole[] roles)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        if (roles is null)
        {
            throw new ArgumentNullException(nameof(roles));
        }
        _operanda = new Operand[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            _operanda[i] = new Operand(this, args[i], roles[i]);
        }
    }

    /// <summary>The arguments, as a new array.</summary>
    public Expression[] GetArguments()
    {
        var result = new Expression[Arity];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = _operanda[i].ChildExpression;
        }
        return result;
    }

    /// <summary>The argument at a position (from 0).</summary>
    /// <param name="n">The position.</param>
    public Expression GetArg(int n) => _operanda[n].ChildExpression;

    /// <summary>Replaces the argument at a position (from 0).</summary>
    /// <param name="n">The position.</param>
    /// <param name="child">The new argument.</param>
    public void SetArg(int n, Expression child)
    {
        _operanda[n].ChildExpression = child;
        AdoptChildExpression(child);
    }

    /// <summary>Simplifies the arguments.</summary>
    /// <param name="env">The static context (unused).</param>
    protected Expression SimplifyArguments(IStaticContext env)
    {
        for (var i = 0; i < Arity; i++)
        {
            var exp = GetArg(i).Simplify();
            if (exp != GetArg(i))
            {
                AdoptChildExpression(exp);
                SetArg(i, exp);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        CheckArguments(visitor);
        return PreEvaluateIfConstant(visitor);
    }

    /// <summary>Evaluates the call now if every argument is a literal (and constant folding is on).</summary>
    /// <param name="visitor">The expression visitor.</param>
    protected Expression PreEvaluateIfConstant(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var opt = visitor.ObtainOptimizer();
        if (opt.IsOptionSet(OptimizerOptions.ConstantFolding))
        {
            var fixedArgs = true;
            foreach (var o in Operands())
            {
                if (o.ChildExpression is not Literal)
                {
                    fixedArgs = false;
                }
            }
            if (fixedArgs)
            {
                try
                {
                    return PreEvaluate(visitor);
                }
                catch (NoDynamicContextException)
                {
                    return this;
                }
            }
        }
        return this;
    }

    /// <summary>
    /// Checks the arguments against the function's signature, adding the conversions and checks
    /// that type checking needs, and fills in arguments left to their default.
    /// </summary>
    /// <param name="target">The function called.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">A static type error, or a required argument missing.</exception>
    public void CheckFunctionCall(IFunctionItem target, ExpressionVisitor visitor)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var tc = visitor.Configuration.GetTypeChecker(visitor.StaticContext.IsInBackwardsCompatibleMode);
        var argTypes = target is AbstractFunction af ? af.ArgumentTypes : target.FunctionItemType.ArgumentTypes ?? [];
        BuiltInFunctionSet.Entry? fd = target is SystemFunction sf ? sf.Details : null;
        if (target.IsSequenceVariadic)
        {
            var version = visitor.StaticContext.XPathVersion;
            var name = FunctionName is null ? "" : FunctionName.DisplayName;
            for (var a = 0; a < Arity; a++)
            {
                var finalA = a;
                SetArg(a, tc.StaticTypeCheck(
                    GetArg(a),
                    version >= 40 ? SequenceType.MakeSequenceType(argTypes[0].PrimaryType, StaticProperty.AllowsZeroOrMore) : argTypes[0],
                    () => new RoleDiagnostic(RoleDiagnostic.Function, name, finalA), visitor));
            }
        }
        else
        {
            var n = target.Arity;
            for (var i = 0; i < n; i++)
            {
                var pos = i;
                RoleDiagnostic Role() =>
                    new(RoleDiagnostic.Function, FunctionName is null ? "" : FunctionName.DisplayName, pos);
                var arg = GetArg(i);
                if (arg is DefaultedArgumentExpression)
                {
                    if (fd is not null)
                    {
                        if (i < fd.MinimumArity)
                        {
                            throw new XPathException("No value supplied for " + RoleDiagnostic.Ordinal(i + 1) +
                                                     " parameter of function " +
                                                     (FunctionName is null ? "" : FunctionName.DisplayName),
                                                     "XPST0017");
                        }
                        if (arg is DefaultedArgumentExpression.DefaultCollationArgument)
                        {
                            arg = new StringLiteral(visitor.StaticContext.DefaultCollationName);
                        }
                        else
                        {
                            var defaultValue = fd.GetDefaultValueExpression(i);
                            arg = defaultValue?.Invoke() is { } d ? d.Copy(new RebindingMap()) : Literal.MakeEmptySequence();
                            AdoptChildExpression(arg);
                        }
                    }
                    else
                    {
                        throw new NotSupportedException();
                    }
                }
                if (arg is not DefaultedArgumentExpression)
                {
                    SetArg(i, tc.StaticTypeCheck(arg, argTypes[i], Role, visitor));
                }
            }
        }
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        OptimizeChildren(visitor, contextInfo);
        var opt = visitor.ObtainOptimizer();
        if (opt.IsOptionSet(OptimizerOptions.ConstantFolding))
        {
            var fixedArgs = true;
            foreach (var o in Operands())
            {
                if (o.ChildExpression is not Literal)
                {
                    fixedArgs = false;
                    break;
                }
            }
            if (fixedArgs)
            {
                return PreEvaluate(visitor);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override int NetCost => 5;

    /// <summary>
    /// Evaluates the call at compile time, when its arguments are all literals and it doesn't
    /// depend on the dynamic context; returns this call if it can't be.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">The evaluation failed.</exception>
    public virtual Expression PreEvaluate(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if ((IntrinsicDependencies & ~StaticProperty.DependsOnStaticContext) != 0)
        {
            return this;
        }
        try
        {
            var lit = Literal.MakeLiteral(SequenceTool.ToGroundedValue(
                Iterate(visitor.StaticContext.MakeEarlyEvaluationContext())), this);
            Optimizer.Trace(visitor.Configuration, "Pre-evaluated function call " + ToShortString(), lit);
            return lit;
        }
        catch (NoDynamicContextException)
        {
            return this;
        }
        catch (NotSupportedException e) when (e.InnerException is NoDynamicContextException)
        {
            return this;
        }
    }

    /// <summary>Checks the arguments; the subclasses that need to override this.</summary>
    /// <param name="visitor">The expression visitor.</param>
    protected virtual void CheckArguments(ExpressionVisitor visitor)
    {
    }

    /// <summary>Checks the number of arguments, throwing XPST0017 if it's wrong.</summary>
    /// <param name="min">The least number allowed.</param>
    /// <param name="max">The most allowed.</param>
    /// <exception cref="XPathException">XPST0017.</exception>
    protected void CheckArgumentCount(int min, int max)
    {
        var numArgs = Arity;
        string? msg = null;
        if (min == max && numArgs != min)
        {
            msg = "Function call to " + DisplayName + " must supply " + Plural(min, "argument");
        }
        else if (numArgs < min)
        {
            msg = "Function call to " + DisplayName + " must supply at least " + Plural(min, "argument");
        }
        else if (numArgs > max)
        {
            msg = "Function call to " + DisplayName + " must supply no more than " + Plural(max, "argument");
        }
        if (msg is not null)
        {
            throw new XPathException(msg, "XPST0017").AsStaticError().WithLocation(Location);
        }
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | EvaluateMethod;

    /// <summary>"no things", "one thing" or "N things".</summary>
    /// <param name="num">The number.</param>
    /// <param name="thing">The thing, singular.</param>
    public static string Plural(int num, string thing) => num switch
    {
        0 => "no " + thing + "s",
        1 => "one " + thing,
        _ => num + " " + thing + "s",
    };

    /// <inheritdoc/>
    public override string ExpressionName => "functionCall";

    /// <summary>The function's name for messages, or "(anonymous)".</summary>
    public string DisplayName => FunctionName is null ? "(anonymous)" : FunctionName.DisplayName;

    /// <inheritdoc/>
    public override string ToString()
    {
        var buff = new StringBuilder(64);
        var fName = FunctionName;
        string f;
        if (fName is null)
        {
            f = "$anonymousFunction";
        }
        else if (fName.HasUri(NamespaceUri.Fn))
        {
            f = fName.LocalPart;
        }
        else
        {
            f = fName.EQName;
        }
        buff.Append(f);
        var first = true;
        foreach (var o in Operands())
        {
            buff.Append(first ? "(" : ", ");
            buff.Append(o.ChildExpression);
            first = false;
        }
        buff.Append(first ? "()" : ")");
        return buff.ToString();
    }

    /// <inheritdoc/>
    public override string ToShortString() =>
        (FunctionName is null ? "$anonFn" : FunctionName.DisplayName) + "(" + (Arity == 0 ? "" : "...") + ")";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not FunctionCall f)
        {
            return false;
        }
        if (FunctionName is null)
        {
            return ReferenceEquals(this, other);
        }
        if (!FunctionName.Equals(f.FunctionName))
        {
            return false;
        }
        if (Arity != f.Arity)
        {
            return false;
        }
        for (var i = 0; i < Arity; i++)
        {
            if (!GetArg(i).IsEqual(f.GetArg(i)))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        if (FunctionName is null)
        {
            return base.ComputeHashCode();
        }
        var h = FunctionName.GetHashCode();
        for (var i = 0; i < Arity; i++)
        {
            h ^= GetArg(i).GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <summary>The elaborator of a function call: it evaluates the arguments for the call.</summary>
    internal abstract class FunctionCallElaborator : PullElaborator
    {
        /// <summary>An evaluator for each argument.</summary>
        protected ISequenceEvaluator[] ArgumentEvaluators { get; private set; } = [];

        /// <summary>Makes an evaluator for each argument, evaluating it lazily.</summary>
        /// <param name="expr">The function call.</param>
        /// <param name="allowRepeatedUse">Whether the arguments may be read more than once.</param>
        protected void AllocateArgumentEvaluators(FunctionCall expr, bool allowRepeatedUse)
        {
            if (expr is null)
            {
                throw new ArgumentNullException(nameof(expr));
            }
            var arity = expr.Arity;
            ArgumentEvaluators = new ISequenceEvaluator[arity];
            for (var i = 0; i < arity; i++)
            {
                ArgumentEvaluators[i] = expr.GetArg(i).MakeElaborator().Lazily(allowRepeatedUse, false);
            }
        }

        /// <summary>Evaluates the arguments.</summary>
        /// <param name="context">The dynamic context.</param>
        protected ISequence[] EvaluateArguments(IXPathContext context)
        {
            var args = new ISequence[ArgumentEvaluators.Length];
            for (var i = 0; i < ArgumentEvaluators.Length; i++)
            {
                args[i] = ArgumentEvaluators[i].Evaluate(context);
            }
            return args;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("functionCall", this);
        if (FunctionName is null)
        {
            throw new InvalidOperationException("Exporting call to anonymous function");
        }
        output.EmitAttribute("name", FunctionName.DisplayName);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
