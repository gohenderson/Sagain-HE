// Ported from net/sf/saxon/style/XSLElement.java (Saxon-HE 13.1).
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

/// <summary>An <c>xsl:element</c> instruction.</summary>
internal class XSLElement : StyleElement
{
    private Expression? _elementName;
    private Expression? _namespace;
    private string? _use;
    private StructuredQName[]? _attributeSets;
    private int _validation;
    private ISchemaType? _schemaType;
    private bool _inheritNamespaces = true;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAtt = null;
        string? namespaceAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        string? inheritAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "name":
                    nameAtt = Whitespace.Trim(value);
                    _elementName = MakeAttributeValueTemplate(nameAtt, att);
                    break;
                case "namespace":
                    namespaceAtt = value;
                    _namespace = MakeAttributeValueTemplate(namespaceAtt, att);
                    break;
                case "validation":
                    validationAtt = Whitespace.Trim(value);
                    break;
                case "type":
                    typeAtt = Whitespace.Trim(value);
                    break;
                case "inherit-namespaces":
                    inheritAtt = Whitespace.Trim(value);
                    break;
                case "use-attribute-sets":
                    _use = value;
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (nameAtt is null)
        {
            ReportAbsence("name");
        }
        else if (_elementName is StringLiteral nameLit && !NameChecker.IsQName(nameLit.StringValue.CodePoints()))
        {
            CompileError("Element name " + Err.Wrap(nameLit.Stringify()) + " is not a valid QName", "XTDE0820");
            _elementName = new StringLiteral("saxon-error-element");
        }
        if (namespaceAtt is not null && _namespace is StringLiteral nsLit &&
            !StandardUriChecker.Instance.IsValidUri(nsLit.Stringify()))
        {
            CompileError("The value of the namespace attribute must be a valid URI", "XTDE0835");
        }
        _validation = validationAtt is not null ? ValidateValidationAttribute(validationAtt) : GetDefaultValidation();
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _schemaType = GetSchemaType(typeAtt);
            _validation = Validation.ByType;
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
        if (inheritAtt is not null)
        {
            _inheritNamespaces = ProcessBooleanAttribute("inherit-namespaces", inheritAtt);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (_use is not null)
        {
            // get the names of referenced attribute sets
            _attributeSets = GetUsedAttributeSets(_use);
        }
        _elementName = TypeCheck("name", _elementName);
        _namespace = TypeCheck("namespace", _namespace);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_elementName is StringLiteral nameLit)
        {
            var qName = nameLit.Stringify();
            string[] parts;
            try
            {
                parts = NameChecker.GetQNameParts(qName);
            }
            catch (QNameException)
            {
                CompileErrorInAttribute("Invalid element name: " + qName, "XTDE0820", "name");
                return null;
            }
            NamespaceUri? nsuri = null;
            if (_namespace is StringLiteral nsLit)
            {
                nsuri = NamespaceUri.Of(nsLit.Stringify());
                if (nsuri.IsEmpty)
                {
                    parts[0] = "";
                }
            }
            else if (_namespace is null)
            {
                nsuri = GetUriForPrefix(parts[0], true);
                if (nsuri is null)
                {
                    UndeclaredNamespaceError(parts[0], "XTDE0830", "name");
                }
            }
            if (nsuri is not null)
            {
                var qn = new FingerprintedQName(parts[0], nsuri, parts[1]);
                qn.ObtainFingerprint(NamePool);
                var fixedElement = new FixedElement(qn, NamespaceMap.Empty, _inheritNamespaces, true, _schemaType, _validation);
                fixedElement.SetLocation(AllocateLocation());
                return CompileContentExpression(compilation, decl, fixedElement);
            }
        }
        var inst = new ComputedElement(_elementName!, _namespace, _schemaType, _validation, _inheritNamespaces, false);
        inst.SetLocation(AllocateLocation());
        return CompileContentExpression(compilation, decl, inst);
    }

    private ElementCreator CompileContentExpression(Compilation exec, ComponentDeclaration decl, ElementCreator inst)
    {
        var content = CompileSequenceConstructor(exec, decl, true);
        if (_attributeSets is not null)
        {
            var use = UseAttributeSet.MakeUseAttributeSets(_attributeSets, this);
            if (content is null)
            {
                content = use;
            }
            else
            {
                content = Block.MakeBlock(use, content)!;
                content.SetLocation(AllocateLocation());
            }
        }
        content ??= Literal.MakeEmptySequence();
        inst.ContentExpression = content;
        return inst;
    }
}
