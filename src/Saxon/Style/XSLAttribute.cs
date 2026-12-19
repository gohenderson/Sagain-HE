// Ported from net/sf/saxon/style/XSLAttribute.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:attribute</c> instruction.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711", Justification = "The name of the XSLT element, as in the Java")]
internal sealed class XSLAttribute : XSLLeafNodeConstructor
{
    private Expression? _attributeName;
    private Expression? _separator;
    private Expression? _namespace;
    private int _validationAction = Validation.Preserve;
    private ISimpleType? _schemaType;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAtt = null;
        string? namespaceAtt = null;
        string? selectAtt = null;
        string? separatorAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "name":
                    nameAtt = Whitespace.Trim(value);
                    _attributeName = MakeAttributeValueTemplate(nameAtt, att);
                    break;
                case "namespace":
                    namespaceAtt = Whitespace.Trim(value);
                    _namespace = MakeAttributeValueTemplate(namespaceAtt, att);
                    break;
                case "select":
                    selectAtt = value;
                    SelectExpression = MakeExpression(selectAtt, att);
                    break;
                case "separator":
                    separatorAtt = value;
                    _separator = MakeAttributeValueTemplate(separatorAtt, att);
                    break;
                case "validation":
                    validationAtt = Whitespace.Trim(value);
                    break;
                case "type":
                    typeAtt = Whitespace.Trim(value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (nameAtt is null)
        {
            ReportAbsence("name");
            return;
        }
        if (_attributeName is StringLiteral nameLit)
        {
            if (!NameChecker.IsQName(nameLit.StringValue.CodePoints()))
            {
                InvalidAttributeName("Attribute name " + Err.Wrap(nameAtt) + " is not a valid QName");
            }
            if (nameAtt == "xmlns" && _namespace is null)
            {
                InvalidAttributeName("Invalid attribute name: xmlns");
            }
            if (nameAtt.StartsWith("xmlns:", StringComparison.Ordinal))
            {
                if (namespaceAtt is null)
                {
                    InvalidAttributeName("Invalid attribute name: " + Err.Wrap(nameAtt));
                }
                else
                {
                    nameAtt = nameAtt.Substring(6);
                    _attributeName = new StringLiteral(nameAtt);
                }
            }
        }
        if (namespaceAtt is not null && _namespace is StringLiteral nsLit &&
            !StandardUriChecker.Instance.IsValidUri(nsLit.Stringify()))
        {
            CompileError("The value of the namespace attribute must be a valid URI", "XTDE0865");
        }
        if (separatorAtt is null)
        {
            _separator = selectAtt is null
                ? new StringLiteral(Sagain.Value.StringValue.EmptyString)
                : new StringLiteral(Sagain.Value.StringValue.SingleSpace);
        }
        _validationAction = validationAtt is not null ? ValidateValidationAttribute(validationAtt) : GetDefaultValidation();
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            else
            {
                var type = GetSchemaType(typeAtt);
                if (type is null)
                {
                    CompileError("Unknown attribute type " + typeAtt, "XTSE1520");
                }
                else if (type.IsSimpleType)
                {
                    _schemaType = (ISimpleType)type;
                }
                else
                {
                    CompileError("Type annotation for attributes must be a simple type", "XTSE1530");
                }
                _validationAction = Validation.ByType;
            }
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The validation and type attributes are mutually exclusive", "XTSE1505");
            _validationAction = GetDefaultValidation();
            _schemaType = null;
        }
    }

    private void InvalidAttributeName(string message)
    {
        CompileErrorInAttribute(message, "XTDE0850", "name");
        _attributeName = new StringLiteral("saxon-error-attribute");
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (_schemaType is { IsNamespaceSensitive: true })
        {
            CompileErrorInAttribute("Validation at attribute level must not specify a " +
                                    "namespace-sensitive type (xs:QName or xs:NOTATION)", "XTTE1545", "type");
        }
        _attributeName = TypeCheck("name", _attributeName);
        _namespace = TypeCheck("namespace", _namespace);
        SelectExpression = TypeCheck("select", SelectExpression);
        _separator = TypeCheck("separator", _separator);
        base.Validate(decl);
    }

    /// <inheritdoc/>
    protected override string ErrorCodeForSelectPlusContent => "XTSE0840";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_attributeName is StringLiteral nameLit)
        {
            var qName = Whitespace.Trim(nameLit.Stringify());
            string[] parts;
            try
            {
                parts = NameChecker.GetQNameParts(qName);
            }
            catch (QNameException)
            {
                return null;
            }
            if (_namespace is null)
            {
                var nsuri = NamespaceUri.Null;
                if (parts[0].Length != 0)
                {
                    var uri = GetUriForPrefix(parts[0], false);
                    if (uri is null)
                    {
                        UndeclaredNamespaceError(parts[0], "XTDE0860", "name");
                        return null;
                    }
                    nsuri = uri;
                }
                var attributeName = new FingerprintedQName(parts[0], nsuri, parts[1]);
                attributeName.ObtainFingerprint(NamePool);
                var instruction = new FixedAttribute(attributeName, _validationAction, _schemaType);
                instruction.SetInstruction(true);
                instruction.SetLocation(SaveLocation());
                CompileContent(compilation, decl, instruction, _separator);
                return instruction;
            }
            if (_namespace is StringLiteral nsLit)
            {
                var nsuri = nsLit.UnicodeString;
                if (nsuri.IsEmpty)
                {
                    parts[0] = "";
                }
                else if (parts[0].Length == 0)
                {
                    foreach (var nb in AllNamespaces!)
                    {
                        if (nb.NamespaceUri.UnicodeString.Equals(nsuri))
                        {
                            parts[0] = nb.Prefix;
                            break;
                        }
                    }
                    if (parts[0].Length == 0)
                    {
                        var p = NamePool.SuggestPrefixForUri(NamespaceUri.Of(nsLit.Stringify()));
                        if (p is not null)
                        {
                            parts[0] = p;
                        }
                    }
                    if (parts[0].Length == 0)
                    {
                        parts[0] = "ns0";
                    }
                }
                var nodeName = new FingerprintedQName(parts[0], NamespaceUri.Of(nsuri.ToString()), parts[1]);
                nodeName.ObtainFingerprint(NamePool);
                var fixedAtt = new FixedAttribute(nodeName, _validationAction, _schemaType);
                fixedAtt.SetInstruction(true);
                fixedAtt.SetLocation(SaveLocation());
                CompileContent(compilation, decl, fixedAtt, _separator);
                return fixedAtt;
            }
        }
        var inst = new ComputedAttribute(_attributeName!, _namespace, _validationAction, _schemaType, false);
        inst.SetInstruction(true);
        inst.SetLocation(SaveLocation());
        CompileContent(compilation, decl, inst, _separator);
        return inst;
    }
}
