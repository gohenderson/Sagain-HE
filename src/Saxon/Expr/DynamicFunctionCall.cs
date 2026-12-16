// Ported from net/sf/saxon/expr/DynamicFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A dynamic function call, <c>$f(args)</c>: a call on a function item computed at run time.</summary>
/// <remarks>
/// A call on a map or an array with one argument becomes a call on <c>map:get</c> or
/// <c>array:get</c>. The Java resets the current output URI
/// and regex iterator for an XPath 3.1 call, which XSLT has.
/// </remarks>
internal class DynamicFunctionCall : Expression
{
    private readonly Operand _targetFunction;
    private readonly Operand[] _suppliedArguments;

    /// <summary>Creates the call.</summary>
    /// <param name="fn">The expression giving the function.</param>
    /// <param name="args">The arguments.</param>
    public DynamicFunctionCall(Expression fn, IList<Expression> args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        _targetFunction = new Operand(this, fn, OperandRole.Inspect);
        _suppliedArguments = new Operand[args.Count];
        for (var i = 0; i < args.Count; i++)
        {
            _suppliedArguments[i] = new Operand(this, args[i], OperandRole.Navigate);
        }
    }

    /// <summary>The expression giving the function.</summary>
    public Expression Target => _targetFunction.ChildExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            // Item type of the result is the same as that of the supplied function
            var fnType = _targetFunction.ChildExpression.ItemType;
            return fnType switch
            {
                MapType mt => mt.ValueType.PrimaryType,
                ArrayItemType at => at.MemberType.PrimaryType,
                SpecificFunctionType sft => sft.ResultType.PrimaryType,
                _ => AnyItemType.Instance,
            };
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var fnType = _targetFunction.ChildExpression.ItemType;
        return fnType switch
        {
            MapType mt => Value.Cardinality.Union(mt.ValueType.Cardinality, StaticProperty.AllowsZero),
            ArrayItemType at => at.MemberType.Cardinality,
            IFunctionItemType fit => fit.ResultType.Cardinality,
            _ => StaticProperty.AllowsZeroOrMore,
        };
    }

    /// <summary>The number of arguments.</summary>
    public int Arity => _suppliedArguments.Length;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var allOperands = new List<Operand>(Arity + 1) { _targetFunction };
        allOperands.AddRange(_suppliedArguments);
        return allOperands;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        var tc = visitor.Configuration.GetTypeChecker(false);
        RoleDiagnostic RoleSupplier0() =>
            new(RoleDiagnostic.DynamicFunction, _targetFunction.ChildExpression.ToShortString(), 0);
        var required = visitor.StaticContext.XPathVersion >= 40 ? SequenceType.FunctionItemSequence : SequenceType.SingleFunction;
        _targetFunction.ChildExpression = tc.StaticTypeCheck(_targetFunction.ChildExpression, required, RoleSupplier0, visitor);
        if (Arity == 1)
        {
            var target = _targetFunction.ChildExpression;
            if (target.Cardinality == StaticProperty.AllowsOne)
            {
                if (target.ItemType is MapType)
                {
                    // Convert $map($key) to map:get($map, $key)
                    // This improves streamability analysis - see accumulator-053
                    return MakeGetCall(visitor, MapFunctionSet.GetInstance(31), contextInfo);
                }
                if (target.ItemType is ArrayItemType)
                {
                    // Convert $array($key) to array:get($array, $key)
                    return MakeGetCall(visitor, ArrayFunctionSet.GetInstance(31), contextInfo);
                }
            }
        }
        return this;
    }

    /// <summary>Creates a call on <c>map:get</c> or <c>array:get</c> when the function is known to be a map or array.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="fnSet">The map or array function set.</param>
    /// <param name="contextInfo">The static context item type.</param>
    /// <returns>The <c>get</c> call.</returns>
    private Expression MakeGetCall(ExpressionVisitor visitor, BuiltInFunctionSet fnSet, ContextItemStaticInfo contextInfo)
    {
        var target = _targetFunction.ChildExpression;
        var key = _suppliedArguments[0].ChildExpression;
        var getter = (SystemFunctionCall)fnSet.MakeFunction("get", 2).MakeFunctionCall(target, key);
        getter.SetRetainedStaticContext(visitor.StaticContext.MakeRetainedStaticContext());
        // Use custom diagnostics for type errors on the argument of the call (bug 4772)
        var tc = visitor.Configuration.GetTypeChecker(visitor.StaticContext.IsInBackwardsCompatibleMode);
        if (ReferenceEquals(fnSet, MapFunctionSet.GetInstance(31)))
        {
            static RoleDiagnostic Role() => new(RoleDiagnostic.Misc, "key value supplied when calling a map as a function", 0);
            getter.SetArg(1, tc.StaticTypeCheck(key, SequenceType.SingleAtomic, Role, visitor));
        }
        else
        {
            static RoleDiagnostic Role() => new(RoleDiagnostic.Misc, "subscript supplied when calling an array as a function", 0);
            getter.SetArg(1, tc.StaticTypeCheck(key, SequenceType.SingleInteger, Role, visitor));
        }
        return getter.TypeCheck(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var f = _targetFunction.ChildExpression.Copy(rebindings);
        var args = new List<Expression>(Arity);
        foreach (var o in _suppliedArguments)
        {
            args.Add(o.ChildExpression.Copy(rebindings));
        }
        return new DynamicFunctionCall(f, args);
    }

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var sb = new StringBuilder(_targetFunction.ChildExpression.ToShortString()).Append('(');
        foreach (var op in _suppliedArguments)
        {
            sb.Append(op.ChildExpression.ToShortString()).Append(',');
        }
        sb[sb.Length - 1] = ')';
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new DynamicFunctionCallElaborator();

    private static XPathException WrongArity(IFunctionItem fn, int arity, int supplied, IXPathContext context, Expression expr) =>
        new XPathException(
                "Number of arguments required for dynamic call to " + fn.Description + " is " + arity +
                "; number supplied = " + supplied, "XPTY0004")
            .AsTypeError()
            .WithXPathContext(context)
            .WithLocation(expr.Location);

    private sealed class DynamicFunctionCallElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (DynamicFunctionCall)Expression;
            var config = expr.Configuration;
            var argEvaluators = new ISequenceEvaluator[expr.Arity];
            var suppliedTypes = new SequenceType[expr.Arity];
            for (var i = 0; i < argEvaluators.Length; i++)
            {
                var arg = expr._suppliedArguments[i].ChildExpression;
                argEvaluators[i] = LearningEvaluator.MakeLearningEvaluator(arg, arg.MakeElaborator().Lazily(true, false));
                suppliedTypes[i] = SequenceType.MakeSequenceType(arg.ItemType, arg.Cardinality);
            }
            var target = expr._targetFunction.ChildExpression;
            var version = expr.RetainedStaticContext.PackageData.HostLanguageVersion;
            var is40 = version >= 40;
            var singleFunction = !is40 || target.Cardinality == StaticProperty.AllowsOne;
            var coercionRules = CoercionRules.ForVersion(config, version);
            if (singleFunction)
            {
                var functionEvaluator = target.MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var fn = (IFunctionItem)functionEvaluator(context)!;
                    var fit = fn.FunctionItemType;
                    if (fn.Arity != argEvaluators.Length)
                    {
                        throw WrongArity(fn, fn.Arity, argEvaluators.Length, context, expr);
                    }
                    var argValues = new ISequence[argEvaluators.Length];
                    if (ReferenceEquals(fit, AnyFunctionType.Instance))
                    {
                        for (var i = 0; i < argEvaluators.Length; i++)
                        {
                            argValues[i] = argEvaluators[i].Evaluate(context);
                        }
                    }
                    else
                    {
                        for (var i = 0; i < argEvaluators.Length; i++)
                        {
                            var expected = fit.ArgumentTypes![i];
                            var actual = argEvaluators[i].Evaluate(context);
                            if (!expected.Equals(SequenceType.AnySequence))
                            {
                                RoleDiagnostic Role() => new(RoleDiagnostic.Function, fn.Description, 0);
                                actual = coercionRules.Coerce(actual, expected, suppliedTypes[i], config, Role, Loc.None);
                            }
                            argValues[i] = actual.MakeRepeatable();
                        }
                    }
                    var c2 = fn.MakeNewContext(context, null);
                    if (!is40)
                    {
                        c2.CurrentOutputUri = null;
                        if (c2 is XPathContextMajor major)
                        {
                            major.SetCurrentRegexIterator(null);
                        }
                    }
                    var rawResult = fn.Call(c2, argValues);
                    return rawResult.Iterate();
                };
            }
            var functionsEvaluator = target.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var fnIter = functionsEvaluator(context);
                if (fnIter.Next() is not IFunctionItem first)
                {
                    return EmptyIterator.Instance;
                }
                var argValues = new ISequence[argEvaluators.Length];
                for (var i = 0; i < argEvaluators.Length; i++)
                {
                    argValues[i] = argEvaluators[i].Evaluate(context).MakeRepeatable();
                }
                return new MappingIterator(new PrependIterator(first, fnIter), item =>
                {
                    var fn = (IFunctionItem)item;
                    var fit = fn.FunctionItemType;
                    var arity = fn.Arity;
                    if (arity != argEvaluators.Length)
                    {
                        throw WrongArity(fn, arity, argEvaluators.Length, context, expr);
                    }
                    var coercedArgs = new ISequence[arity];
                    for (var i = 0; i < arity; i++)
                    {
                        var expected = fit.ArgumentTypes![i];
                        var actual = argValues[i];
                        if (!expected.Equals(SequenceType.AnySequence))
                        {
                            RoleDiagnostic Role() => new(RoleDiagnostic.Function, fn.Description, 0);
                            actual = coercionRules.Coerce(actual, expected, suppliedTypes[i], config, Role, Loc.None);
                        }
                        coercedArgs[i] = actual.MakeRepeatable();
                    }
                    var c2 = fn.MakeNewContext(context, null);
                    return fn.Call(c2, coercedArgs).Iterate();
                });
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        if (output.Options.Target == "JS" && output.Options.TargetVersion == 2)
        {
            // for backwards compatibility, a call on saxon:apply
            output.StartElement("ifCall", this);
            output.EmitAttribute("name", "Q{http://saxon.sf.net/}apply");
            output.EmitAttribute("type", "*");
            if (_targetFunction.ChildExpression is Literal lit && lit.GroundedValue is IFunctionItem f && f.FunctionName is not null)
            {
                output.EmitAttribute("dyn", f.FunctionName.EQName + "#" + f.Arity);
            }
            _targetFunction.ChildExpression.Export(output);
            output.StartSubsidiaryElement("arrayBlock");
            foreach (var o in _suppliedArguments)
            {
                o.ChildExpression.Export(output);
            }
            output.EndSubsidiaryElement();
            output.EndElement();
        }
        else
        {
            output.StartElement("dynCall", this);
            _targetFunction.ChildExpression.Export(output);
            foreach (var o in _suppliedArguments)
            {
                o.ChildExpression.Export(output);
            }
            output.EndElement();
        }
    }
}
