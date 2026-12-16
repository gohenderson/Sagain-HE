// Ported from net/sf/saxon/s9api/XdmFunctionItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api.Streams;
using Saxon;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type.Coercion;

namespace Sagain.Api;

/// <summary>A function item: a named or anonymous function, a map or an array.</summary>
/// <remarks>
/// The Java's <c>asFunction</c> gives a <c>java.util.function.Function</c>; here it's a
/// <see cref="Func{T, TResult}"/>.
/// </remarks>
public class XdmFunctionItem : XdmItem
{
    /// <summary>Wraps a function item.</summary>
    /// <param name="fi">The function item.</param>
    internal XdmFunctionItem(IFunctionItem fi)
        : base(fi)
    {
    }

    /// <summary>The function's name, or null for an anonymous function (Java <c>getName</c>).</summary>
    public QName? FunctionName =>
        ((IFunctionItem)UnderlyingValue).FunctionName is { } sq ? new QName(sq) : null;

    /// <summary>The function's arity.</summary>
    public int Arity => ((IFunctionItem)UnderlyingValue).Arity;

    /// <summary>False: a function item isn't an atomic value.</summary>
    public override bool IsAtomic() => false;

    /// <summary>A built-in function as a function item, or null if there's none with that name and arity.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="name">The function's name.</param>
    /// <param name="arity">The arity.</param>
    public static XdmFunctionItem? GetSystemFunction(Processor processor, QName name, int arity)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var f = processor.Implementation.GetSystemFunction(name.StructuredQName, arity);
        return f is null ? null : new XdmFunctionItem(f);
    }

    /// <summary>The function, which must have arity one, as a .NET function.</summary>
    /// <param name="processor">The processor.</param>
    /// <exception cref="InvalidOperationException">The arity isn't one.</exception>
    public Func<XdmValue, XdmValue> AsFunction(Processor processor)
    {
        if (Arity != 1)
        {
            throw new InvalidOperationException("Function arity must be one");
        }
        return arg =>
        {
            try
            {
                return Call(processor, arg);
            }
            catch (SaxonApiException e)
            {
                throw new SaxonApiUncheckedException(e);
            }
        };
    }

    /// <summary>The function, which must have arity one, as a step.</summary>
    /// <param name="processor">The processor.</param>
    /// <exception cref="InvalidOperationException">The arity isn't one.</exception>
    public Step<XdmItem> AsStep(Processor processor)
    {
        if (Arity != 1)
        {
            throw new InvalidOperationException("Function arity must be one");
        }
        return Step<XdmItem>.Of(arg =>
        {
            try
            {
                return Call(processor, arg);
            }
            catch (SaxonApiException e)
            {
                throw new SaxonApiUncheckedException(e);
            }
        });
    }

    /// <summary>Calls the function: <see cref="Call"/>, with the arguments first.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="processor">The processor.</param>
    /// <exception cref="SaxonApiException">The call fails.</exception>
    public XdmValue Invoke(XdmValue[] arguments, Processor processor) => Call(processor, arguments);

    /// <summary>
    /// Calls the function, converting the arguments to its declared types by the function
    /// coercion rules, and checking the result.
    /// </summary>
    /// <param name="processor">The processor.</param>
    /// <param name="arguments">The arguments.</param>
    /// <exception cref="SaxonApiException">The wrong number of arguments, or a dynamic error.</exception>
    public XdmValue Call(Processor processor, params XdmValue[] arguments)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments.Length != Arity)
        {
            throw new SaxonApiException("Supplied " + arguments.Length + " arguments, required " + Arity);
        }
        try
        {
            var fi = (IFunctionItem)UnderlyingValue;
            var type = fi.FunctionItemType;
            var argVals = new ISequence[arguments.Length];
            var config = processor.Implementation;
            var coercionRules = CoercionRules.ForVersion(config, 31);
            for (var i = 0; i < arguments.Length; i++)
            {
                var required = type.ArgumentTypes![i];
                var val = arguments[i].UnderlyingValue;
                if (!required.Matches(val))
                {
                    var pos = i;
                    RoleDiagnostic Role() => new(RoleDiagnostic.Function, "", pos);
                    val = coercionRules.Coerce(val, required, Saxon.Value.SequenceType.AnySequence, config, Role, Loc.None)
                        .Materialize();
                }
                argVals[i] = val;
            }
            var controller = new Controller(config, new Executable(config));
            var context = (Saxon.Expr.IXPathContext)controller.NewXPathContext();
            context = fi.MakeNewContext(context, controller);
            var result = fi.Call(context, argVals);
            var groundedResult = result.Materialize();
            if (!fi.IsTrustedResultType)
            {
                var required = type.ResultType;
                if (!required.Matches(groundedResult))
                {
                    static RoleDiagnostic Role() => new(RoleDiagnostic.FunctionResult, "", 0);
                    groundedResult = coercionRules.Coerce(
                            groundedResult, required, Saxon.Value.SequenceType.AnySequence, config, Role, Loc.None)
                        .Materialize();
                }
            }
            return Wrap(groundedResult);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }
}
