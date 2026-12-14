// Ported from net/sf/saxon/functions/hof/CoercedFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.Coercion;
using Saxon.Value;

namespace Saxon.Functions.Hof;

/// <summary>
/// A function item coerced to a required function type: calling it coerces the arguments to the
/// target function's types, and the result to the required result type.
/// </summary>
internal class CoercedFunction : AbstractFunction
{
    private IFunctionItem? _targetFunction;
    private readonly SpecificFunctionType _requiredType;
    private readonly bool _allow40;

    /// <summary>Coerces a function item.</summary>
    /// <param name="targetFunction">The function.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="allow40">Whether XPath 4.0's coercion rules apply.</param>
    /// <param name="acceptReducedArity">Whether a function of fewer arguments is accepted (XPath 4.0).</param>
    /// <exception cref="XPathException">The arity is wrong (XPTY0004).</exception>
    public CoercedFunction(IFunctionItem targetFunction, SpecificFunctionType requiredType, bool allow40, bool acceptReducedArity)
    {
        if (targetFunction is null)
        {
            throw new ArgumentNullException(nameof(targetFunction));
        }
        _requiredType = requiredType ?? throw new ArgumentNullException(nameof(requiredType));
        if (targetFunction.Arity != requiredType.Arity && (targetFunction.Arity > requiredType.Arity || !allow40))
        {
            throw new XPathException(WrongArityMessage(targetFunction, requiredType.Arity), "XPTY0004");
        }
        _targetFunction = targetFunction;
        _allow40 = allow40;
        AcceptReducedArity = acceptReducedArity;
    }

    /// <summary>Creates the coercion before its target is known (<see cref="SetTargetFunction"/>).</summary>
    /// <param name="requiredType">The required type.</param>
    public CoercedFunction(SpecificFunctionType requiredType)
    {
        _requiredType = requiredType ?? throw new ArgumentNullException(nameof(requiredType));
    }

    /// <summary>Whether a function of fewer arguments is accepted (XPath 4.0).</summary>
    public bool AcceptReducedArity { get; }

    /// <summary>Sets the function being coerced.</summary>
    /// <param name="targetFunction">The function.</param>
    /// <exception cref="XPathException">The arity is wrong (XPTY0004).</exception>
    public void SetTargetFunction(IFunctionItem targetFunction)
    {
        if (targetFunction is null)
        {
            throw new ArgumentNullException(nameof(targetFunction));
        }
        if (targetFunction.Arity != _requiredType.Arity && (targetFunction.Arity > _requiredType.Arity || !_allow40))
        {
            throw new XPathException(WrongArityMessage(targetFunction, _requiredType.Arity), "XPTY0004");
        }
        _targetFunction = targetFunction;
    }

    private IFunctionItem Target => _targetFunction ?? throw new InvalidOperationException("No target function");

    /// <inheritdoc/>
    public override void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (Target is AbstractFunction af)
        {
            af.TypeCheck(visitor, contextItemType);
        }
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => _requiredType;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => Target.FunctionName;

    /// <inheritdoc/>
    public override string Description =>
        Target is CoercedFunction
            ? Target.Description
            : Target.Description + " (used where the required type is " + _requiredType + ")";

    /// <inheritdoc/>
    public override int Arity => _requiredType.Arity;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var target = Target;
        var req = _requiredType;
        var argTypes = target.FunctionItemType.ArgumentTypes;
        if (argTypes is null)
        {
            argTypes = new SequenceType[target.Arity];
            for (var i = 0; i < argTypes.Length; i++)
            {
                argTypes[i] = SequenceType.AnySequence;
            }
        }
        var suppliedArity = Math.Min(arguments.Length, argTypes.Length);
        var config = context.Configuration;
        var coercionRules = CoercionRules.ForVersion(config, _allow40 ? 40 : 31);
        var targetArgs = new ISequence[suppliedArity];
        for (var i = 0; i < suppliedArity; i++)
        {
            var gVal = arguments[i].Materialize();
            if (argTypes[i].Matches(gVal))
            {
                targetArgs[i] = gVal;
            }
            else
            {
                var pos = i;
                RoleDiagnostic Role() => new(RoleDiagnostic.Function, target.Description, pos);
                targetArgs[i] = coercionRules.Coerce(gVal, argTypes[i], SequenceType.AnySequence, config, Role, Loc.None)
                    .MakeRepeatable();
            }
        }
        var rawResult = target.Call(context, targetArgs).Materialize();
        if (req.ResultType.Matches(rawResult))
        {
            return rawResult;
        }
        RoleDiagnostic ResultRole() => new(RoleDiagnostic.FunctionResult, Description, 0);
        return coercionRules.Coerce(rawResult, req.ResultType, SequenceType.AnySequence, config, ResultRole, Loc.None);
    }

    private static string WrongArityMessage(IFunctionItem supplied, int expected) =>
        "The supplied function (" + supplied.Description + ") has " + FunctionCall.Plural(supplied.Arity, "parameter") +
        " - expected a function with " + FunctionCall.Plural(expected, "parameter");

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("coercedFn");
        output.EmitAttribute("type", _requiredType.ToExportString());
        new FunctionLiteral(_targetFunction!).Export(output);
        output.EndElement();
    }
}
