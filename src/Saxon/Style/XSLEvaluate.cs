// Ported from net/sf/saxon/style/XSLEvaluate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:evaluate</c> instruction.</summary>
internal sealed class XSLEvaluate : StyleElement
{
    private Expression? _xpath;
    private SequenceType _requiredType = SequenceType.AnySequence;
    private Expression? _namespaceContext;
    private Expression? _contextItem;
    private Expression? _baseUri;
    private Expression? _schemaAware;
    private Expression? _withParams;
    private Expression? _options;
    private bool _hasFallbackChildren;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLLocalParam;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => false;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? xpathAtt = null;
        string? asAtt = null;
        string? contextItemAtt = null;
        string? schemaAwareAtt = null;
        string? withParamsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            switch (f)
            {
                case "xpath":
                    xpathAtt = att.Value;
                    _xpath = MakeExpression(xpathAtt, att);
                    break;
                case "as":
                    asAtt = att.Value;
                    break;
                case "context-item":
                    contextItemAtt = att.Value;
                    _contextItem = MakeExpression(contextItemAtt, att);
                    break;
                case "base-uri":
                    _baseUri = MakeAttributeValueTemplate(att.Value, att);
                    break;
                case "namespace-context":
                    _namespaceContext = MakeExpression(att.Value, att);
                    break;
                case "schema-aware":
                    schemaAwareAtt = Whitespace.Trim(att.Value);
                    _schemaAware = MakeAttributeValueTemplate(schemaAwareAtt!, att);
                    break;
                case "with-params":
                    withParamsAtt = att.Value;
                    _withParams = MakeExpression(withParamsAtt, att);
                    break;
                default:
                    if (attName.LocalPart == "options" && attName.NamespaceUri == NamespaceUri.Saxon)
                    {
                        if (IsExtensionAttributeAllowed(attName.DisplayName))
                        {
                            _options = MakeExpression(att.Value, att);
                        }
                    }
                    else
                    {
                        CheckUnknownAttribute(attName);
                    }
                    break;
            }
        }
        if (xpathAtt is null)
        {
            ReportAbsence("xpath");
        }
        if (asAtt is not null)
        {
            try
            {
                _requiredType = MakeSequenceType(asAtt);
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "as");
            }
        }
        if (contextItemAtt is null)
        {
            _contextItem = Literal.MakeEmptySequence();
        }
        if (schemaAwareAtt is null)
        {
            _schemaAware = new StringLiteral("no");
        }
        else if (_schemaAware is StringLiteral)
        {
            CheckAttributeValue("schema-aware", schemaAwareAtt, true, [.. YesNo]);
        }
        if (withParamsAtt is null)
        {
            _withParams = MakeExpression("map{}", null);
        }
        _options ??= MakeExpression("map{}", null);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        ContainingPackage?.SetRetainUnusedFunctions();
        _xpath ??= new StringLiteral("''");
        _xpath = TypeCheck("xpath", _xpath);
        _baseUri = TypeCheck("base-uri", _baseUri);
        _contextItem = TypeCheck("context-item", _contextItem);
        _namespaceContext = TypeCheck("namespace-context", _namespaceContext);
        _schemaAware = TypeCheck("schema-aware", _schemaAware);
        _withParams = TypeCheck("with-params", _withParams);
        _options = TypeCheck("options", _options);
        foreach (var child in Children())
        {
            if (child is XSLWithParam)
            {
                // OK
            }
            else if (child is XSLFallback)
            {
                _hasFallbackChildren = true;
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                // with xml:space=preserve, white space nodes may still be there
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:evaluate", "XTSE0010");
                }
            }
            else
            {
                CompileError("Child element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " is not allowed as a child of xsl:evaluate", "XTSE0010");
            }
        }
        try
        {
            var visitor = MakeExpressionVisitor();
            var tc = Configuration.GetTypeChecker(false);
            static RoleDiagnostic XpathRole() => new(RoleDiagnostic.Instruction, "xsl:evaluate/xpath", 0);
            _xpath = tc.StaticTypeCheck(_xpath!, SequenceType.SingleString, XpathRole, visitor);
            static RoleDiagnostic ContextItemRole() => new(RoleDiagnostic.Instruction, "xsl:evaluate/context-item", 0, "XTTE3210");
            _contextItem = tc.StaticTypeCheck(_contextItem!, SequenceType.OptionalItem, ContextItemRole, visitor);
            if (_namespaceContext is not null)
            {
                static RoleDiagnostic NamespaceContextRole() =>
                    new(RoleDiagnostic.Instruction, "xsl:evaluate/namespace-context", 0, "XTTE3170");
                _namespaceContext = tc.StaticTypeCheck(_namespaceContext, SequenceType.SingleNode, NamespaceContextRole, visitor);
            }
            static RoleDiagnostic WithParamsRole() => new(RoleDiagnostic.Instruction, "xsl:evaluate/with-params", 0, "XTTE3170");
            _withParams = tc.StaticTypeCheck(_withParams!, SequenceType.MakeSequenceType(MapType.AnyMapType, StaticProperty.ExactlyOne),
                                             WithParamsRole, visitor);
            static RoleDiagnostic OptionsRole() => new(RoleDiagnostic.Instruction, "xsl:evaluate/saxon:options", 0);
            _options = tc.StaticTypeCheck(_options!, SequenceType.MakeSequenceType(MapType.AnyMapType, StaticProperty.ExactlyOne),
                                          OptionsRole, visitor);
        }
        catch (XPathException err)
        {
            CompileError(err);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (Configuration.DisableXslEvaluate || compilation.CompilerInfo.IsXslEvaluateDisabled)
        {
            ValidationError = new XmlProcessingIncident("xsl:evaluate is not available in this configuration", "XTDE3175");
            return FallbackProcessing(compilation, decl, this);
        }
        var evaluateExpr = MakeEvaluateInstruction(decl);
        if (evaluateExpr is ErrorExpression)
        {
            return evaluateExpr;
        }
        if (_hasFallbackChildren)
        {
            var sysProp = SystemFunction.MakeCall("system-property", MakeRetainedStaticContext(),
                new StringLiteral("Q{" + NamespaceConstant.Xslt + "}supports-dynamic-evaluation"));
            var conditions = new Expression[]
            {
                new ValueComparison(sysProp, OperatorSymbol.FEQ, new StringLiteral("no")),
                Literal.MakeLiteral(BooleanValue.True),
            };
            var fallbackExpressions = new List<Expression>();
            foreach (var child in Children())
            {
                if (child is XSLFallback fb)
                {
                    fallbackExpressions.Add(fb.CompileSequenceConstructor(compilation, decl, false));
                }
            }
            var actions = new Expression[] { new Block([.. fallbackExpressions]), evaluateExpr };
            return new Choose(conditions, actions);
        }
        return evaluateExpr;
    }

    /// <summary>Makes the <see cref="EvaluateInstr"/> for this element.</summary>
    /// <param name="decl">The declaration it is in.</param>
    public Expression MakeEvaluateInstruction(ComponentDeclaration decl)
    {
        var inst = new EvaluateInstr(_xpath, _requiredType, _contextItem, _baseUri, _namespaceContext, _schemaAware);
        inst.SetRetainedStaticContext(MakeRetainedStaticContext());
        inst.ActualParams = GetWithParamInstructions(inst, Compilation, decl, false);
        inst.DynamicParams = _withParams;
        inst.DefaultXPathNamespace = DefaultXPathNamespace;
        inst.SetOptionsExpression(_options!);
        return inst;
    }
}
