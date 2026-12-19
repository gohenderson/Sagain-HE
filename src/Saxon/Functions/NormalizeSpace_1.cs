// Ported from net/sf/saxon/functions/NormalizeSpace_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:normalize-space()</c> with one argument.</summary>
internal class NormalizeSpace_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context)
    {
        if (arg is null)
        {
            throw new ArgumentNullException(nameof(arg));
        }
        return new StringValue(NormalizeSpace(arg.UnicodeStringValue));
    }

    /// <summary>The string with its whitespace collapsed.</summary>
    /// <param name="sv">The string, or null.</param>
    public static UnicodeString NormalizeSpace(UnicodeString? sv) =>
        sv is null ? EmptyUnicodeString.Instance : Whitespace.CollapseWhitespace(sv);

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        var call = new NormalizeSpaceCall(this, arguments);
        call.SetRetainedStaticContext(LocalRetainedStaticContext);
        return call;
    }

    /// <summary>A call, whose effective boolean value is found without collapsing. (An anonymous class in the Java.)</summary>
    private sealed class NormalizeSpaceCall : SystemFunctionCall
    {
        public NormalizeSpaceCall(NormalizeSpace_1 fn, Expression[] arguments)
            : base(fn, arguments)
        {
        }

        public override bool EffectiveBooleanValue(IXPathContext context)
        {
            var sv = (AtomicValue?)GetArg(0).EvaluateItem(context);
            return sv is not null && !Whitespace.IsAllWhite(sv.UnicodeStringValue);
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NormalizeSpaceFnElaborator();

    /// <summary>Evaluates <c>normalize-space(E)</c>.</summary>
    public class NormalizeSpaceFnElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override bool ReturnZeroLengthWhenAbsent => true;

        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
            return context => Whitespace.CollapseWhitespace(argEval(context)!);
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForString(zeroLengthWhenAbsent);
            return context =>
            {
                var input = argEval(context);
                if (string.IsNullOrEmpty(input))
                {
                    return HandleNullString(zeroLengthWhenAbsent);
                }
                return Whitespace.CollapseWhitespace(input!);
            };
        }

        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(false);
            return context =>
            {
                var input = argEval(context);
                if (input is null || input.IsEmpty)
                {
                    return false;
                }
                return !Whitespace.IsAllWhite(input);
            };
        }
    }
}
