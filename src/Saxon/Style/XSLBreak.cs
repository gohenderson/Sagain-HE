// Ported from net/sf/saxon/style/XSLBreak.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Style;

/// <summary>An <c>xsl:break</c> instruction.</summary>
internal sealed class XSLBreak : XSLBreakOrContinue
{
    private Expression? _select;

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
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        ValidatePosition();
        if (XslIterate is null)
        {
            CompileError(DisplayName + " must be a descendant of an xsl:iterate instruction", "XTSE3120");
        }
        if (_select is not null && HasChildNodes)
        {
            CompileError("An xsl:break element with a select attribute must be empty", "XTSE3125");
        }
        _select = TypeCheck("select", _select);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var val = _select ?? CompileSequenceConstructor(compilation, decl, false);
        var brake = new BreakInstr();
        brake.SetLocation(SaveLocation());
        brake.SetRetainedStaticContext(MakeRetainedStaticContext());
        return Block.MakeBlock(val, brake);
    }
}
