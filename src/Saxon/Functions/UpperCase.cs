// Ported from net/sf/saxon/functions/UpperCase.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:upper-case()</c>.</summary>
internal class UpperCase : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context)
    {
        if (arg is null)
        {
            throw new ArgumentNullException(nameof(arg));
        }
        return StringValue.MakeUStringValue(ToUpper.Transform(arg.UnicodeStringValue));
    }

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new UpperCaseFnElaborator();

    /// <summary>Evaluates <c>upper-case()</c>.</summary>
    /// <remarks>
    /// The Java's <c>elaborateForString</c> uses Java's locale-sensitive
    /// <c>String.toUpperCase()</c>; here, as in Saxonica's .NET build, it is the default, which
    /// uses <see cref="ToUpper"/> as the other paths do.
    /// </remarks>
    public class UpperCaseFnElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(false);
            return context =>
            {
                var s0 = argEval(context);
                return s0 is null ? EmptyUnicodeString.Instance : ToUpper.Transform(s0);
            };
        }
    }
}
