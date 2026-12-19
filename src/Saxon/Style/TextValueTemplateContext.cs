// Ported from net/sf/saxon/style/TextValueTemplateContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type.GNode;

namespace Sagain.Style;

/// <summary>
/// The static context of a text value template: that of its parent element, except that
/// variables declared by preceding sibling instructions are in scope too.
/// </summary>
internal class TextValueTemplateContext : ExpressionContext
{
    private readonly TextValueTemplateNode _textNode;

    /// <summary>Makes the context.</summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="textNode">The text node.</param>
    public TextValueTemplateContext(StyleElement parent, TextValueTemplateNode textNode)
        : base(parent, null)
    {
        _textNode = textNode;
    }

    /// <inheritdoc/>
    public override Expression BindVariable(StructuredQName qName)
    {
        var siblingVar = BindLocalVariable(qName);
        if (siblingVar is null)
        {
            return base.BindVariable(qName);
        }
        var var = new LocalVariableReference(qName);
        siblingVar.RegisterReference(var);
        return var;
    }

    private SourceBinding? BindLocalVariable(StructuredQName qName)
    {
        using var preceding = _textNode.IteratePrecedingSiblingAxis(AnyGNode.Instance);
        while (preceding.Next() is INodeInfo curr)
        {
            if (curr is XSLGeneralVariable gv)
            {
                var sourceBinding = gv.GetBindingInformation(qName);
                if (sourceBinding is not null)
                {
                    return sourceBinding;
                }
            }
        }
        return null;
    }
}
