// Ported from net/sf/saxon/style/XSLSourceDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Accum;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:source-document</c> instruction.</summary>
/// <remarks>
/// Streaming isn't ported: <c>streamable="yes"</c> reads the whole document, as Saxon-HE does.
/// Of the Saxon parsing attributes, <c>saxon:strip-space</c> and
/// <c>saxon:line-numbering</c> are kept; the others, when they ask for something other than
/// the default, are reported as not ported (SXNP0001).
/// </remarks>
internal sealed class XSLSourceDocument : StyleElement
{
    private Expression? _href;
    private ISet<Accumulator> _accumulators = new HashSet<Accumulator>();
    private ISpaceStrippingRule? _spaceStrippingRule;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? hrefAtt = null;
        string? validationAtt = null;
        string? typeAtt = null;
        string? useAccumulatorsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.StructuredQName.ClarkName;
            var value = att.Value;
            switch (f)
            {
                case "href":
                    hrefAtt = value;
                    _href = MakeAttributeValueTemplate(hrefAtt, att);
                    break;
                case "validation":
                    validationAtt = Whitespace.Trim(value);
                    break;
                case "type":
                    typeAtt = Whitespace.Trim(value);
                    break;
                case "use-accumulators":
                    useAccumulatorsAtt = Whitespace.Trim(value);
                    break;
                case "streamable":
                    _ = ProcessStreamableAtt(value);
                    break;
                default:
                    if (attName.NamespaceUri == NamespaceUri.Saxon)
                    {
                        IsExtensionAttributeAllowed(attName.DisplayName);
                        ProcessSaxonAttribute(attName, f, value);
                    }
                    else
                    {
                        CheckUnknownAttribute(attName);
                    }
                    break;
            }
        }
        if (hrefAtt is null)
        {
            ReportAbsence("href");
        }
        if (validationAtt is not null)
        {
            _ = ValidateValidationAttribute(validationAtt);
        }
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _ = GetSchemaType(typeAtt);
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
        useAccumulatorsAtt ??= "";
        var registry = PrincipalStylesheetModule!.StylesheetPackage.AccumulatorRegistry!;
        _accumulators = registry.GetUsedAccumulators(useAccumulatorsAtt, this);
    }

    // The Java's parse options in the Saxon namespace.
    private void ProcessSaxonAttribute(INodeName attName, string f, string value)
    {
        switch (attName.LocalPart)
        {
            case "dtd-validation":
            case "xinclude":
                if (ProcessBooleanAttribute(f, value))
                {
                    NotPorted(attName);
                }
                break;
            case "expand-attribute-defaults":
                if (!ProcessBooleanAttribute(f, value))
                {
                    NotPorted(attName);
                }
                break;
            case "line-numbering":
                // The port's trees keep line numbers whenever the parser gives them.
                _ = ProcessBooleanAttribute(f, value);
                break;
            case "validation-params":
                break;
            case "strip-space":
                switch (Whitespace.NormalizeWhitespace(StringView.Of(value)).ToString())
                {
                    case "#all":
                        _spaceStrippingRule = AllElementsSpaceStrippingRule.Instance;
                        break;
                    case "#none":
                        _spaceStrippingRule = NoElementsSpaceStrippingRule.Instance;
                        break;
                    case "#ignorable":
                        _spaceStrippingRule = IgnorableSpaceStrippingRule.Instance;
                        break;
                    case "#default":
                        _spaceStrippingRule = null;
                        break;
                    default:
                        InvalidAttribute("saxon:strip-space", "#all|#none|#ignorable|#default");
                        break;
                }
                break;
            default:
                CheckUnknownAttribute(attName);
                break;
        }
    }

    private void NotPorted(INodeName attName) =>
        CompileError(attName.DisplayName + " is not supported yet by Sagain-HE", StyleNodeFactory.NotPortedErrorCode);

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _href = TypeCheck("select", _href);
        if (!HasChildNodes)
        {
            IssueWarning("An empty xsl:source-document instruction has no effect", SaxonErrorCode.SXWN9009);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var config = Configuration;
        var action = CompileSequenceConstructor(compilation, decl, false);
        if (action is null || Literal.IsEmptySequence(action))
        {
            return Literal.MakeEmptySequence();
        }
        try
        {
            var visitor = MakeExpressionVisitor();
            action = action.Simplify();
            action = action.TypeCheck(visitor, config.MakeContextItemStaticInfo(NodeKindType.Document));
            var si = new SourceDocument(_href!, action, _spaceStrippingRule, _accumulators);
            si.SetLocation(SaveLocation());
            si.SetRetainedStaticContext(MakeRetainedStaticContext());
            return si;
        }
        catch (XPathException err)
        {
            CompileError(err);
            return null;
        }
    }
}
