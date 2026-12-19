// Ported from net/sf/saxon/style/XSLOnCompletion.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Om;
using Sagain.Type.GNode;

namespace Sagain.Style;

/// <summary>An <c>xsl:on-completion</c> element, compiled by its parent <see cref="XSLIterate"/>.</summary>
internal sealed class XSLOnCompletion : StyleElement
{
    private Expression? _select;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "select")
            {
                _select = MakeExpression(att.Value, att);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var parent = (StyleElement)Parent!;
        if (parent is not XSLIterate)
        {
            CompileError("xsl:on-completion is not allowed as a child of " + parent.DisplayName, "XTSE0010");
        }
        var iter = IteratePrecedingSiblingAxis(NodeKindType.Element);
        while (iter.Next() is INodeInfo sib)
        {
            if (sib is not (XSLFallback or XSLLocalParam))
            {
                CompileError("xsl:on-completion must be the first child of xsl:iterate after the xsl:param elements", "XTSE0010");
            }
        }
        if (_select is not null && IterateChildAxis(null).Next() is not null)
        {
            CompileError("An xsl:on-completion element with a select attribute must be empty", "XTSE3125");
        }
        _select = TypeCheck("select", _select);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        _select ?? CompileSequenceConstructor(compilation, decl, true);
}
