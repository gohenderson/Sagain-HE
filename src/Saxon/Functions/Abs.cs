// Ported from net/sf/saxon/functions/Abs.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:abs()</c>.</summary>
internal sealed class Abs : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) => ((NumericValue)arg).Abs();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AbsElaborator();

    /// <summary>Evaluates <c>abs(E)</c>.</summary>
    public class AbsElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var nullable = Cardinality.AllowsZero(fnc.GetArg(0).Cardinality);
            if (nullable)
            {
                return context => ((NumericValue?)argEval(context))?.Abs();
            }
            return context => ((NumericValue)argEval(context)!).Abs();
        }
    }
}
