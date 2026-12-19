// Ported from net/sf/saxon/style/XSLMergeAction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;

namespace Sagain.Style;

/// <summary>An <c>xsl:merge-action</c> element: what <c>xsl:merge</c> does with each group.</summary>
internal class XSLMergeAction : StyleElement
{
    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        CompileSequenceConstructor(compilation, decl, true);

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
        if (Parent is not XSLMerge)
        {
            CompileError("xsl:merge-action may appear only as a child of xsl:merge", "XTSE0010");
        }
    }
}
