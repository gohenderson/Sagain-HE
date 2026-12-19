// Ported from net/sf/saxon/functions/Number_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:number()</c> with one argument.</summary>
internal class Number_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) => ToNumber((AtomicValue)arg);

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => DoubleValue.NaN;

    /// <inheritdoc/>
    public override Expression TypeCheckCaller(FunctionCall caller, ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (caller is null)
        {
            throw new ArgumentNullException(nameof(caller));
        }
        if (caller.GetArg(0).IsCallOn<Number_1>())
        {
            caller.SetArg(0, ((FunctionCall)caller.GetArg(0)).GetArg(0));
        }
        return caller;
    }

    /// <summary>Converts a value to a double as <c>number()</c> does: NaN if it can't be.</summary>
    /// <param name="arg0">The value, or null.</param>
    public static DoubleValue ToNumber(AtomicValue? arg0)
    {
        switch (arg0)
        {
            case BooleanValue:
                return (DoubleValue)Converter.BooleanToDouble.Instance.ConvertValue(arg0);
            case NumericValue:
                return (DoubleValue)Converter.NumericToDouble.Instance.ConvertValue(arg0);
            case StringValue and not AnyUriValue:
                var cr = StringToDouble11.Instance.Convert(arg0);
                return cr is ValidationFailure ? DoubleValue.NaN : (DoubleValue)cr;
            default:
                return DoubleValue.NaN;
        }
    }

    /// <summary>Converts a value to a double, using the configuration's rules for strings: NaN if it can't be.</summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="config">The configuration.</param>
    public static DoubleValue Convert(AtomicValue? value, Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        try
        {
            return value switch
            {
                null => DoubleValue.NaN,
                BooleanValue b => new DoubleValue(b.BoolValue ? 1.0e0 : 0.0e0),
                DoubleValue d => d,
                NumericValue n => new DoubleValue(n.ToDouble()),
                StringValue and not AnyUriValue =>
                    new DoubleValue(config.ConversionRules.StringToDoubleConverter.StringToNumber(value.UnicodeStringValue)),
                _ => DoubleValue.NaN,
            };
        }
        catch (FormatException)
        {
            return DoubleValue.NaN;
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NumberFnElaborator();

    /// <summary>Evaluates <c>number(E)</c>.</summary>
    public class NumberFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            return context => ToNumber((AtomicValue?)argEval(context));
        }
    }
}
