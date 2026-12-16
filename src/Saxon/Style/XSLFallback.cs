// Ported from net/sf/saxon/style/XSLFallback.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Style;

/// <summary>An <c>xsl:fallback</c> element: its content is used only if its parent isn't available.</summary>
internal class XSLFallback : StyleElement
{
    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool SeesAvuncularVariables() => false;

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

    /// <summary>Compiles to nothing: the parent compiles the content if it needs it.</summary>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;

    /// <summary>The element's own version attribute, or else the compiler's XSLT version.</summary>
    internal override int EffectiveVersion =>
        GetAttributeValue("version") is not null ? base.EffectiveVersion : Compilation.CompilerInfo.XsltVersion;
}
