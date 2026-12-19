// Ported from net/sf/saxon/style/XSLDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:document</c> instruction.</summary>
internal class XSLDocument : StyleElement
{
    private int _validationAction = Validation.Strip;
    private ISchemaType? _schemaType;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? validationAtt = null;
        string? typeAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "validation")
            {
                validationAtt = Whitespace.Trim(att.Value);
            }
            else if (f == "type")
            {
                typeAtt = Whitespace.Trim(att.Value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        _validationAction = validationAtt is null ? GetDefaultValidation() : ValidateValidationAttribute(validationAtt);
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _schemaType = GetSchemaType(typeAtt);
            _validationAction = Validation.ByType;
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        // Nothing to check.
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new DocumentInstr(false, null);
        inst.SetValidationAction(_validationAction, _schemaType);
        var b = CompileSequenceConstructor(compilation, decl, true) ?? Literal.MakeEmptySequence();
        inst.ContentExpression = b;
        inst.SetLocation(AllocateLocation());
        return inst;
    }
}
