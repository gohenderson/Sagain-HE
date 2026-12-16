// Ported from net/sf/saxon/style/XSLOtherwise.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Style;

/// <summary>An <c>xsl:otherwise</c> element, within <c>xsl:choose</c>.</summary>
internal class XSLOtherwise : StyleElement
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
                if (RequireXslt40Attribute("select"))
                {
                    _select = MakeExpression(att.Value, att);
                }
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
    protected internal override bool MarkTailCalls()
    {
        Trans.StackGuard.CheckStatic(Trans.StackGuard.StylesheetTooDeep, this);
        var last = GetLastChildInstruction();
        return last is not null && last.MarkTailCalls();
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (Parent is not XSLChooseOrSwitch)
        {
            CompileError("xsl:otherwise must be immediately within xsl:choose or xsl:switch", "XTSE0010");
        }
        if (_select is not null && HasChildNodes)
        {
            CompileError("xsl:otherwise element must be empty if @select is present", "XTSE3185");
        }
    }

    /// <summary>Not called: the parent compiles the content.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        throw new NotSupportedException("XSLOtherwise#compile() should not be called");

    /// <summary>The content, or the <c>select</c> expression (XSLT 4.0) if there is one.</summary>
    public override Expression CompileSequenceConstructor(Compilation compilation, ComponentDeclaration decl, bool includeParams) =>
        _select ?? base.CompileSequenceConstructor(compilation, decl, includeParams);
}
