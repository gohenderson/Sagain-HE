// Ported from net/sf/saxon/style/XSLContextItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:context-item</c> element, inside <c>xsl:template</c>.</summary>
internal class XSLContextItem : StyleElement
{
    private IItemType _requiredType = AnyItemType.Instance;
    private Optionality _optionality = Optionality.Optional;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? asAtt = null;
        string? useAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            switch (attName.DisplayName)
            {
                case "as":
                    asAtt = Whitespace.Trim(att.Value);
                    break;
                case "use":
                    useAtt = Whitespace.Trim(att.Value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (asAtt is not null)
        {
            SequenceType st;
            try
            {
                st = MakeSequenceType(asAtt);
            }
            catch (XPathException e)
            {
                st = SequenceType.SingleItem;
                CompileErrorInAttribute(e, "as");
            }
            if (st.Cardinality != StaticProperty.ExactlyOne)
            {
                CompileError("The xsl:context-item/@as attribute must be an item type (no occurrence indicator allowed)", "XTSE0020");
                return;
            }
            _requiredType = st.PrimaryType;
        }
        if (useAtt is not null)
        {
            switch (useAtt)
            {
                case "required":
                    _optionality = Optionality.Required;
                    break;
                case "optional":
                    break;
                case "absent":
                    _optionality = Optionality.Prohibited;
                    break;
                default:
                    InvalidAttribute("use", "required|optional|absent");
                    break;
            }
        }
        if (asAtt is not null && _optionality == Optionality.Prohibited)
        {
            CompileError("The 'as' attribute must be omitted when use='absent' is specified",
                this is XSLGlobalContextItem ? "XTSE3089" : "XTSE3088");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (Parent is not XSLTemplate template)
        {
            CompileError("xsl:context-item can appear only as a child of xsl:template");
            return;
        }
        if (_optionality != Optionality.Required && template.TemplateName is null)
        {
            CompileError("xsl:context-item appearing in an xsl:template declaration with no name attribute must specify use=required",
                "XTSE0020");
        }
        template.SetContextItemRequirements(_requiredType, _optionality);
        var iter = IteratePrecedingSiblingAxis(AnyGNode.Instance);
        while (iter.Next() is INodeInfo prec)
        {
            if (prec.NodeKind != SaxonType.Text || !Whitespace.IsAllWhite(prec.UnicodeStringValue))
            {
                CompileError("xsl:context-item must be the first child of xsl:template");
            }
        }
    }

    /// <summary>The required type of the context item.</summary>
    public IItemType RequiredContextItemType => _requiredType;

    /// <summary>Whether a context item is required, optional or must be absent.</summary>
    public Optionality ContextValueOptionality => _optionality;
}
