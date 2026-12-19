// Ported from net/sf/saxon/style/XSLMatchingSubstring.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;

namespace Sagain.Style;

/// <summary>
/// An <c>xsl:matching-substring</c> or <c>xsl:non-matching-substring</c> element; the parent
/// <see cref="XSLAnalyzeString"/> compiles it.
/// </summary>
internal sealed class XSLMatchingSubstring : StyleElement
{
    /// <summary>The XSLT 4.0 <c>select</c> attribute, or null.</summary>
    public Expression? SelectExpression { get; private set; }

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
                    SelectExpression = MakeExpression(att.Value, att);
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
    public override void Validate(ComponentDeclaration? decl)
    {
        if (Parent is not XSLAnalyzeString)
        {
            CompileError(DisplayName + " must be immediately within xsl:analyze-string", "XTSE0010");
        }
        if (SelectExpression is not null)
        {
            CheckSelectXorContent(true);
            SelectExpression = TypeCheck("select", SelectExpression);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        throw new NotSupportedException("XSLMatchingSubstring.Compile() should not be called");
}
