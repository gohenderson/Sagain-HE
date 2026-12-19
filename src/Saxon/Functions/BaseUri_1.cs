// Ported from net/sf/saxon/functions/BaseUri_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:base-uri()</c> with one argument.</summary>
internal class BaseUri_1 : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var node = (INodeInfo?)arguments[0].Head();
        var s = node?.BaseUri;
        return s is null ? EmptySequence.Instance : new AnyUriValue(s);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new BaseUriFnElaborator();

    /// <summary>Evaluates <c>base-uri(E)</c>.</summary>
    public class BaseUriFnElaborator : ItemElaborator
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
                if (nullable && node is null)
                {
                    return null;
                }
                var s = node!.BaseUri;
                return s is null ? null : new AnyUriValue(s);
            };
        }
    }
}
