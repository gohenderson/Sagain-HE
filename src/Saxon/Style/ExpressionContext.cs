// Ported from net/sf/saxon/style/ExpressionContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// The static context for an XPath expression in a stylesheet: the element (and attribute) it
/// appears in gives its namespaces, variables in scope, default collation and so on. (Java
/// <c>ExpressionContext</c>.)
/// </summary>
/// <remarks>The Java's <c>StaticContextOverlay</c> and type aliases (XSLT 4.0) aren't ported.</remarks>
internal class ExpressionContext : IStaticContext
{
    private ILocation? _containingLocation;
    private RetainedStaticContext? _retainedStaticContext;
    private UnprefixedElementMatchingPolicy _unprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.Unspecified;

    /// <summary>The context for an expression in an attribute (or, with a null name, in text) of an element.</summary>
    public ExpressionContext(StyleElement styleElement, StructuredQName? attributeName)
    {
        StyleElement = styleElement;
        AttributeName = attributeName;
    }

    /// <summary>The XSLT expression context a static context is, or null.</summary>
    public static ExpressionContext? GetXsltExpressionContext(IStaticContext env) => env as ExpressionContext;

    /// <summary>The stylesheet element of an XSLT static context, or null.</summary>
    public static StyleElement? GetXsltElement(IStaticContext env) => GetXsltExpressionContext(env)?.StyleElement;

    /// <inheritdoc/>
    public Configuration Configuration => StyleElement.Configuration;

    /// <summary>The package being compiled.</summary>
    public PackageData PackageData => StyleElement.PackageData;

    /// <summary>Whether the stylesheet is schema-aware.</summary>
    public bool IsSchemaAware => StyleElement.IsSchemaAware;

    /// <summary>The attribute holding the expression, or null.</summary>
    public StructuredQName? AttributeName { get; }

    /// <inheritdoc/>
    public IXPathContext MakeEarlyEvaluationContext() => new EarlyEvaluationContext(Configuration);

    /// <inheritdoc/>
    public RetainedStaticContext MakeRetainedStaticContext()
    {
        if (_retainedStaticContext is null)
        {
            if (StyleElement.ChangesRetainedStaticContext() || StyleElement.Parent is not StyleElement parent)
            {
                _retainedStaticContext = new RetainedStaticContext(this);
            }
            else
            {
                _retainedStaticContext = parent.StaticContext.MakeRetainedStaticContext();
            }
        }
        return _retainedStaticContext;
    }

    /// <inheritdoc/>
    public ILocation ContainingLocation =>
        _containingLocation ??= AttributeName is null ? StyleElement : new AttributeLocation(StyleElement, AttributeName);

    /// <inheritdoc/>
    public void IssueWarning(string message, string? errorCode, ILocation? locator) =>
        StyleElement.IssueWarning(message, errorCode ?? SaxonErrorCode.SXWN9000, locator);

    /// <inheritdoc/>
    public string? SystemId => StyleElement.SystemId;

    /// <inheritdoc/>
    public string? StaticBaseUri => StyleElement.BaseUri;

    /// <summary>The module's fixed namespaces (XSLT 4.0), else the element's in-scope namespaces.</summary>
    public INamespaceResolver NamespaceResolver =>
        (INamespaceResolver?)StyleElement.ModuleRoot.FixedNamespaces ?? StyleElement.AllNamespaces!;

    /// <inheritdoc/>
    public IItemType RequiredContextItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public SequenceType RequiredContextValueType => SequenceType.SingleItem;

    /// <inheritdoc/>
    public DecimalFormatManager DecimalFormatManager =>
        StyleElement.Compilation.PrincipalStylesheetModule!.DecimalFormatManager;

    /// <inheritdoc/>
    public OptimizerOptions OptimizerOptions => StyleElement.Compilation.CompilerInfo.OptimizerOptions;

