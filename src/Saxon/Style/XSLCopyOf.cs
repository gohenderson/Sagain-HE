// Ported from net/sf/saxon/style/XSLCopyOf.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>An <c>xsl:copy-of</c> instruction.</summary>
/// <remarks>
/// Accumulators aren't ported, so <c>copy-accumulators</c> is read and checked but has no
/// effect.
/// </remarks>
public sealed class XSLCopyOf : StyleElement
{
    private Expression? _select;
    private bool _copyNamespaces;
    private bool _copyAccumulators;
    private int _validation = Validation.Preserve;
    private ISchemaType? _schemaType;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? selectAtt = null;
        string? copyNamespacesAtt = null;
        string? copyAccumulatorsAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (f == "select")
            {
                selectAtt = value;
                _select = MakeExpression(selectAtt, att);
            }
            else if (f == "copy-namespaces")
            {
                copyNamespacesAtt = Whitespace.Trim(value);
            }
            else if (f == "copy-accumulators")
            {
                copyAccumulatorsAtt = Whitespace.Trim(value);
            }
            else if (f == "validation")
            {
                validationAtt = Whitespace.Trim(value);
            }
            else if (f == "type")
            {
                typeAtt = Whitespace.Trim(value);
            }
            else if (attName.LocalPart == "read-once" && attName.HasUri(NamespaceUri.Saxon))
            {
                CompileError("The saxon:read-once attribute is no longer available - use xsl:stream");
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (selectAtt is null)
        {
            ReportAbsence("select");
        }
        if (copyAccumulatorsAtt is null)
        {
            _copyAccumulators = false;
        }
        else
        {
            _copyAccumulators = ProcessBooleanAttribute("copy-accumulators", copyAccumulatorsAtt);
            if (_copyAccumulators && IsConstructingComplexContent())
            {
                IssueWarning("Copying accumulators is pointless when the copied element "
                             + "is immediately attached to a new parent, since that action "
                             + "will lose the accumulator values", SaxonErrorCode.SXWN9017);
                _copyAccumulators = false;
            }
        }
        _copyNamespaces = copyNamespacesAtt is null || ProcessBooleanAttribute("copy-namespaces", copyNamespacesAtt);
        _validation = validationAtt is not null ? ValidateValidationAttribute(validationAtt) : GetDefaultValidation();
        if (typeAtt is not null)
        {
            _schemaType = GetSchemaType(typeAtt);
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _validation = Validation.ByType;
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckEmpty();
        _select = TypeCheck("select", _select);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new CopyOf(_select!, _copyNamespaces, _validation, _schemaType, false);
        inst.SetLocation(SaveLocation());
        _ = _copyAccumulators; // accumulators aren't ported
        return inst;
    }
}
