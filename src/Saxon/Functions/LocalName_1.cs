// Ported from net/sf/saxon/functions/LocalName_1.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:local-name()</c> with one argument.</summary>
internal class LocalName_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        StringValue.MakeStringValue(((INodeInfo)arg).LocalPart);

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LocalNameElaborator();

    /// <summary>Evaluates <c>local-name(E)</c>.</summary>
    public class LocalNameElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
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
                    return EmptyUnicodeString.Instance;
                }
                return StringView.Of(node!.LocalPart);
            };
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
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
                    return "";
                }
                return node!.LocalPart;
            };
        }
    }
}