    /// <summary>
    /// A reference to a variable: a local or global variable or parameter declared in the
    /// stylesheet, or one of the error variables within <c>xsl:catch</c>.
    /// </summary>
    /// <exception cref="XPathException">The variable isn't declared (XPST0008).</exception>
    public virtual Expression BindVariable(StructuredQName qName)
    {
        var sourceBinding = StyleElement.BindVariable(qName, AttributeName);
        if (sourceBinding is null)
        {
            if (qName.HasUri(NamespaceUri.Xslt) && qName.LocalPart == "original")
            {
                StyleElement.GetXslOriginal(StandardNames.XslVariable);
                return new GlobalVariableReference(qName);
            }
            var sn = new SymbolicName(StandardNames.XslVariable, qName);
            var comp = StyleElement.Compilation.PrincipalStylesheetModule!.GetComponent(sn);
            if (comp is not null)
            {
                if (PackageData.HostLanguageVersion < 40)
                {
                    foreach (var parent in AncestorsOrSelf(StyleElement))
                    {
                        if (parent is XSLGlobalVariable gv && gv.VariableQName.Equals(qName))
                        {
                            throw new XPathException("Variable $" + qName.DisplayName +
                                                     " cannot be used within its own declaration", "XPST0008").AsStaticError();
                        }
                    }
                }
                var globalVar = (GlobalVariable)comp.Actor;
                var vref = new GlobalVariableReference(globalVar);
                vref.SetStaticType(globalVar.RequiredType, null, 0);
                return vref;
            }
            if (XPathVersion >= 30 && qName.HasUri(NamespaceUri.Err))
            {
                var catchers = StyleElement.IterateAncestorOrSelfAxis(
                    NamedXNodeType.Make(SaxonType.Element, StandardNames.XslCatch, StyleElement.Configuration));
                if (catchers.Next() is not null)
                {
                    foreach (var errorVariable in StandardNames.ErrorVariables)
                    {
                        if (errorVariable.LocalPart == qName.LocalPart)
                        {
                            var f = VendorFunctionSetHE.Instance.MakeFunction("dynamic-error-info", 1);
                            return f.MakeFunctionCall(new StringLiteral(qName.LocalPart));
                        }
                    }
                }
            }
            throw new XPathException("Variable $" + qName.DisplayName +
                                     " has not been declared (or its declaration is not in scope)", "XPST0008").AsStaticError();
        }
        if (sourceBinding.HasProperty(SourceBinding.BindingProperty.ImplicitlyDeclared))
        {
            // Used for the $value variable in xsl:accumulator-rule
            var supRef = new SuppliedParameterReference(0);
            supRef.SetSuppliedType(sourceBinding.DeclaredType!);
            return supRef;
        }
        VariableReference var;
        if (sourceBinding.HasProperty(SourceBinding.BindingProperty.Global))
        {
            var = new GlobalVariableReference(qName);
            sourceBinding.RegisterReference(var);
            return var;
        }
        var = new LocalVariableReference(qName);
        sourceBinding.RegisterReference(var);
        return var;
    }

    private static IEnumerable<INodeInfo> AncestorsOrSelf(INodeInfo node)
    {
        for (INodeInfo? n = node; n is not null; n = (INodeInfo?)n.Parent)
        {
            yield return n;
        }
    }

    /// <inheritdoc/>
    public IFunctionLibrary FunctionLibrary => StyleElement.ContainingPackage!.FunctionLibrary!;

    /// <inheritdoc/>
    public string DefaultCollationName => StyleElement.DefaultCollationName;

    /// <inheritdoc/>
    public NamespaceUri DefaultElementNamespace => StyleElement.DefaultXPathNamespace;

    /// <inheritdoc/>
    public NamespaceUri DefaultFunctionNamespace => NamespaceUri.Fn;

    /// <inheritdoc/>
    public bool IsInBackwardsCompatibleMode => StyleElement.XPath10ModeIsEnabled();

    /// <summary>The XPath version: 40 for XSLT 4.0 or with syntax extensions, otherwise the configuration's XPath version for XSLT.</summary>
    public int XPathVersion =>
        StyleElement.Compilation.CompilerInfo.XsltVersion == 40 || Configuration.AllowSyntaxExtensions
            ? 40
            : Configuration.XPathVersionForXslt;

    /// <summary>The stylesheet element.</summary>
    public StyleElement StyleElement { get; }

    /// <inheritdoc/>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy
    {
        get => _unprefixedElementMatchingPolicy == UnprefixedElementMatchingPolicy.Unspecified
            ? StyleElement.Compilation.CompilerInfo.UnprefixedElementMatchingPolicy
            : _unprefixedElementMatchingPolicy;
        set => _unprefixedElementMatchingPolicy = value;
    }
}
