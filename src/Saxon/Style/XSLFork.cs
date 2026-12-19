// Ported from net/sf/saxon/style/XSLFork.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Style;

/// <summary>An <c>xsl:fork</c> instruction: a sequence of <c>xsl:sequence</c> instructions, or one <c>xsl:for-each-group</c>.</summary>
internal sealed class XSLFork : StyleElement
{
    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => false;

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
        var foundGroup = 0;
        var foundSequence = 0;
        foreach (var child in Children())
        {
            if (child is XSLSequence)
            {
                foundSequence++;
            }
            else if (child is XSLForEachGroup)
            {
                foundGroup++;
            }
            else if (child is XSLFallback)
            {
                // no action
            }
            else
            {
                CompileError(child.DisplayName + " cannot appear as a child of xsl:fork");
            }
        }
        if (foundGroup > 1)
        {
            CompileError("xsl:fork contains more than one xsl:for-each-group instruction");
        }
        if (foundGroup > 0 && foundSequence > 0)
        {
            CompileError("Cannot mix xsl:sequence and xsl:for-each-group within xsl:fork");
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var content = CompileSequenceConstructor(compilation, decl, true);
        return content is Block block ? new Fork(block.Operanda).WithLocation(SaveLocation()) : content;
    }
}
