// Ported from net/sf/saxon/functions/SubstringAfter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:substring-after()</c>, with the collation bound.</summary>
internal class SubstringAfter : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override bool IsSubstringMatchingFunction => true;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var s0 = GetUniStringArg(arguments[0]);
        var s1 = GetUniStringArg(arguments[1]);
        return new StringValue(DoSubstringAfter(s0, s1, (ISubstringMatcher)StringCollator!));
    }

    private static UnicodeString DoSubstringAfter(UnicodeString? arg1, UnicodeString? arg2, ISubstringMatcher collator)
    {
        arg1 ??= EmptyUnicodeString.Instance;
        arg2 ??= EmptyUnicodeString.Instance;
        if (arg2.IsEmpty)
        {
            return arg1;
        }
        if (arg1.IsEmpty)
        {
            return EmptyUnicodeString.Instance;
        }
        return collator.SubstringAfter(arg1, arg2);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SubstringAfterFnElaborator();

    /// <summary>Evaluates <c>substring-after()</c>.</summary>
    public class SubstringAfterFnElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (SubstringAfter)fnc.TargetFunction;
            var stringCollator = (ISubstringMatcher)fn.StringCollator!;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
            var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForUnicodeString(true);
            if (stringCollator is CodepointCollator)
            {
                return context =>
                {
                    var s0 = arg0Eval(context)!;
                    var s1 = arg1Eval(context)!;
                    if (s1.IsEmpty)
                    {
                        return s0;
                    }
                    if (s0.IsEmpty)
                    {
                        return EmptyUnicodeString.Instance;
                    }
                    var i = s0.IndexOf(s1, 0);
                    if (i < 0)
                    {
                        return EmptyUnicodeString.Instance;
                    }
                    return s0.Substring(i + s1.Length);
                };
            }
            return context =>
            {
                var s0 = arg0Eval(context)!;
                var s1 = arg1Eval(context)!;
                if (s1.IsEmpty)
                {
                    return s0;
                }
                if (s0.IsEmpty)
                {
                    return EmptyUnicodeString.Instance;
                }
                return stringCollator.SubstringAfter(s0, s1);
            };
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (SubstringAfter)fnc.TargetFunction;
            var stringCollator = (ISubstringMatcher)fn.StringCollator!;
            if (stringCollator is CodepointCollator)
            {
                var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForString(true);
                var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForString(true);
                return context =>
                {
                    var s0 = arg0Eval(context)!;
                    var s1 = arg1Eval(context)!;
                    if (s1.Length == 0)
                    {
                        return s0;
                    }
                    if (s0.Length == 0)
                    {
                        return "";
                    }
                    var i = s0.IndexOf(s1, 0, StringComparison.Ordinal);
                    if (i < 0)
                    {
                        return "";
                    }
                    return s0.Substring(i + s1.Length);
                };
            }
            return base.ElaborateForString(zeroLengthWhenAbsent);
        }
    }
}
