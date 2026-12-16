// Ported from net/sf/saxon/functions/hof/CurriedFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// A function made by partial application: a function item with some of its arguments bound to
/// values.
/// </summary>
internal class CurriedFunction : AbstractFunction
{
    private readonly IFunctionItem _targetFunction;
    private readonly ISequence?[] _boundValues;
    private readonly int[] _unboundArgumentMap;
    private IFunctionItemType? _functionType;

    /// <summary>Creates the function.</summary>
    /// <param name="targetFunction">The function being partially applied.</param>
    /// <param name="boundValues">A value for each argument, null where the argument is a placeholder.</param>
    /// <param name="unboundArgMap">For each argument of the new function, the position of the target's argument it supplies.</param>
    public CurriedFunction(IFunctionItem targetFunction, ISequence?[] boundValues, int[] unboundArgMap)
    {
        _targetFunction = targetFunction ?? throw new ArgumentNullException(nameof(targetFunction));
        _boundValues = boundValues ?? throw new ArgumentNullException(nameof(boundValues));
        _unboundArgumentMap = unboundArgMap ?? throw new ArgumentNullException(nameof(unboundArgMap));
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType
    {
        get
        {
            if (_functionType is null)
            {
                var baseItemType = _targetFunction.FunctionItemType;
                var resultType = SequenceType.AnySequence;
                if (baseItemType is SpecificFunctionType)
                {
                    resultType = baseItemType.ResultType;
                }
                var argTypes = new SequenceType[Arity];
                if (baseItemType is SpecificFunctionType)
                {
                    for (var i = 0; i < _unboundArgumentMap.Length; i++)
                    {
                        argTypes[i] = baseItemType.ArgumentTypes![_unboundArgumentMap[i]];
                    }
                }
                else
                {
                    for (var i = 0; i < argTypes.Length; i++)
                    {
                        argTypes[i] = SequenceType.AnySequence;
                    }
                }
                _functionType = new SpecificFunctionType(argTypes, resultType);
            }
            return _functionType;
        }
    }

    /// <inheritdoc/>
    public override StructuredQName? FunctionName =>
        Arity == _targetFunction.Arity ? _targetFunction.FunctionName : null;

    /// <inheritdoc/>
    public override string Description => "partially-applied function " + _targetFunction.Description;

    /// <inheritdoc/>
    public override int Arity => _unboundArgumentMap.Length;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var newArgs = new ISequence[_boundValues.Length];
        for (var i = 0; i < newArgs.Length; i++)
        {
            if (_boundValues[i] is { } bound)
            {
                newArgs[i] = bound.Materialize();
            }
        }
        for (var i = 0; i < arguments.Length; i++)
        {
            newArgs[_unboundArgumentMap[i]] = arguments[i];
        }
        var c2 = _targetFunction.MakeNewContext(context, null);
        // The Java sets the new context's current component for a user function (XSLT).
        return _targetFunction.Call(c2, newArgs);
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("curriedFunc");
        _targetFunction.Export(output);
        output.StartElement("args");
        foreach (var seq in _boundValues)
        {
            if (seq is null)
            {
                output.StartElement("x");
                output.EndElement();
            }
            else
            {
                Literal.ExportValue(seq, output);
            }
        }
        output.EndElement();
        output.EndElement();
    }
}
