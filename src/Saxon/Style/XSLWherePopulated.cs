// Ported from net/sf/saxon/style/XSLWherePopulated.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Style;

/// <summary>An <c>xsl:where-populated</c> instruction.</summary>
internal sealed class XSLWherePopulated : StyleElement
{
    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MayContainFallback() => true;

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
    }

    /// <inheritdoc/>
    /// <remarks>The Java keeps a <c>select</c> field that nothing sets; the port compiles the content directly.</remarks>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        new WherePopulated(CompileSequenceConstructor(compilation, decl, false));
}
