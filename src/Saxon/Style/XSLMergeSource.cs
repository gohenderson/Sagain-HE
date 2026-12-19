// Ported from net/sf/saxon/style/XSLMergeSource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Accum;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:merge-source</c> element, in an <c>xsl:merge</c>.</summary>
internal class XSLMergeSource : StyleElement
{
    private bool _streamable;
    private ISet<Accumulator> _accumulators = new HashSet<Accumulator>();
    private int _mergeKeyCount;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => false;

    /// <summary>The <c>for-each-item</c> expression, or null.</summary>
    public Expression? ForEachItem { get; private set; }

    /// <summary>The <c>for-each-source</c> expression, or null.</summary>
    public Expression? ForEachSource { get; private set; }

    /// <summary>The <c>select</c> expression.</summary>
    public Expression? Select { get; private set; }

    /// <summary>Whether the items are sorted before they are merged (<c>sort-before-merge</c>).</summary>
    public bool IsSortBeforeMerge { get; private set; }

    /// <summary>The source's name, or a made-up one.</summary>
    public string? SourceName { get; private set; }

    /// <summary>The validation for the documents read.</summary>
    public int ValidationAction { get; private set; } = Validation.Strip;

    /// <summary>The <c>type</c> attribute's type, or null.</summary>
    public ISchemaType? SchemaTypeAttribute { get; private set; }

    /// <summary>Makes the merge source of the compiled instruction.</summary>
    /// <param name="mi">The instruction.</param>
    /// <param name="select">The <c>select</c> expression (sorted if <c>sort-before-merge</c>).</param>
    public MergeInstr.MergeSource MakeMergeSource(MergeInstr mi, Expression? select)
    {
        var ms = new MergeInstr.MergeSource(mi);
        if (ForEachItem is not null)
        {
            ms.InitForEachItem(mi, ForEachItem);
        }
        if (ForEachSource is not null)
        {
            ms.InitForEachStream(mi, ForEachSource);
        }
        if (select is not null)
        {
            Select = select;
            ms.InitRowSelect(mi, select);
        }
        ms.BaseUri = BaseUri;
        ms.SourceName = SourceName;
        ms.Validation = ValidationAction;
        ms.SchemaType = SchemaTypeAttribute;
        ms.SetStreamable(_streamable);
        ms.Accumulators = _accumulators;
        return ms;
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? selectAtt = null;
        string? forEachItemAtt = null;
        string? forEachSourceAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        string? streamableAtt = null;
        string? useAccumulatorsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            var value = att.Value;
            switch (f)
            {
                case "for-each-item":
                    forEachItemAtt = value;
                    ForEachItem = MakeExpression(forEachItemAtt, att);
                    break;
                case "for-each-source":
                    forEachSourceAtt = value;
                    ForEachSource = MakeExpression(forEachSourceAtt, att);
                    break;
                case "select":
                    selectAtt = value;
                    Select = MakeExpression(selectAtt, att);
                    break;
                case "sort-before-merge":
                    IsSortBeforeMerge = ProcessBooleanAttribute("sort-before-merge", value);
                    break;
                case "name":
                    var nameAtt = Whitespace.Trim(value);
                    if (NameChecker.IsValidNCName(nameAtt))
                    {
                        SourceName = nameAtt;
                    }
                    else
                    {
                        CompileError("xsl:merge-source/@name (" + nameAtt + ") is not a valid NCName", "XTSE0020");
                    }
                    break;
                case "validation":
                    validationAtt = Whitespace.Trim(value);
                    break;
                case "type":
                    typeAtt = Whitespace.Trim(value);
                    break;
                case "streamable":
                    streamableAtt = value;
                    break;
                case "use-accumulators":
                    useAccumulatorsAtt = Whitespace.Trim(value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (SourceName is null)
        {
            var count = 0;
            using (var preceding = IteratePrecedingSiblingAxis(NodeKindType.Element))
            {
                while (preceding.Next() is not null)
                {
                    count++;
                }
            }
            SourceName = "merge-source " + (count + 1);
        }
        if (forEachItemAtt is not null && forEachSourceAtt is not null)
        {
            CompileError("The for-each-item and for-each-source attributes must not both be present", "XTSE3195");
        }
        if (selectAtt is null)
        {
            ReportAbsence("select");
        }
        ValidationAction = validationAtt is null ? GetDefaultValidation() : ValidateValidationAttribute(validationAtt);
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            SchemaTypeAttribute = GetSchemaType(typeAtt);
            ValidationAction = Validation.ByType;
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
        if ((typeAtt is not null || validationAtt is not null) && forEachSourceAtt is null)
        {
            CompileError("The @type and @validation attributes can be used only when @for-each-stream is specified", "XTSE0020");
        }
        if (streamableAtt is not null)
        {
            _streamable = ProcessStreamableAtt(streamableAtt);
            if (_streamable && ForEachSource is null)
            {
                CompileError("Streaming on xsl:merge-source is possible only when @for-each-source is used", "XTSE3195");
            }
        }
        else if (ForEachSource is not null)
        {
            _streamable = false;
        }
        useAccumulatorsAtt ??= "";
        var registry = PrincipalStylesheetModule!.StylesheetPackage.AccumulatorRegistry!;
        _accumulators = registry.GetUsedAccumulators(useAccumulatorsAtt, this);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        ForEachItem = TypeCheck("for-each-item", ForEachItem);
        ForEachSource = TypeCheck("for-each-source", ForEachSource);
        Select = TypeCheck("select", Select);
        foreach (var child in Children())
        {
            if (child is XSLMergeKey)
            {
                _mergeKeyCount++;
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:merge-source", "XTSE0010");
                }
            }
            else if (child is StyleElement se)
            {
                se.CompileError("No children other than xsl:merge-key are allowed within xsl:merge-source", "XTSE0010");
            }
        }
        if (_mergeKeyCount == 0)
        {
            CompileError("xsl:merge-source must have exactly at least one xsl:merge-key child element", "XTSE0010");
        }
    }
}
