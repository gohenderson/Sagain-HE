// Ported from net/sf/saxon/style/XSLCopy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:copy</c> instruction.</summary>
internal class XSLCopy : StyleElement
{
    private string? _use;
    private StructuredQName[]? _attributeSets;
    private bool _copyNamespaces = true;
    private bool _inheritNamespaces = true;
    private int _validationAction = Validation.Preserve;
    private ISchemaType? _schemaType;
    private Expression? _select;
    private bool _selectSpecified;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? copyNamespacesAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        string? inheritAtt = null;
        AttributeInfo? selectAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "use-attribute-sets":
                    _use = value;
                    break;
                case "copy-namespaces":
                    copyNamespacesAtt = Whitespace.Trim(value);
                    break;
                case "select":
                    selectAtt = att;
                    break;
                case "type":
                    typeAtt = Whitespace.Trim(value);
                    break;
                case "validation":
                    validationAtt = Whitespace.Trim(value);
                    break;
                case "inherit-namespaces":
                    inheritAtt = Whitespace.Trim(value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (copyNamespacesAtt is not null)
        {
            _copyNamespaces = ProcessBooleanAttribute("copy-namespaces", copyNamespacesAtt);
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The type and validation attributes must not both be specified", "XTSE1505");
        }
        _validationAction = validationAtt is not null ? ValidateValidationAttribute(validationAtt) : GetDefaultValidation();
        if (typeAtt is not null)
        {
            _schemaType = GetSchemaType(typeAtt);
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _validationAction = Validation.ByType;
        }
        if (inheritAtt is not null)
        {
            _inheritNamespaces = ProcessBooleanAttribute("inherit-namespaces", inheritAtt);
        }
        if (selectAtt is not null)
        {
            _select = MakeExpression(selectAtt.Value, selectAtt);
            _selectSpecified = true;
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
        if (_select is null)
        {
            _select = new ContextItemExpression();
            _select.SetLocation(AllocateLocation());
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        _select = TypeCheck("select", _select);
        try
        {
            _select = Configuration.GetTypeChecker(false).StaticTypeCheck(_select!, SequenceType.OptionalItem,
                () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:copy/select", 0, "XTTE3180"),
                MakeExpressionVisitor());
        }
        catch (XPathException err)
        {
            CompileError(err);
        }
        var content = CompileSequenceConstructor(compilation, decl, true);
        if (_attributeSets is not null)
        {
            var use = UseAttributeSet.MakeUseAttributeSets(_attributeSets, this);
            // The use-attribute-sets is ignored unless the context item is an element node. So we
            // wrap the UseAttributeSet instructions in a conditional to perform a run-time test
            Expression condition = new InstanceOfExpression(
                new ContextItemExpression(),
                SequenceType.MakeSequenceType(NodeKindType.Element, StaticProperty.ExactlyOne));
            var choice = Choose.MakeConditional(condition, use);
            if (content is null)
            {
                content = choice;
            }
            else
            {
                content = Block.MakeBlock(choice, content)!;
                content.SetLocation(AllocateLocation());
            }
        }
        content ??= Literal.MakeEmptySequence();
        var inst = new CopyInstr(_copyNamespaces, _inheritNamespaces, _schemaType, _validationAction);
        inst.SetLocation(SaveLocation());
        inst.ContentExpression = content;
        return _selectSpecified ? new ForEach(_select!, inst) { IsXsltInstruction = true } : inst;
    }
}
