// Ported from net/sf/saxon/functions/ApplyFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions.Registry;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary><c>fn:apply($function, $arguments)</c>: a dynamic call with the arguments in an array.</summary>
/// <remarks>
/// <para>
/// The Java rewrites <c>apply($map, [k, ...])</c> and <c>apply($array, [k, ...])</c> as
/// <c>map:get($map, k)</c> or <c>array:get($array, k)</c> whatever the number of members in the
/// square array constructor, so extra arguments are dropped instead of raising FOAP0001 (and an
/// empty constructor would fail); the port rewrites only a constructor with one member
/// (SAXON-BUGS.md, bug 33).
/// </para>
/// <para>
/// Not ported: the Java's handling of a sequence-variadic function, which builds a value and
/// then doesn't use it, and the <c>dyn</c> attribute kept for SEF files.
/// </para>
/// </remarks>
internal sealed class ApplyFn : SystemFunction
{
    /// <summary>The result item type: the supplied function's, where known.</summary>
    /// <param name="args">The arguments.</param>
    public override IItemType GetResultItemType(Expression[] args)
    {
        // Item type of the result is the same as that of the supplied function
        var fnType = args![0].ItemType;
        return fnType switch
        {
            MapType mt => mt.ValueType.PrimaryType,
            ArrayItemType at => at.MemberType.PrimaryType,
            IFunctionItemType fit => fit.ResultType.PrimaryType,
            _ => AnyItemType.Instance,
        };
    }

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (arguments is not null && arguments.Length == 2 && arguments[1] is SquareArrayConstructor { NumberOfOperands: 1 })
        {
            var target = arguments[0];
            if (target.ItemType is MapType)
            {
                // Convert $map($key) to map:get($map, $key)
                // This improves streamability analysis - see accumulator-053
                return MakeGetCall(visitor, MapFunctionSet.GetInstance(31), contextInfo, arguments);
            }
            if (target.ItemType is ArrayItemType)
            {
                // Convert $array($key) to array:get($array, $key)
                return MakeGetCall(visitor, ArrayFunctionSet.GetInstance(31), contextInfo, arguments);
            }
        }
        return null;
    }

    private static Expression MakeGetCall(ExpressionVisitor visitor, BuiltInFunctionSet fnSet, ContextItemStaticInfo contextInfo,
                                          Expression[] arguments)
    {
        var target = arguments[0];
        var key = ((SquareArrayConstructor)arguments[1]).GetOperand(0).ChildExpression;
        var getter = (SystemFunctionCall)fnSet.MakeFunction("get", 2).MakeFunctionCall(target, key);
        getter.SetRetainedStaticContext(target.RetainedStaticContext);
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
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var version = RetainedStaticContext!.PackageData.HostLanguageVersion;
        var is40 = version >= 40;
        var function = (IFunctionItem)arguments![0].Head()!;
        var config = context.Configuration;
        var coercionRules = CoercionRules.ForVersion(config, version);
        var fit = function.FunctionItemType;
        var args = (ArrayItem)arguments[1].Head()!;
        if (is40 && function.Arity != args.ArrayLength)
        {
            // In 4.0, excess arguments are ignored
            args = args.SubArray(0, function.Arity);
        }
        if (function.Arity != args.ArrayLength)
        {
            throw new XPathException(
                    "Number of arguments required for dynamic call to " + function.Description + " is " + function.Arity +
                    "; number supplied = " + args.ArrayLength, "FOAP0001")
                .WithXPathContext(context);
        }
        var argArray = new ISequence[args.ArrayLength];
        if (ReferenceEquals(fit, AnyFunctionType.Instance))
        {
            for (var i = 0; i < argArray.Length; i++)
            {
                argArray[i] = args.Get(i);
            }
        }
        else
        {
            for (var i = 0; i < argArray.Length; i++)
            {
                var expected = fit.ArgumentTypes![i];
                var pos = i;
                RoleDiagnostic Role() => new(RoleDiagnostic.Function, "fn:apply", pos + 1);
                var converted = coercionRules.Coerce(args.Get(i), expected, SequenceType.AnySequence, config, Role, Loc.None);
                argArray[i] = converted.Materialize();
            }
        }
        var rawResult = DynamicCall(function, context, argArray);
        if (function.IsTrustedResultType)
        {
            // trust system functions to return a result of the correct type
            return rawResult;
        }
        // Check the result of the function
        static RoleDiagnostic ResultRole() => new(RoleDiagnostic.FunctionResult, "fn:apply", -1);
        return coercionRules.Coerce(rawResult, fit.ResultType, SequenceType.AnySequence, config, ResultRole, Loc.None);
    }
}
