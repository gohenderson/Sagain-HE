// Ported from net/sf/saxon/functions/Contains.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:contains()</c>, with the collation bound.</summary>
internal class Contains : CollatingFunctionFixed, IArityTwoFunction
{
    /// <inheritdoc/>
    public override bool IsSubstringMatchingFunction => true;

    private static bool DoContains(StringValue? arg0, StringValue? arg1, ISubstringMatcher collator)
    {
        if (arg1 is null || arg1.IsEmpty || collator.IsEqualToEmpty(arg1.UnicodeStringValue))
        {
            return true;
        }
        if (arg0 is null || arg0.IsEmpty)
        {
            return false;
        }
        return collator.Contains(arg0.UnicodeStringValue, arg1.UnicodeStringValue);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return Call2(context, arguments[0], arguments[1]);
    }

    /// <inheritdoc/>
    public ISequence Call2(IXPathContext context, ISequence arg0, ISequence arg1)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        if (arg1 is null)
        {
            throw new ArgumentNullException(nameof(arg1));
        }
        var s0 = (StringValue?)arg0.Head();
        var s1 = (StringValue?)arg1.Head();
        return BooleanValue.Get(DoContains(s0, s1, (ISubstringMatcher)StringCollator!));
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ContainsFnElaborator();

    /// <summary>Evaluates <c>contains()</c>, <c>starts-with()</c> or <c>ends-with()</c>.</summary>
    public class ContainsFnElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (CollatingFunctionFixed)fnc.TargetFunction;
            var collation = (ISubstringMatcher)fn.StringCollator!;
            var name = fnc.FunctionName!.LocalPart;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
            var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForUnicodeString(true);
            return name switch
            {
                "contains" => context => collation.Contains(arg0Eval(context)!, arg1Eval(context)!),
                "starts-with" => context => collation.StartsWith(arg0Eval(context)!, arg1Eval(context)!),
                "ends-with" => context => collation.EndsWith(arg0Eval(context)!, arg1Eval(context)!),
                _ => throw new NotSupportedException(),
            };
        }
    }
}
