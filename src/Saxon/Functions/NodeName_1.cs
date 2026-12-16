// Ported from net/sf/saxon/functions/NodeName_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:node-name()</c> with one argument.</summary>
internal class NodeName_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) => NodeName((INodeInfo)arg);

    /// <summary>The name of a node, or null if it has none.</summary>
    /// <param name="node">The node.</param>
    public static QNameValue? NodeName(INodeInfo node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (node.LocalPart.Length == 0)
        {
            return null;
        }
        return new QNameValue(node.Prefix, node.NamespaceUri, node.LocalPart, BuiltInAtomicType.QName);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NodeNameFnElaborator();

    /// <summary>Evaluates <c>node-name(E)</c>.</summary>
    public class NodeNameFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            return context =>
            {
                var node = (INodeInfo?)argEval(context);
                if (node is null || node.LocalPart.Length == 0)
                {
                    return null;
                }
                return new QNameValue(node.Prefix, node.NamespaceUri, node.LocalPart, BuiltInAtomicType.QName);
            };
        }
    }
}
