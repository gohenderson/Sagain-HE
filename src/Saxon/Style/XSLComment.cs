// Ported from net/sf/saxon/style/XSLComment.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:comment</c> instruction.</summary>
internal sealed class XSLComment : XSLLeafNodeConstructor
{
    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "select")
            {
                SelectExpression = MakeExpression(att.Value, att);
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
        SelectExpression = TypeCheck("select", SelectExpression);
        base.Validate(decl);
    }

    /// <inheritdoc/>
    protected override string ErrorCodeForSelectPlusContent => "XTSE0940";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new Comment();
        CompileContent(compilation, decl, inst, new StringLiteral(Sagain.Value.StringValue.SingleSpace));
        return inst.WithLocation(SaveLocation());
    }
}
