// Ported from net/sf/saxon/functions/Round.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:round()</c>, with one, two or (XPath 4.0) three arguments.</summary>
/// <remarks>Java's nested enum <c>Round.RoundingRule</c> is <see cref="Functions.RoundingRule"/>.</remarks>
internal sealed class Round : SystemFunction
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
        var scaleRnd = 0;
        var roundingRule = RoundingRule.HalfToCeiling;
        if (arguments.Length >= 2)
        {
            var scaleVal = (NumericValue?)arguments[1].Head();
            scaleRnd = scaleVal is null ? 0 : unchecked((int)scaleVal.ToLong());
        }
        if (arguments.Length >= 3)
        {
            var rounding = (StringValue?)arguments[2].Head();
            roundingRule = rounding is null ? RoundingRule.HalfToCeiling : GetRoundingRule(rounding.StringValue);
        }
        return roundingRule == RoundingRule.HalfToCeiling ? val0.Round(scaleRnd) : val0.Round(scaleRnd, roundingRule);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new RoundElaborator();

    /// <summary>Evaluates <c>round()</c>.</summary>
    public class RoundElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var nullable = Cardinality.AllowsZero(fnc.GetArg(0).Cardinality);
            if (fnc.Arity == 1)
            {
                if (nullable)
                {
                    return context => ((NumericValue?)argEval(context))?.Round(0);
                }
                return context => ((NumericValue)argEval(context)!).Round(0);
            }
            else if (fnc.Arity == 2)
            {
                var scaleArg = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var result = (NumericValue?)argEval(context);
                    if (result is null)
                    {
                        return null;
                    }
                    var scaleArgVal = (IntegerValue?)scaleArg(context);
                    if (scaleArgVal is null)
                    {
                        return result.Round(0);
                    }
                    return result.Round(unchecked((int)scaleArgVal.ToLong()));
                };
            }
            else
            {
                var scaleArg = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
                var modeArg = fnc.GetArg(2).MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var result = (NumericValue?)argEval(context);
                    if (result is null)
                    {
                        return null;
                    }
                    var scaleArgVal = (IntegerValue?)scaleArg(context);
                    var scale = scaleArgVal is null ? 0 : unchecked((int)scaleArgVal.ToLong());
                    var midpointModeVal = (StringValue?)modeArg(context);
                    var mode = midpointModeVal is null ? RoundingRule.HalfToCeiling : GetRoundingRule(midpointModeVal.StringValue);
                    return mode == RoundingRule.HalfToCeiling ? result.Round(scale) : result.Round(scale, mode);
                };
            }
        }
    }

    /// <summary>The rounding rule with an XPath 4.0 name, such as <c>half-to-even</c>.</summary>
    /// <param name="s">The name.</param>
    /// <exception cref="ArgumentException">It isn't a rounding rule's name.</exception>
    public static RoundingRule GetRoundingRule(string s) => s switch
    {
        "toward-zero" => RoundingRule.TowardZero,
        "away-from-zero" => RoundingRule.AwayFromZero,
        "ceiling" => RoundingRule.Ceiling,
        "floor" => RoundingRule.Floor,
        "half-toward-zero" => RoundingRule.HalfTowardZero,
        "half-away-from-zero" => RoundingRule.HalfAwayFromZero,
        "half-to-ceiling" => RoundingRule.HalfToCeiling,
        "half-to-floor" => RoundingRule.HalfToFloor,
        "half-to-even" => RoundingRule.HalfToEven,
        _ => throw new ArgumentException("Invalid rounding mode " + s, nameof(s)),
    };
}
