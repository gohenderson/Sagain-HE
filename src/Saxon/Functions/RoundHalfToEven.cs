// Ported from net/sf/saxon/functions/RoundHalfToEven.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:round-half-to-even()</c>, with one or two arguments.</summary>
internal sealed class RoundHalfToEven : SystemFunction
{
    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        return args[0].Cardinality;
    }

    // The scale, or null if it is over int.MaxValue (so the value is unchanged).
    private static int? Scale(NumericValue scaleVal)
    {
        if (scaleVal.CompareTo(int.MaxValue) > 0)
        {
            return null;
        }
        return scaleVal.CompareTo(int.MinValue) < 0 ? int.MinValue : (int)scaleVal.ToLong();
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var val0 = (NumericValue?)arguments[0].Head();
        if (val0 is null)
        {
            return EmptySequence.Instance;
        }
        var scale = 0;
        if (arguments.Length == 2)
        {
            var scaleVal = (NumericValue?)arguments[1].Head();
            if (scaleVal is not null)
            {
                var s = Scale(scaleVal);
                if (s is null)
                {
                    return val0;
                }
                scale = s.Value;
            }
        }
        return val0.Round(scale, RoundingRule.HalfToEven);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new RoundHalfToEvenElaborator();

    /// <summary>Evaluates <c>round-half-to-even()</c>.</summary>
    public class RoundHalfToEvenElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var nullable = Cardinality.AllowsZero(fnc.GetArg(0).Cardinality);
            if (fnc.Arity == 1)
            {
                if (nullable)
                {
                    return context => ((NumericValue?)arg0Eval(context))?.Round(0, RoundingRule.HalfToEven);
                }
                return context => ((NumericValue)arg0Eval(context)!).Round(0, RoundingRule.HalfToEven);
            }
            else if (fnc.GetArg(1) is Literal lit && lit.GroundedValue is NumericValue literalScale)
            {
                var s = Scale(literalScale);
                if (s is null)
                {
                    return arg0Eval;
                }
                var scale = s.Value;
                return context => ((NumericValue?)arg0Eval(context))?.Round(scale, RoundingRule.HalfToEven);
            }
            else
            {
                var scaleArg = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var result = (NumericValue?)arg0Eval(context);
                    if (result is null)
                    {
                        return null;
                    }
                    var scaleVal = (NumericValue?)scaleArg(context);
                    var scale = 0;
                    if (scaleVal is not null)
                    {
                        var s = Scale(scaleVal);
                        if (s is null)
                        {
                            return result;
                        }
                        scale = s.Value;
                    }
                    return result.Round(scale, RoundingRule.HalfToEven);
                };
            }
        }
    }
}
