// Ported from net/sf/saxon/style/XSLValueOf.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:value-of</c> instruction.</summary>
/// <remarks>
/// The XSLT 4.0 <c>cdata</c> attribute isn't ported: the port's <see cref="ValueOf"/> has no
/// CDATA expression, so a stylesheet using it gets a static error.
/// </remarks>
internal sealed class XSLValueOf : XSLLeafNodeConstructor
{
    private bool _disable;
    private Expression? _separator;
    private Expression? _cdata;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? disableAtt = null;
        string? cdataAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "disable-output-escaping":
                    disableAtt = Whitespace.Trim(value);
                    break;
                case "select":
                    SelectExpression = MakeExpression(value, att);
                    break;
                case "separator":
                    _separator = MakeAttributeValueTemplate(value, att);
                    break;
                case "cdata":
                    cdataAtt = value;
                    _cdata = MakeAttributeValueTemplate(cdataAtt, att);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (disableAtt is not null && cdataAtt is null)
        {
            _disable = ProcessBooleanAttribute("disable-output-escaping", disableAtt);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        base.Validate(decl);
        SelectExpression = TypeCheck("select", SelectExpression);
        _separator = TypeCheck("separator", _separator);
        _cdata = TypeCheck("cdata", _cdata);
    }

    /// <inheritdoc/>
    protected override string ErrorCodeForSelectPlusContent => "XTSE0870";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var config = Configuration;
        if (_separator is null && SelectExpression is not null && LocalPart == "value-of" && XPath10ModeIsEnabled())
        {
            SelectExpression = config.GetTypeChecker(true).ProcessValueOf(SelectExpression, config);
        }
        else
        {
            _separator ??= SelectExpression is null
                ? new StringLiteral(Sagain.Value.StringValue.EmptyString)
                : new StringLiteral(Sagain.Value.StringValue.SingleSpace);
        }
        var inst = new ValueOf(SelectExpression, _disable, false);
        inst.SetRetainedStaticContext(MakeRetainedStaticContext());
        if (_cdata is not null)
        {
            CompileError("The cdata attribute of xsl:value-of is not yet supported", StyleNodeFactory.NotPortedErrorCode);
        }
        CompileContent(compilation, decl, inst, _separator);
        return inst.WithLocation(SaveLocation());
    }
}
