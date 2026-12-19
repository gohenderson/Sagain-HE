// Ported from net/sf/saxon/style/XSLWhen.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Style;

/// <summary>An <c>xsl:when</c> element, within <c>xsl:choose</c>.</summary>
internal class XSLWhen : StyleElement
{
    private Expression? _select;

    /// <summary>The <c>test</c> expression.</summary>
    public Expression? Condition { get; private set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "test")
            {
                Condition = MakeExpression(att.Value, att);
            }
            else if (f == "select")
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
        if (Condition is null)
        {
            ReportAbsence("test");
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
            CompileError("xsl:when must be immediately within xsl:choose or xsl:switch", "XTSE0010");
        }
        Condition = TypeCheck("test", Condition);
        if (_select is not null && HasChildNodes)
        {
            CompileError("xsl:when element must be empty if @select is present", "XTSE3185");
        }
    }

    /// <summary>Compiles to nothing: the parent compiles the content.</summary>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;

    /// <summary>The content, or the <c>select</c> expression (XSLT 4.0) if there is one.</summary>
    public override Expression CompileSequenceConstructor(Compilation compilation, ComponentDeclaration decl, bool includeParams) =>
        _select ?? base.CompileSequenceConstructor(compilation, decl, includeParams);
}
