// Ported from net/sf/saxon/style/XSLSortOrMergeKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>The common part of <c>xsl:sort</c> and <c>xsl:merge-key</c> (which isn't ported yet).</summary>
public abstract class XSLSortOrMergeKey : StyleElement
{
    /// <summary>The compiled sort key.</summary>
    protected SortKeyDefinition? SortKeyDef { get; set; }

    /// <summary>The <c>select</c> attribute, or the compiled content.</summary>
    protected Expression? SelectExpression { get; set; }

    /// <summary>The <c>order</c> attribute.</summary>
    protected Expression? Order { get; set; }

    /// <summary>The <c>data-type</c> attribute.</summary>
    protected Expression? DataType { get; set; }

    /// <summary>The <c>case-order</c> attribute.</summary>
    protected Expression? CaseOrder { get; set; }

    /// <summary>The <c>lang</c> attribute.</summary>
    protected Expression? Lang { get; set; }

    /// <summary>The <c>collation</c> attribute.</summary>
    protected Expression? CollationName { get; set; }

    /// <summary>The <c>stable</c> attribute.</summary>
    protected Expression? StableExpression { get; set; }

    /// <summary>Whether the default collation is used (no collation, case-order or lang attribute).</summary>
    protected bool UseDefaultCollation { get; set; } = true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <summary>The error code for an element with both a <c>select</c> attribute and content.</summary>
    protected virtual string ErrorCode => "XTSE1015";

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (SelectExpression is not null && HasChildNodes)
        {
            CompileError("An " + DisplayName + " element with a select attribute must be empty", ErrorCode);
        }
        if (SelectExpression is null && !HasChildNodes)
        {
            SelectExpression = new ContextItemExpression();
            SelectExpression.SetRetainedStaticContext(StaticContext.MakeRetainedStaticContext());
        }
        if (UseDefaultCollation)
        {
            CollationName = new StringLiteral(DefaultCollationName);
        }
        IStringCollator? stringCollator = null;
        if (CollationName is StringLiteral sl)
        {
            var collationString = sl.Stringify();
            try
            {
                var collationUri = new JavaUri(collationString);
                if (!collationUri.IsAbsolute)
                {
                    var @base = new JavaUri(BaseUri ?? "");
                    collationUri = @base.Resolve(collationUri);
                    collationString = collationUri.ToString();
                }
            }
            catch (FormatException)
            {
                CompileError("Collation name '" + collationString + "' is not a valid URI");
                collationString = NamespaceConstant.CodepointCollationUri;
            }
            try
            {
                stringCollator = FindCollation(collationString, BaseUri);
            }
            catch (XPathException err)
            {
                CompileError("Failed to load collation " + collationString + ": " + err.Message, "XTDE1035");
                stringCollator = CodepointCollator.Instance; // for recovery paths
            }
            if (stringCollator is null)
            {
                CompileError("Collation " + collationString + " has not been defined", "XTDE1035");
                stringCollator = CodepointCollator.Instance; // for recovery paths
            }
        }
        SelectExpression = TypeCheck("select", SelectExpression);
        Order = TypeCheck("order", Order);
        CaseOrder = TypeCheck("case-order", CaseOrder);
        Lang = TypeCheck("lang", Lang);
        DataType = TypeCheck("data-type", DataType);
        CollationName = TypeCheck("collation", CollationName);
        if (SelectExpression is not null)
        {
            try
            {
                var localPart = LocalPart;
                SelectExpression = Configuration.GetTypeChecker(false).StaticTypeCheck(SelectExpression,
                    SequenceType.AtomicSequence,
                    () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:" + localPart + "/select", 0),
                    MakeExpressionVisitor());
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
        var skd = new SortKeyDefinition(Compilation.CompilerInfo.XsltVersion)
        {
            Order = Order!,
            CaseOrder = CaseOrder!,
            Language = Lang!,
        };
        if (SelectExpression is not null)
        {
            skd.SetSortKey(SelectExpression, true);
        }
        skd.DataTypeExpression = DataType;
        skd.CollationNameExpression = CollationName;
        skd.Collation = stringCollator;
        skd.BaseUri = BaseUri;
        skd.Stable = StableExpression;
        skd.IsBackwardsCompatible = XPath10ModeIsEnabled();
        SortKeyDef = skd;
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? orderAtt = null;
        string? dataTypeAtt = null;
        string? caseOrderAtt = null;
        string? langAtt = null;
        string? collationAtt = null;
        string? stableAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "select":
                    SelectExpression = MakeExpression(value, att);
                    break;
                case "order":
                    orderAtt = Whitespace.Trim(value);
                    Order = MakeAttributeValueTemplate(orderAtt, att);
                    break;
                case "data-type":
                    dataTypeAtt = Whitespace.Trim(value);
                    DataType = MakeAttributeValueTemplate(dataTypeAtt, att);
                    break;
                case "case-order":
                    caseOrderAtt = Whitespace.Trim(value);
                    CaseOrder = MakeAttributeValueTemplate(caseOrderAtt, att);
                    break;
                case "lang":
                    langAtt = Whitespace.Trim(value);
                    Lang = MakeAttributeValueTemplate(langAtt, att);
                    break;
                case "collation":
                    collationAtt = Whitespace.Trim(value);
                    CollationName = MakeAttributeValueTemplate(collationAtt, att);
                    break;
                case "stable":
                    stableAtt = Whitespace.Trim(value);
                    StableExpression = MakeAttributeValueTemplate(stableAtt, att);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (orderAtt is null)
        {
            Order = new StringLiteral("ascending");
        }
        else
        {
            CheckAttributeValue("order", orderAtt, true, ["ascending", "descending"]);
        }
        if (dataTypeAtt is null)
        {
            DataType = null;
        }
        if (caseOrderAtt is null)
        {
            CaseOrder = new StringLiteral("#default");
        }
        else
        {
            CheckAttributeValue("case-order", caseOrderAtt, true, ["lower-first", "upper-first"]);
            UseDefaultCollation = false;
        }
        if (string.IsNullOrEmpty(langAtt))
        {
            Lang = new StringLiteral(Saxon.Value.StringValue.EmptyString);
        }
        else
        {
            UseDefaultCollation = false;
            if (Lang is StringLiteral langLit)
            {
                var s = langLit.UnicodeString;
                if (!s.IsEmpty && StringConverter.StringToLanguage.Instance.Validate(s) is not null)
                {
                    CompileError("The lang attribute must be a valid language code", "XTDE0030");
                    Lang = new StringLiteral(Saxon.Value.StringValue.EmptyString);
                }
            }
        }
        if (stableAtt is null)
        {
            StableExpression = null;
        }
        else
        {
            CheckAttributeValue("stable", stableAtt, true, [.. YesNo]);
        }
        if (collationAtt is not null)
        {
            UseDefaultCollation = false;
        }
    }

    /// <summary>Compiles the sort key (the result is null: the sort key goes into <see cref="SortKeyDefinition"/>).</summary>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (SelectExpression is null)
        {
            var b = CompileSequenceConstructor(compilation, decl, true);
            try
            {
                var atomizedSortKey = Atomizer.MakeAtomizer(b, null);
                atomizedSortKey = atomizedSortKey.Simplify();
                ExpressionTool.CopyLocationInfo(b, atomizedSortKey);
                SortKeyDef!.SetSortKey(atomizedSortKey, true);
                SelectExpression = atomizedSortKey;
            }
            catch (XPathException e)
            {
                CompileError(e);
            }
        }
        SortKeyDef = (SortKeyDefinition)SortKeyDef!.Simplify();
        return null;
    }

    /// <summary>The compiled sort key.</summary>
    public SortKeyDefinition SortKeyDefinition => SortKeyDef!;

    /// <summary>The <c>stable</c> attribute.</summary>
    internal Expression? Stable => StableExpression;
}
