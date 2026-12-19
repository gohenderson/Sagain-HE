// Ported from net/sf/saxon/style/XSLApplyImports.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:apply-imports</c> instruction.</summary>
/// <remarks>The check for <c>xsl:override</c> (XTSE3460) is left out: packages aren't ported.</remarks>
internal class XSLApplyImports : StyleElement
{
    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            CheckUnknownAttribute(att.NodeName);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var child in Children())
        {
            if (child is XSLWithParam)
            {
                // OK
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:apply-imports", "XTSE0010");
                }
            }
            else
            {
                CompileError("Child element " + child.DisplayName +
                             " is not allowed as a child of xsl:apply-imports", "XTSE0010");
            }
        }
        for (var parent = Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is XSLOverride)
            {
                CompileError("xsl:apply-imports cannot be used in a template rule declared within xsl:override", "XTSE3460");
            }
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new ApplyImports();
        inst.ActualParams = GetWithParamInstructions(inst, compilation, decl, false);
        inst.TunnelParams = GetWithParamInstructions(inst, compilation, decl, true);
        inst.SetLocation(SaveLocation());
        return inst;
    }
}
