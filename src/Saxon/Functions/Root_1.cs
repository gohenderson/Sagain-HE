// Ported from net/sf/saxon/functions/Root_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:root()</c> with one argument.</summary>
/// <remarks>XPath 4.0's JNodes aren't ported, so the argument is always an XML node.</remarks>
internal class Root_1 : SystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var prop = StaticProperty.OrderedNodeset |
                   StaticProperty.SingleDocumentNodeset |
                   StaticProperty.NoNodesNewlyCreated;
        if (Arity == 0 || (arguments[0].SpecialProperties & StaticProperty.ContextDocumentNodeset) != 0)
        {
            prop |= StaticProperty.ContextDocumentNodeset;
        }
        return prop;
    }

    private static IItem RootOf(IGNode node) =>
        node is INodeInfo n ? n.Root : throw new ArgumentException("not a node", nameof(node));

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var node = (IGNode?)arguments[0].Head();
        return node is null ? EmptySequence.Instance : RootOf(node);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new RootFnElaborator();

    /// <summary>Evaluates <c>root(E)</c>.</summary>
    public class RootFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            return context =>
            {
                var focus = (IGNode?)arg0Eval(context);
                return focus is null ? null : RootOf(focus);
            };
        }
    }
}
