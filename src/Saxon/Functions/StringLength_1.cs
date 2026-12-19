// Ported from net/sf/saxon/functions/StringLength_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:string-length()</c> with one argument: the length in code points.</summary>
internal class StringLength_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => Int64Value.Zero;

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context)
    {
        if (arg is null)
        {
            throw new ArgumentNullException(nameof(arg));
        }
        return Int64Value.MakeIntegerValue(arg.UnicodeStringValue.Length);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new StringLengthFnElaborator();

    /// <summary>Evaluates <c>string-length(E)</c>.</summary>
    public class StringLengthFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
            return context => Int64Value.MakeIntegerValue(argEval(context)!.Length);
        }
    }
}
