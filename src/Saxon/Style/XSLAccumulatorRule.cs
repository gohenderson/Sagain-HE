// Ported from net/sf/saxon/style/XSLAccumulatorRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:accumulator-rule</c> element, in an <c>xsl:accumulator</c>.</summary>
internal class XSLAccumulatorRule : StyleElement
{
    /// <summary>The rule's match pattern.</summary>
    public MatchPattern? Match { get; set; }

    /// <summary>Whether the rule applies after the node's descendants (<c>phase="end"</c>).</summary>
    public bool IsPostDescent { get; set; }

    /// <summary>The <c>select</c> expression, or the compiled content once asked for.</summary>
    public Expression? Select { get; set; }

    /// <summary>Whether the rule captures the matched node (XSLT 4.0, streaming).</summary>
    public bool IsCapture { get; private set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? matchAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (attName.NamespaceUri.IsEmpty)
            {
                switch (f)
                {
                    case "match":
                        matchAtt = value;
                        break;
                    case "select":
                        Select = MakeExpression(value, att);
                        break;
                    case "phase":
                        var phaseAtt = Whitespace.Trim(value);
                        if ("start" == phaseAtt)
                        {
                            IsPostDescent = false;
                        }
                        else if ("end" == phaseAtt)
                        {
                            IsPostDescent = true;
                        }
                        else
                        {
                            IsPostDescent = true;
                            CompileError("phase must be 'start' or 'end'", "XTSE0020");
                        }
                        break;
                    case "capture":
                        if (RequireXslt40Attribute("capture"))
                        {
                            IsCapture = ProcessBooleanAttribute("capture", value);
                        }
                        break;
                    default:
                        CheckUnknownAttribute(attName);
                        break;
                }
            }
            else if (attName.NamespaceUri == NamespaceUri.Saxon)
            {
                if (IsExtensionAttributeAllowed(attName.DisplayName))
                {
                    if (attName.LocalPart == "capture")
                    {
                        CompileWarning("The `saxon:capture` attribute is superseded by the standard XSLT 4.0 attribute `capture`",
                                       SaxonErrorCode.SXWN9054);
                        IsCapture = ProcessBooleanAttribute("saxon:capture", value);
                    }
                }
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (matchAtt is null)
        {
            ReportAbsence("match");
            matchAtt = "non-existent-element";
        }
        Match = MakePattern(matchAtt, "match");
        if (IsCapture && !IsPostDescent)
        {
            CompileErrorInAttribute("capture='yes' is not allowed on an accumulator rule with phase='start'",
                                    "XTSE3355", "capture");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        Select = TypeCheck("select", Select);
        Match = TypeCheck("match", Match);
        if (Select is not null && HasChildNodes)
        {
            CompileError("If the xsl:accumulator-rule element has a select attribute then it must have no children");
        }
    }

    /// <summary>The expression giving the new value: the <c>select</c> attribute or the content.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    public Expression GetNewValueExpression(Compilation compilation, ComponentDeclaration decl) =>
        Select ??= CompileSequenceConstructor(compilation, decl, true);

    /// <summary>Binds <c>$value</c>, the accumulator's current value, in the rule.</summary>
    /// <param name="variableName">The variable's name.</param>
    /// <param name="attributeName">The attribute the reference is in, or null for the content.</param>
    protected internal override SourceBinding? HasImplicitBinding(StructuredQName variableName, StructuredQName? attributeName)
    {
        if (variableName.LocalPart == "value" && variableName.HasUri(NamespaceUri.Null)
            && (attributeName is null
                || (attributeName.LocalPart == "select" && attributeName.HasUri(NamespaceUri.Null))))
        {
            var sb = new SourceBinding(this);
            sb.SetVariableQName(NamespaceUri.Null.QName("value"));
            sb.SetDeclaredType(((XSLAccumulator)Parent!).ResultType!);
            sb.SetProperty(SourceBinding.BindingProperty.ImplicitlyDeclared, true);
            return sb;
        }
        return null;
    }
}
