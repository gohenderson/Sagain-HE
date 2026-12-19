// Ported from net/sf/saxon/functions/NamespaceUriFn_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:namespace-uri()</c> with one argument.</summary>
internal class NamespaceUriFn_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        new AnyUriValue(((INodeInfo)arg).NamespaceUri.ToString());

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => new AnyUriValue("");

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NamespaceUriFnElaborator();

    /// <summary>Evaluates <c>namespace-uri(E)</c>.</summary>
    public class NamespaceUriFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var arg = fnc.GetArg(0);
            var nullable = Cardinality.AllowsZero(arg.Cardinality);
            var argEval = arg.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var node = (INodeInfo?)argEval(context);
                var uri = nullable && node is null ? NamespaceUri.Null : node!.NamespaceUri;
                return new AnyUriValue(uri.ToString());
            };
        }
    }
}
