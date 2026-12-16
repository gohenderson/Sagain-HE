// Ported from net/sf/saxon/style/XSLText.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Linked;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:text</c> instruction.</summary>
internal class XSLText : XSLLeafNodeConstructor
{
    private bool _disable;
    private Sagain.Value.StringValue _value = Sagain.Value.StringValue.EmptyString;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? disableAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "disable-output-escaping")
            {
                disableAtt = Whitespace.Trim(att.Value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (disableAtt is not null)
        {
            _disable = ProcessBooleanAttribute("disable-output-escaping", disableAtt);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _value = Sagain.Value.StringValue.EmptyString;
        foreach (var child in Children())
        {
            if (child is StyleElement se)
            {
                se.CompileError("xsl:text must not contain child elements", "XTSE0010");
                return;
            }
            _value = new Sagain.Value.StringValue(child.UnicodeStringValue);
        }
        base.Validate(decl);
    }

    /// <summary>Not applicable: <c>xsl:text</c> has no <c>select</c> attribute.</summary>
    protected override string ErrorCodeForSelectPlusContent => "";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (IsExpandingText)
        {
            using var kids = IterateChildAxis(AnyGNode.Instance);
            if (kids.Next() is TextImpl child)
            {
                var contents = new List<Expression>(10);
                CompileContentValueTemplate(child, contents);
                var block = Block.MakeBlock(contents);
                block.SetLocation(AllocateLocation());
                return block;
            }
            return new ValueOf(new StringLiteral(Sagain.Value.StringValue.EmptyString), _disable, false);
        }
        return new ValueOf(Literal.MakeLiteral(_value), _disable, false);
    }
}
