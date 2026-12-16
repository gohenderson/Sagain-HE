// Ported from net/sf/saxon/style/XSLCallTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:call-template</c> instruction.</summary>
/// <remarks>
/// Not ported: calls to <c>xsl:original</c> (packages aren't ported).
/// </remarks>
internal class XSLCallTemplate : StyleElement
{
    private static readonly StructuredQName ErrorTemplateName = new("saxon", NamespaceUri.Saxon, "error-template");

    private StructuredQName? _calledTemplateName;
    private NamedTemplate? _template;
    private bool _useTailRecursion;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAttribute = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "name")
            {
                nameAttribute = Whitespace.Trim(att.Value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (nameAttribute is null)
        {
            _calledTemplateName = ErrorTemplateName;
            ReportAbsence("name");
            return;
        }
        _calledTemplateName = MakeQName(nameAttribute, null, "name");
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var child in Children())
        {
            if (child is XSLWithParam || (child is XSLFallback && MayContainFallback()))
            {
                // OK
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:call-template", "XTSE0010");
                }
            }
            else
            {
                CompileError("Child element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " is not allowed as a child of xsl:call-template", "XTSE0010");
            }
        }
        _calledTemplateName ??= ErrorTemplateName;
        if (!_calledTemplateName.Equals(ErrorTemplateName))
        {
            _template = FindTemplate(_calledTemplateName);
        }
    }

    /// <inheritdoc/>
    public override void PostValidate()
    {
        if (_template is not null)
        {
            CheckParams();
        }
        // The Java asserts here that the template is known; the error has been reported already
    }

    private void CheckParams()
    {
        var declaredParams = _template!.LocalParamDetails;
        foreach (var param in declaredParams)
        {
            if (param.IsRequired && !param.IsTunnel)
            {
                var ok = false;
                foreach (var withParam in Children())
                {
                    if (withParam is XSLWithParam wp && wp.VariableQName.Equals(param.Name))
                    {
                        ok = true;
                        break;
                    }
                }
                if (!ok)
                {
                    CompileError("No value supplied for required parameter " +
                                 Err.Wrap(param.Name.DisplayName, Err.Variable), "XTSE0690");
                }
            }
        }
        foreach (var childNode in Children())
        {
            if (childNode is not XSLWithParam withParam)
            {
                continue;
            }
            if (withParam.IsTunnelParam)
            {
                continue;
            }
            var ok = false;
            foreach (var param in declaredParams)
            {
                if (param.Name.Equals(withParam.VariableQName) && !param.IsTunnel)
                {
                    ok = true;
                    withParam.CheckAgainstRequiredType(param.RequiredType);
                    break;
                }
            }
            if (!ok && !XPath10ModeIsEnabled())
            {
                CompileError("Parameter " + withParam.VariableQName.DisplayName +
                             " is not declared in the called template", "XTSE0680");
            }
        }
    }

    private NamedTemplate? FindTemplate(StructuredQName templateName)
    {
        var template = PrincipalStylesheetModule.GetNamedTemplate(templateName);
        if (template is null)
        {
            if (templateName.HasUri(NamespaceUri.Xslt) && templateName.LocalPart == "original")
            {
                return (NamedTemplate?)GetXslOriginal(StandardNames.XslTemplate);
            }
            CompileError("Cannot find a template named " + _calledTemplateName, "XTSE0650");
        }
        return template;
    }

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        _useTailRecursion = true;
        return true;
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_template is null)
        {
            return null; // error already reported
        }
        var call = new CallTemplate(_template, _calledTemplateName!, _useTailRecursion, IsWithinDeclaredStreamableConstruct());
        call.SetLocation(AllocateLocation());
        call.SetActualParameters(
            GetWithParamInstructions(call, compilation, decl, false),
            GetWithParamInstructions(call, compilation, decl, true));
        return call;
    }
}
