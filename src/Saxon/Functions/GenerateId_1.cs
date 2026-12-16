// Ported from net/sf/saxon/functions/GenerateId_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:generate-id()</c> with one argument.</summary>
internal class GenerateId_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        base.GetSpecialProperties(arguments) & ~StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) => GenerateId((IGNode)arg);

    /// <summary>A unique identifier for a node.</summary>
    /// <param name="node">The node.</param>
    public static StringValue GenerateId(IGNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        var buffer = new StringBuilder(16);
        node.GenerateId(buffer);
        return new StringValue(buffer.ToString());
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new GenerateIdElaborator();

    /// <summary>Evaluates <c>generate-id(E)</c>.</summary>
    public class GenerateIdElaborator : StringElaborator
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
                var node = (IGNode?)argEval(context);
                if (nullable && node is null)
                {
                    return EmptyUnicodeString.Instance;
                }
                return GenerateId(node!).UnicodeStringValue;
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
                var node = (IGNode?)argEval(context);
                if (nullable && node is null)
                {
                    return "";
                }
                return GenerateId(node!).StringValue;
            };
        }
    }
}
