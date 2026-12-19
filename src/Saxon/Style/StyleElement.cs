// Ported from net/sf/saxon/style/StyleElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree;
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Style;

/// <summary>
/// An element in a stylesheet: the base class of the XSLT elements, literal result elements and
/// extension elements, built by the <see cref="StyleNodeFactory"/>. It holds what the element's
/// standard attributes say, checks the element, and compiles it. (Java <c>StyleElement</c>.)
/// </summary>
/// <remarks>
/// Not ported yet: packages (<c>xsl:original</c>, <c>xsl:override</c>), streaming, and schema-aware
/// processing (no schema can be imported, so a type name outside the XML Schema namespace is an
/// error).
/// </remarks>
internal abstract class StyleElement : ElementImpl
{
    /// <summary>The namespaces of extension instructions declared on this element, or null.</summary>
    protected NamespaceUri[]? ExtensionNamespaces { get; set; }

    private NamespaceUri[]? _excludedNamespaces;

    /// <summary>The effective version of this element, times ten (such as 30); -1 until known.</summary>
    protected int Version { get; set; } = -1;

    private ExpressionContext? _staticContext;

    /// <summary>The error to report for this element, or null.</summary>
    protected internal IXmlProcessingError? ValidationError { get; set; }

    /// <summary>When to report <see cref="ValidationError"/>.</summary>
    protected internal OnFailure ReportingCircumstances { get; set; } = OnFailure.ReportAlways;

    /// <summary>The <c>xpath-default-namespace</c> declared on this element, or null.</summary>
    protected NamespaceUri? DefaultXPathNamespaceDeclared { get; set; }

    /// <summary>The <c>default-collation</c> declared on this element, or null.</summary>
    protected string? DefaultCollationNameDeclared { get; set; }

    /// <summary>The <c>default-mode</c> declared on this element (or inherited, once asked for), or null.</summary>
    protected StructuredQName? DefaultModeName { get; set; }

    /// <summary>Whether text value templates are expanded within this element.</summary>
    protected bool ExpandText { get; set; }

    private StructuredQName? _objectName;
    private string? _baseUri;
    private Compilation? _compilation;
    private ILocation? _savedLocation;
    private int _defaultValidation = Validation.Default;

    /// <summary>When an element's validation error is reported. (Java <c>OnFailure</c>.)</summary>
    public enum OnFailure
    {
        /// <summary>Always.</summary>
        ReportAlways,

        /// <summary>Unless forwards-compatible mode is on.</summary>
        ReportUnlessForwardsCompatible,

        /// <summary>When the instruction is evaluated.</summary>
        ReportIfInstantiated,

        /// <summary>When compiling, unless the element has an <c>xsl:fallback</c> child.</summary>
        ReportStaticallyUnlessFallbackAvailable,

        /// <summary>When evaluated, unless the element has an <c>xsl:fallback</c> child.</summary>
        ReportDynamicallyUnlessFallbackAvailable,

        /// <summary>Never: the instruction is ignored.</summary>
        IgnoredInstruction,
    }

    private int _actionsCompleted;

    /// <summary>The element has been validated.</summary>
    public const int ActionValidate = 1;

    /// <summary>The element has been compiled.</summary>
    public const int ActionCompile = 2;

    /// <summary>The element has been type-checked.</summary>
    public const int ActionTypecheck = 4;

    /// <summary>The element has been optimized.</summary>
    public const int ActionOptimize = 8;

    /// <summary>The element's references have been fixed up.</summary>
    public const int ActionFixup = 16;

    /// <summary>The element's attributes have been processed.</summary>
    public const int ActionProcessAttributes = 32;

    /// <summary>The compilation this element belongs to.</summary>
    public Compilation Compilation
    {
        get => _compilation!;
        set => _compilation = value;
    }

    /// <summary>The package being compiled.</summary>
    public StylesheetPackage PackageData => PrincipalStylesheetModule.StylesheetPackage;

    /// <summary>The configuration.</summary>
    public override Configuration Configuration => Compilation.Configuration;

    /// <summary>The static context for XPath expressions in this element's attributes.</summary>
    public ExpressionContext StaticContext => _staticContext ??= new ExpressionContext(this, null);

    /// <summary>The static context for the XPath expression in one of this element's attributes.</summary>
    public ExpressionContext GetStaticContext(StructuredQName? attributeName) => new(this, attributeName);

    /// <summary>Whether this element is in the XSLT namespace (false for literal result and extension elements).</summary>
    public virtual bool IsInXsltNamespace => true;

    /// <summary>The base URI, worked out once.</summary>
    public override string? BaseUri => _baseUri ??= base.BaseUri;

    /// <summary>A visitor for type-checking and optimizing this element's expressions.</summary>
    public ExpressionVisitor MakeExpressionVisitor()
    {
        var visitor = ExpressionVisitor.Make(StaticContext);
        if (Compilation.CompilerInfo.IsCompileForExport)
        {
            visitor.IsOptimizeForExport = true;
        }
        return visitor;
    }

    /// <summary>Whether the stylesheet is schema-aware.</summary>
    public bool IsSchemaAware => Compilation.IsSchemaAware;

    /// <summary>Takes over the name, attributes, namespaces and settings of another element, in its place.</summary>
    public void SubstituteFor(StyleElement temp)
    {
        RawParent = temp.RawParent;
        SetAttributes(temp.Attributes());
        SetNamespaceMap(temp.AllNamespaces!);
        SetNodeName(temp.NodeName!);
        RawSequenceNumber = temp.RawSequenceNumber;
        ExtensionNamespaces = temp.ExtensionNamespaces;
        _excludedNamespaces = temp._excludedNamespaces;
        Version = temp.Version;
        _staticContext = temp._staticContext;
        ValidationError = temp.ValidationError;
        ReportingCircumstances = temp.ReportingCircumstances;
        _compilation = temp._compilation;
    }

    /// <summary>Records an error in this element, to be reported in the given circumstances.</summary>
    public void SetValidationError(IXmlProcessingError reason, OnFailure circumstances)
    {
        ValidationError = reason;
        ReportingCircumstances = circumstances;
    }

    internal void SetIgnoreInstruction() => ReportingCircumstances = OnFailure.IgnoredInstruction;

    /// <summary>Whether this element is an instruction.</summary>
    public virtual bool IsInstruction => false;

    /// <summary>Whether this element is a declaration.</summary>
    public virtual bool IsDeclaration => false;

    /// <summary>The element's <c>visibility</c> attribute: private if it has none.</summary>
    public virtual Visibility Visibility
    {
        get
        {
            var vis = GetAttributeValue(NamespaceUri.Null, "visibility");
            return vis is null ? Visibility.Private : InterpretVisibilityValue(vis, "");
        }
    }

    /// <summary>The element's <c>visibility</c> attribute: undefined if it has none.</summary>
    public Visibility DeclaredVisibility
    {
        get
        {
            var vis = GetAttributeValue(NamespaceUri.Null, "visibility");
            return vis is null ? Visibility.Undefined : InterpretVisibilityValue(vis, "");
        }
    }

    /// <summary>Whether tail calls in this element's content are marked.</summary>
    protected internal virtual bool MarkTailCalls() => false;

    /// <summary>Whether this element may contain a sequence constructor.</summary>
    protected internal virtual bool MayContainSequenceConstructor() => false;

    /// <summary>Whether this element may contain <c>xsl:fallback</c>.</summary>
    protected internal virtual bool MayContainFallback() => MayContainSequenceConstructor();

    /// <summary>Whether this element may contain <c>xsl:param</c>.</summary>
    protected internal virtual bool MayContainParam() => false;

    internal int GetDefaultValidation()
    {
        var v = _defaultValidation;
        INodeInfo p = this;
        while (v == Validation.Default)
        {
            p = (INodeInfo)p.Parent!;
            if (p is not StyleElement se)
            {
                return Validation.Strip;
            }
            v = se._defaultValidation;
        }
        return v;
    }

    /// <summary>
    /// A name from a lexical QName in an attribute, using this element's namespaces; reports an
    /// error (with the given code, or XTSE0020) for a bad name, and XTSE0080 for a reserved
    /// namespace.
    /// </summary>
    /// <param name="lexicalQName">The name, as written.</param>
    /// <param name="errorCode">The code for a bad name, or null for XTSE0020.</param>
    /// <param name="attributeName">The attribute (a Clark name), or null.</param>
    public StructuredQName MakeQName(string lexicalQName, string? errorCode, string? attributeName)
    {
        StructuredQName qName;
        try
        {
            INamespaceResolver resolver = (INamespaceResolver?)ModuleRoot.FixedNamespaces ?? this;
            var qNameFormat = EffectiveVersion >= 40 ? StructuredQName.Qupl : StructuredQName.Qul;
            qName = StructuredQName.FromLexicalQName(lexicalQName, false, qNameFormat, resolver);
        }
        catch (XPathException e)
        {
            var requestedError = errorCode ?? "XTSE0020";
            var e2 = e.AsStaticError()
                .ReplacingErrorCode("FONS0004", "XTSE0280")
                .ReplacingErrorCode("FOCA0002", requestedError)
                .MaybeWithErrorCode(requestedError)
                .WithLocation(attributeName is null
                    ? this
                    : new AttributeLocation(this, StructuredQName.FromEQName(attributeName)));
            CompileError(e2);
            qName = new StructuredQName("saxon", NamespaceUri.Saxon, "error-name");
        }
        if (NamespaceUri.IsReserved(qName.NamespaceUri))
        {
            if (qName.HasUri(NamespaceUri.Xslt))
            {
                if (qName.LocalPart == "initial-template" && this is XSLTemplate or XSLCallTemplate or XSLAcceptExpose)
                {
                    return qName;
                }
                if (qName.LocalPart == "original" && FindAncestorElement(StandardNames.XslOverride) is not null)
                {
                    return qName;
                }
            }
            var err = new XmlProcessingIncident("Namespace prefix " + qName.Prefix + " refers to a reserved namespace", "XTSE0080");
            CompileError(err);
            qName = new StructuredQName("saxon", NamespaceUri.Saxon, "error-name");
        }
        return qName;
    }

    /// <summary>A test for names, from a name, an EQName, or a wildcard (<c>*</c>, <c>p:*</c>, <c>*:n</c>, <c>Q{u}*</c>).</summary>
    protected IQNameTest MakeQNameTest(string s, bool useDefault, string attributeName)
    {
        if (s == "*")
        {
            return AnyQNameTest.Instance;
        }
        if (s.StartsWith("Q{", StringComparison.Ordinal))
        {
            var brace = s.IndexOf('}');
            if (brace < 0)
            {
                CompileErrorInAttribute("No closing '}' in EQName", "XTSE0010", attributeName);
                return AnyQNameTest.Instance;
            }
            if (brace == s.Length - 1)
            {
                CompileErrorInAttribute("Missing local part in EQName", "XTSE0010", attributeName);
                return AnyQNameTest.Instance;
            }
            var uri = NamespaceUri.Of(s.Substring(2, brace - 2));
            var local = s.Substring(brace + 1);
            return local == "*"
                ? new NamespaceQNameTest(uri)
                : new SpecificQNameTest(new StructuredQName("", uri, local), Configuration.NamePool);
        }
        if (s.EndsWith(":*", StringComparison.Ordinal))
        {
            if (s.Length == 2)
            {
                CompileError("No prefix before ':*'");
                return AnyQNameTest.Instance;
            }
            var prefix = s.Substring(0, s.Length - 2);
            var uri = GetUriForPrefix(prefix, false);
            if (uri is null)
            {
                UndeclaredNamespaceError(prefix, "XTSE0280", attributeName);
                return AnyQNameTest.Instance;
            }
            return new NamespaceQNameTest(uri);
        }
        if (s.StartsWith("*:", StringComparison.Ordinal))
        {
            if (s.Length == 2)
            {
                CompileErrorInAttribute("No local name after '*:'", "XTSE0010", attributeName);
                return AnyQNameTest.Instance;
            }
            return new LocalQNameTest(s.Substring(2));
        }
        NamespaceUri? nsUri;
        string localName;
        try
        {
            var parts = NameChecker.GetQNameParts(s);
            if (parts[0].Length == 0 && useDefault)
            {
                nsUri = DefaultXPathNamespace;
            }
            else
            {
                nsUri = GetUriForPrefix(parts[0], false);
                if (nsUri is null)
                {
                    UndeclaredNamespaceError(parts[0], "XTSE0280", attributeName);
                }
            }
            localName = parts[1];
        }
        catch (QNameException)
        {
            CompileErrorInAttribute("Name " + s + " is not a valid QName", "XTSE0020", attributeName);
            return AnyQNameTest.Instance;
        }
        return new SpecificQNameTest(new StructuredQName("", nsUri ?? NamespaceUri.Null, localName), Configuration.NamePool);
    }

    internal StyleElement? FindAncestorElement(int fingerprint)
    {
        INodeInfo? parent = Parent;
        while (parent is StyleElement se)
        {
            if (se.Fingerprint == fingerprint)
            {
                return se;
            }
            parent = se.Parent;
        }
        return null;
    }

    /// <summary>The package used by an <c>xsl:use-package</c> element; null for others.</summary>
    public virtual StylesheetPackage? UsedPackage => null;

    /// <summary>
    /// The component in the used package that <c>xsl:original</c> refers to, from within an
    /// overriding component in <c>xsl:override</c>.
    /// </summary>
    /// <param name="componentKind">The kind of component, such as <see cref="StandardNames.XslTemplate"/>.</param>
    /// <returns>The overridden component's code, or null if there's none (reported elsewhere).</returns>
    /// <exception cref="XPathException">The reference isn't within an overriding component of that kind.</exception>
    public Expr.Instruct.Actor? GetXslOriginal(int componentKind)
    {
        var container = componentKind == Fingerprint ? this : FindAncestorElement(componentKind);
        if (container is not IStylesheetComponent component)
        {
            throw new XPathException(
                "A reference to xsl:original appears within the wrong kind of component: in this case" +
                ", it must be within xsl:" + NamePool.GetLocalName(componentKind), "XTSE0650").WithLocation(this);
        }
        var originalName = component.SymbolicName;
        var xslOverride = container.FindAncestorElement(StandardNames.XslOverride)
            ?? throw new XPathException("A reference to xsl:original can be used only within an xsl:override element");
        var usePackage = xslOverride.FindAncestorElement(StandardNames.XslUsePackage)
            ?? throw new XPathException("The parent of xsl:override must be an xsl:use-package element", "XTSE0010").WithLocation(xslOverride);
        // if there's none, the error will be detected and reported elsewhere
        return originalName is null ? null : usePackage.UsedPackage?.GetComponent(originalName)?.Actor;
    }

    /// <summary>The component this declaration overrides, or null if it isn't an overriding declaration.</summary>
    internal Component? GetOverriddenComponent()
    {
        if (this is not IStylesheetComponent component || component.SymbolicName is not { } originalName)
        {
            return null;
        }
        var usePackage = FindAncestorElement(StandardNames.XslOverride)?.FindAncestorElement(StandardNames.XslUsePackage);
        return usePackage?.UsedPackage?.GetComponent(originalName);
    }

    /// <summary>The retained static context for expressions in this element.</summary>
    public RetainedStaticContext MakeRetainedStaticContext() => StaticContext.MakeRetainedStaticContext();

    /// <summary>
    /// Whether this element's retained static context differs from its parent's: a different
    /// base URI, namespaces, version, default collation or XPath default namespace.
    /// </summary>
    internal bool ChangesRetainedStaticContext()
    {
        var parent = Parent;
        return parent is null
               || !ExpressionTool.EqualOrNull(BaseUri, parent.BaseUri)
               || (NamespaceUri == NamespaceUri.Xslt
                   ? GetAttributeValue("schema-role") is not null
                   : GetAttributeValue(NamespaceUri.Xslt, "schema-role") is not null)
               || DefaultCollationNameDeclared is not null
               || DefaultXPathNamespaceDeclared is not null
               || parent is not StyleElement parentElement
               || !ReferenceEquals(AllNamespaces, parent.AllNamespaces)
               || EffectiveVersion != parentElement.EffectiveVersion;
    }

    /// <summary>Resolves namespace prefixes for this element: the element itself.</summary>
    public INamespaceResolver NamespaceResolver => this;

    /// <summary>Processes the attributes of this element and its descendants.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void ProcessAllAttributes()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        ProcessDefaultCollationAttribute();
        ProcessDefaultMode();
        _staticContext = new ExpressionContext(this, null);
        ProcessAttributes();
        foreach (var child in Children())
        {
            if (child is StyleElement se)
            {
                se.ProcessAllAttributes();
            }
            else if (child is TextValueTemplateNode tvt)
            {
                tvt.Parse();
            }
        }
    }

    /// <summary>
    /// Processes the standard attributes (<c>version</c>, <c>extension-element-prefixes</c>
    /// and so on), in no namespace on XSLT elements and in the XSLT namespace on others.
    /// </summary>
    public virtual void ProcessStandardAttributes(NamespaceUri ns)
    {
        if (ns == NamespaceUri.Null && IsXslRecord)
        {
            ns = NamespaceUri.Xslt;
        }
        ProcessExtensionElementAttribute(ns);
        ProcessExcludedNamespaces(ns);
        ProcessVersionAttribute(ns);
        ProcessDefaultXPathNamespaceAttribute(ns);
        ProcessDefaultValidationAttribute(ns);
        ProcessExpandTextAttribute(ns);
        ProcessSchemaRoleAttribute(ns);
    }

    /// <summary>The value of an attribute given by its Clark name, or null.</summary>
    public string? GetAttributeValue(string clarkName)
    {
        var nn = FingerprintedQName.FromClarkName(clarkName);
        return GetAttributeValue(nn.NamespaceUri, nn.LocalPart);
    }

    /// <summary>Processes this element's attributes.</summary>
    protected internal void ProcessAttributes() => PrepareAttributes();

    /// <summary>
    /// Reports an attribute this element doesn't allow (XTSE0090), unless it is a standard
    /// attribute, an extension attribute, or forwards-compatible mode is on.
    /// </summary>
    protected internal virtual void CheckUnknownAttribute(INodeName nc)
    {
        var attributeUri = nc.NamespaceUri;
        var clarkName = nc.StructuredQName.ClarkName;
        if (ForwardsCompatibleModeIsEnabled())
        {
            return;
        }
        if (IsInstruction && attributeUri == NamespaceUri.Xslt && !IsInXsltNamespace &&
            (clarkName.EndsWith("}default-collation", StringComparison.Ordinal) ||
             clarkName.EndsWith("}default-mode", StringComparison.Ordinal) ||
             clarkName.EndsWith("}xpath-default-namespace", StringComparison.Ordinal) ||
             clarkName.EndsWith("}expand-text", StringComparison.Ordinal) ||
             clarkName.EndsWith("}extension-element-prefixes", StringComparison.Ordinal) ||
             clarkName.EndsWith("}exclude-result-prefixes", StringComparison.Ordinal) ||
             clarkName.EndsWith("}version", StringComparison.Ordinal) ||
             clarkName.EndsWith("}schema-role", StringComparison.Ordinal) ||
             clarkName.EndsWith("}default-validation", StringComparison.Ordinal) ||
             clarkName.EndsWith("}use-when", StringComparison.Ordinal)))
        {
            return;
        }
        if (IsInXsltNamespace && clarkName is "default-collation" or "default-mode" or "expand-text"
                or "xpath-default-namespace" or "extension-element-prefixes" or "exclude-result-prefixes"
                or "version" or "schema-role" or "default-validation" or "use-when")
        {
            return;
        }
        if (attributeUri.IsEmpty || attributeUri == NamespaceUri.Xslt)
        {
            CompileErrorInAttribute("Attribute " + Err.Wrap(nc.DisplayName, Err.Attribute) +
                                    " is not allowed on element " + Err.Wrap(DisplayName, Err.Element),
                "XTSE0090", clarkName);
        }
        else if (attributeUri == NamespaceUri.Saxon)
        {
            IssueWarning("Unrecognized attribute in Saxon namespace: " + nc.DisplayName, "XTSE0090");
        }
    }

    /// <summary>Checks this element's attributes and records what they say.</summary>
    protected internal abstract void PrepareAttributes();

    internal StyleElement? GetLastChildInstruction()
    {
        StyleElement? last = null;
        foreach (var child in Children())
        {
            last = child as StyleElement;
        }
        return last;
    }

    /// <summary>
    /// Compiles an XPath expression in an attribute (or in text, when <paramref name="att"/> is
    /// null). A static error is reported, and an expression that throws it is returned.
    /// </summary>
    public Expression MakeExpression(string expression, AttributeInfo? att)
    {
        try
        {
            IStaticContext env = _staticContext ?? StaticContext;
            if (att is not null)
            {
                env = GetStaticContext(att.NodeName.StructuredQName);
            }
            return ExpressionTool.Make(expression, env, 0, Tokenizer.EndOfInput, Compilation.CompilerInfo.CodeInjector);
        }
        catch (XPathException err)
        {
            err.MaybeSetLocation(AllocateLocation());
            err.MaybeSetErrorCode("XPST0003");
            if (err.IsReportableStatically)
            {
                CompileError(err);
            }
            var erexp = new ErrorExpression(err);
            erexp.SetRetainedStaticContext(MakeRetainedStaticContext());
            erexp.SetLocation(AllocateLocation());
            return erexp;
        }
    }

    internal MatchPattern MakePattern(string pattern, string attributeName)
    {
        try
        {
            var env = GetStaticContext(new StructuredQName("", NamespaceUri.Null, attributeName));
            var p = MatchPattern.Make(pattern, env, Compilation.PackageData);
            p.SetLocation(AllocateLocation());
            return p;
        }
        catch (XPathException err)
        {
            err.MaybeSetErrorCode("XTSE0340");
            var err2 = err.ReplacingErrorCode("XPST0003", "XTSE0340");
            CompileError(err2);
            var nsp = new ItemTypePattern(AnyXNodeType.Instance);
            nsp.SetLocation(AllocateLocation());
            return nsp;
        }
    }

    /// <summary>Compiles an attribute value template in an attribute (or text, when <paramref name="att"/> is null).</summary>
    protected internal Expression MakeAttributeValueTemplate(string expression, AttributeInfo? att)
    {
        IStaticContext env = att is null ? StaticContext : GetStaticContext(att.NodeName.StructuredQName);
        try
        {
            return AttributeValueTemplate.Make(expression, env);
        }
        catch (XPathException err)
        {
            CompileError(err);
            return new StringLiteral(expression);
        }
    }

    internal void CheckAttributeValue(string name, string value, bool avt, string[] allowed)
    {
        if (avt && value.IndexOf('{') >= 0)
        {
            return;
        }
        if (Array.BinarySearch(allowed, value, StringComparer.Ordinal) < 0)
        {
            var sb = new StringBuilder(64);
            sb.Append("Invalid value for @").Append(name).Append(". Value must be one of (");
            for (var i = 0; i < allowed.Length; i++)
            {
                sb.Append(i == 0 ? "" : "|").Append(allowed[i]);
            }
            sb.Append(')');
            CompileError(sb.ToString(), "XTSE0020");
        }
    }

    /// <summary>The values allowed for a yes/no attribute, in sorted order.</summary>
    public static IReadOnlyList<string> YesNo { get; } = ["0", "1", "false", "no", "true", "yes"];

    /// <summary>The value of a yes/no attribute; reports XTSE0020 (and gives false) for any other value.</summary>
    public bool ProcessBooleanAttribute(string name, string value)
    {
        var s = Whitespace.Trim(value);
        if (IsYes(s))
        {
            return true;
        }
        if (IsNo(s))
        {
            return false;
        }
        InvalidAttribute(name, "yes|no | true|false | 1|0");
        return false;
    }

    /// <summary>Whether a value means yes: "yes", "true" or "1".</summary>
    public static bool IsYes(string? s) => s is "yes" or "true" or "1";

    /// <summary>Whether a value means no: "no", "false" or "0".</summary>
    public static bool IsNo(string? s) => s is "no" or "false" or "0";

    internal bool ProcessStreamableAtt(string streamableAtt)
    {
        var streamable = ProcessBooleanAttribute("streamable", streamableAtt);
        if (streamable)
        {
            IssueWarning("Request for streaming ignored: this Saxon configuration does not support streaming", SaxonErrorCode.SXST0068);
            return false;
        }
        return streamable;
    }

    /// <summary>A sequence type in an attribute (such as <c>as</c>).</summary>
    /// <exception cref="XPathException">The sequence type is invalid.</exception>
    public SequenceType MakeSequenceType(string sequenceType)
    {
        var env = StaticContext;
        var parser = new XPathParser(env)
        {
            QNameParser = new QNameParser(env.NamespaceResolver)
                .WithAcceptEQName(env.XPathVersion >= 30, env.XPathVersion)
                .WithErrorOnBadSyntax("XPST0003")
                .WithErrorOnUnresolvedPrefix("XPST0081"),
        };
        return parser.ParseSequenceType(sequenceType, env);
    }

    internal SequenceType MakeExtendedSequenceType(string sequenceType)
    {
        var env = GetStaticContext(new StructuredQName("saxon", NamespaceUri.Saxon, "as"));
        var parser = new XPathParser(env)
        {
            QNameParser = new QNameParser(env.NamespaceResolver)
                .WithAcceptEQName(true, EffectiveVersion)
                .WithErrorOnBadSyntax("XPST0003")
                .WithErrorOnUnresolvedPrefix("XPST0081"),
        };
        return parser.ParseExtendedSequenceType(sequenceType, env);
    }

    /// <summary>The whitespace-separated tokens of a string.</summary>
    /// <param name="s">The string.</param>
    protected internal static string[] Tokens(string s) => s.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

    internal void ProcessExtensionElementAttribute(NamespaceUri ns)
    {
        var ext = GetAttributeValue(ns, "extension-element-prefixes");
        if (ext is not null)
        {
            var tokens = Tokens(ext);
            ExtensionNamespaces = new NamespaceUri[tokens.Length];
            var count = 0;
            foreach (var token in tokens)
            {
                var s = token == "#default" ? "" : token;
                var uri = GetUriForPrefix(s, false);
                if (uri is null)
                {
                    ExtensionNamespaces = null;
                    CompileError("Namespace prefix " + s + " is undeclared", "XTSE1430");
                }
                else if (NamespaceUri.IsReserved(uri))
                {
                    CompileError("Namespace " + uri + " is reserved: it cannot be used for extension instructions " +
                                 "(perhaps exclude-result-prefixes was intended).", "XTSE0085");
                    ExtensionNamespaces![count++] = uri;
                }
                else
                {
                    ExtensionNamespaces![count++] = uri;
                }
            }
        }
    }

    internal void ProcessExcludedNamespaces(NamespaceUri ns)
    {
        var ext = GetAttributeValue(ns, "exclude-result-prefixes");
        if (ext is null)
        {
            return;
        }
        if (Whitespace.Trim(ext) == "#all")
        {
            var excluded = new List<NamespaceUri>();
            foreach (var binding in AllNamespaces!)
            {
                excluded.Add(binding.NamespaceUri);
            }
            _excludedNamespaces = excluded.ToArray();
            return;
        }
        var tokens = Tokens(ext);
        _excludedNamespaces = new NamespaceUri[tokens.Length];
        var count = 0;
        foreach (var token in tokens)
        {
            var s = token;
            if (s == "#default")
            {
                s = "";
            }
            else if (s == "#all")
            {
                CompileError("In exclude-result-prefixes, cannot mix #all with other values", "XTSE0020");
            }
            var uri = GetUriForPrefix(s, true);
            if (uri is null)
            {
                _excludedNamespaces = null;
                CompileError("Namespace prefix " + s + " is not declared", "XTSE0808");
                break;
            }
            _excludedNamespaces[count++] = uri;
            if (s.Length == 0 && uri.IsEmpty)
            {
                CompileError("Cannot exclude the #default namespace when no default namespace is declared", "XTSE0809");
            }
        }
    }

    /// <summary>Processes the <c>version</c> attribute.</summary>
    protected internal virtual void ProcessVersionAttribute(NamespaceUri ns)
    {
        var att = GetAttributeValue(ns, "version");
        if (att is null)
        {
            return;
        }
        var v = Whitespace.Trim(att);
        var val = BigDecimalValue.MakeDecimalValue(v, true);
        if (val is ValidationFailure)
        {
            Version = 30;
            CompileError("The version attribute must be a decimal literal", "XTSE0110");
        }
        else
        {
            Version = (int)((DecimalValue)val).ToBigDecimal().Multiply(BigDecimal.ValueOf(10)).ToLong();
            if (Version < 20 && Version != 10)
            {
                IssueWarning("Unrecognized version " + val + ": treated as 1.0", SaxonErrorCode.SXWN9020);
                Version = 10;
            }
            else if (Version is > 20 and < 30)
            {
                IssueWarning("Unrecognized version " + val + ": treated as 2.0", SaxonErrorCode.SXWN9020);
                Version = 20;
            }
        }
    }

    /// <summary>The effective version, from this element or the nearest ancestor that has one; 20 if none does.</summary>
    internal virtual int EffectiveVersion
    {
        get
        {
            if (Version == -1)
            {
                if (Parent is StyleElement se)
                {
                    Version = se.EffectiveVersion;
                }
                else
                {
                    return 20;
                }
            }
            return Version;
        }
    }

    /// <summary>The validation code for a <c>validation</c> attribute (only strip and preserve without a schema).</summary>
    protected int ValidateValidationAttribute(string value)
    {
        var code = Validation.GetCode(value);
        if (code == Validation.Invalid)
        {
            var prefix = this is LiteralResultElement ? "xsl:" : "";
            CompileError("Invalid value of " + prefix + "validation attribute: '" + value + "'", "XTSE0020");
            code = GetDefaultValidation();
        }
        if (!IsSchemaAware)
        {
            if (code == Validation.Strict)
            {
                CompileError("To perform validation, a schema-aware XSLT processor is needed", "XTSE1660");
            }
            code = Validation.Strip;
        }
        return code;
    }

    /// <summary>Whether a Saxon extension attribute is allowed: not in Saxon-HE, which warns that it is ignored.</summary>
    protected internal bool IsExtensionAttributeAllowed(string attribute)
    {
        IssueWarning("The option " + DisplayName + "/@" + attribute +
                     " is ignored because it requires a Saxon-PE license", SaxonErrorCode.SXWN9021);
        return false;
    }

    internal bool ForwardsCompatibleModeIsEnabled() => EffectiveVersion > Compilation.CompilerInfo.XsltVersion;

    internal bool XPath10ModeIsEnabled() => EffectiveVersion < 20;

    /// <summary>Whether this is an <c>xsl:record</c> instruction (XSLT 4.0).</summary>
    protected bool IsXslRecord => Fingerprint == StandardNames.XslRecord;

    internal void ProcessDefaultCollationAttribute()
    {
        var ns = IsInXsltNamespace && !IsXslRecord ? NamespaceUri.Null : NamespaceUri.Xslt;
        var v = GetAttributeValue(ns, "default-collation");
        if (v is null)
        {
            return;
        }
        var reasons = new StringBuilder();
        foreach (var token in Tokens(v))
        {
            var uri = token;
            if (uri == NamespaceConstant.CodepointCollationUri)
            {
                DefaultCollationNameDeclared = uri;
                return;
            }
            try
            {
                var collationUri = new Uri(uri, UriKind.RelativeOrAbsolute);
                if (!collationUri.IsAbsoluteUri)
                {
                    uri = ResolveUri.MakeAbsolute(uri, BaseUri).ToString();
                }
            }
            catch (Exception e) when (e is UriFormatException or XPathException or ArgumentException)
            {
                CompileError("default collation '" + uri + "' is not a valid URI");
                uri = NamespaceConstant.CodepointCollationUri;
            }
            try
            {
                if (Configuration.GetCollation(uri) is not null)
                {
                    DefaultCollationNameDeclared = uri;
                    return;
                }
                if (reasons.Length != 0)
                {
                    reasons.Append("; ");
                }
                reasons.Append("Collation ").Append(uri).Append(" is not recognized");
            }
            catch (XPathException e)
            {
                if (reasons.Length != 0)
                {
                    reasons.Append("; ");
                }
                reasons.Append("Collation ").Append(uri).Append(" is not recognized (").Append(e.Message).Append(')');
            }
        }
        var msg = "No recognized collation URI found in default-collation attribute";
        if (reasons.Length != 0)
        {
            msg += ". " + reasons;
        }
        CompileErrorInAttribute(msg, "XTSE0125", new StructuredQName("", ns, "default-collation").ClarkName);
    }

    /// <summary>
    /// The default collation for this element: its own, its nearest ancestor's, the compiler's
    /// (<c>XsltCompiler.DeclareDefaultCollation</c>), or the configuration's. The Java skips the
    /// compiler's (SAXON-BUGS.md).
    /// </summary>
    protected internal string DefaultCollationName
    {
        get
        {
            var e = this;
            while (true)
            {
                if (e.DefaultCollationNameDeclared is not null)
                {
                    return e.DefaultCollationNameDeclared;
                }
                if (e.Parent is not StyleElement p)
                {
                    break;
                }
                e = p;
            }
            return _compilation?.CompilerInfo.DefaultCollation ?? Configuration.DefaultCollationName;
        }
    }

    internal IStringCollator? FindCollation(string name, string? baseUri) =>
        Configuration.GetCollation(ResolveUri.MakeAbsolute(name, baseUri).ToString());

    internal void ProcessDefaultMode()
    {
        var ns = IsInXsltNamespace && !IsXslRecord ? NamespaceUri.Null : NamespaceUri.Xslt;
        var v = GetAttributeValue(ns, "default-mode");
        if (v is not null)
        {
            DefaultModeName = v == "#unnamed" ? Mode.UnnamedModeName : MakeQName(v, null, "default-mode");
        }
        var psm = Compilation.PrincipalStylesheetModule;
        var checkedName = DefaultModeName;
        if (psm is not null && psm.IsDeclaredModes)
        {
            psm.AddFixupAction(() =>
            {
                if (psm.RuleManager.ObtainMode(checkedName, false) is null)
                {
                    throw new XPathException("Mode " + checkedName?.DisplayName
                                                     + " is not declared in an xsl:mode declaration", "XTSE3085")
                        .WithLocation(this);
                }
            });
        }
    }

    internal StructuredQName GetDefaultMode()
    {
        if (DefaultModeName is null)
        {
            ProcessDefaultMode();
            if (DefaultModeName is null)
            {
                var p = Parent;
                return DefaultModeName = p switch
                {
                    XSLMode xm => xm.ObjectName!,
                    StyleElement se => se.GetDefaultMode(),
                    _ => Mode.UnnamedModeName,
                };
            }
        }
        return DefaultModeName;
    }

    private bool DefinesExtensionElement(NamespaceUri uri) =>
        ExtensionNamespaces is not null && Array.IndexOf(ExtensionNamespaces, uri) >= 0;

    /// <summary>Whether a namespace is declared as an extension namespace on this element or an ancestor.</summary>
    public bool IsExtensionNamespace(NamespaceUri uri)
    {
        INodeInfo? anc = this;
        while (anc is StyleElement se)
        {
            if (se.DefinesExtensionElement(uri))
            {
                return true;
            }
            anc = se.Parent;
        }
        return false;
    }

    private bool DefinesExcludedNamespace(NamespaceUri uri) =>
        _excludedNamespaces is not null && Array.IndexOf(_excludedNamespaces, uri) >= 0;

    internal bool IsExcludedNamespace(NamespaceUri uri)
    {
        if (uri == NamespaceUri.Xslt || uri == NamespaceUri.Xml)
        {
            return true;
        }
        if (IsExtensionNamespace(uri))
        {
            return true;
        }
        INodeInfo? anc = this;
        while (anc is StyleElement se)
        {
            if (se.DefinesExcludedNamespace(uri))
            {
                return true;
            }
            anc = se.Parent;
        }
        return false;
    }

    internal void ProcessDefaultXPathNamespaceAttribute(NamespaceUri ns)
    {
        var v = GetAttributeValue(ns, "xpath-default-namespace");
        if (v is not null)
        {
            DefaultXPathNamespaceDeclared = NamespaceUri.Of(v);
        }
    }

    /// <summary>The default namespace for element and type names in XPath expressions in this element.</summary>
    public NamespaceUri DefaultXPathNamespace
    {
        get
        {
            INodeInfo? anc = this;
            while (anc is StyleElement se)
            {
                if (se.DefaultXPathNamespaceDeclared is not null)
                {
                    return se.DefaultXPathNamespaceDeclared;
                }
                anc = se.Parent;
            }
            return Compilation.CompilerInfo.DefaultElementNamespace;
        }
    }

    /// <summary>The schema role (XSLT 4.0) in effect for this element: "" if none is given.</summary>
    public string SchemaRole
    {
        get
        {
            INodeInfo? anc = this;
            while (anc is StyleElement el)
            {
                var x = anc.NamespaceUri == NamespaceUri.Xslt && !IsXslRecord
                    ? el.GetAttributeValue("schema-role")
                    : el.GetAttributeValue(NamespaceUri.Xslt, "schema-role");
                if (x is not null)
                {
                    return x;
                }
                anc = el.Parent;
            }
            return "";
        }
    }

    internal void ProcessExpandTextAttribute(NamespaceUri ns)
    {
        var v = GetAttributeValue(ns, "expand-text");
        ExpandText = v is not null
            ? ProcessBooleanAttribute("expand-text", v)
            : Parent is StyleElement se && se.ExpandText;
    }

    internal void ProcessSchemaRoleAttribute(NamespaceUri ns)
    {
        if (GetAttributeValue(ns, "schema-role") is not null)
        {
            RequireXslt40Attribute("schema-role");
        }
    }

    internal void ProcessDefaultValidationAttribute(NamespaceUri ns)
    {
        var v = GetAttributeValue(ns, "default-validation");
        if (v is not null)
        {
            var val = Validation.GetCode(v);
            if (val == Validation.Strip || val == Validation.Preserve)
            {
                _defaultValidation = val;
            }
            else
            {
                CompileErrorInAttribute("@default-validation must be preserve|strip", "XTSE0020", "default-validation");
            }
        }
    }

    internal bool IsExpandingText => ExpandText;

    /// <summary>
    /// The schema type named in a <c>type</c> attribute: a built-in type. Saxon-HE imports no
    /// schemas: the default schema role has an empty schema, so any other name is an error
    /// (XTSE1520), and any other role has no schema (XTSE4045).
    /// </summary>
    /// <remarks>
    /// For a role with no schema, the Java reports XTSE4045 and then fails with a
    /// <c>NullPointerException</c> (SAXON-BUGS.md, 125). The port returns <see langword="null"/>.
    /// </remarks>
    public ISchemaType? GetSchemaType(string typeAtt)
    {
        try
        {
            NamespaceUri uri;
            string lname;
            if (typeAtt.StartsWith("Q{", StringComparison.Ordinal))
            {
                var q = MakeQName(typeAtt, "XTSE1520", "type");
                uri = q.NamespaceUri;
                lname = q.LocalPart;
            }
            else
            {
                var parts = NameChecker.GetQNameParts(typeAtt);
                lname = parts[1];
                if (parts[0].Length == 0)
                {
                    uri = DefaultXPathNamespace;
                }
                else
                {
                    var u = GetUriForPrefix(parts[0], false);
                    if (u is null)
                    {
                        CompileError("Namespace prefix for type annotation is undeclared", "XTSE1520");
                        return null;
                    }
                    uri = u;
                }
            }
            if (uri == NamespaceUri.Schema)
            {
                var t = BuiltInType.GetSchemaTypeByLocalName(lname);
                if (t is null)
                {
                    CompileError("Unknown built-in type " + typeAtt, "XTSE1520");
                    return null;
                }
                return t;
            }
            var role = SchemaRole;
            if (role.Length != 0)
            {
                CompileError("There is no imported schema with role '" + role + "'", "XTSE4045");
                return null;
            }
            CompileError("There is no type named " + typeAtt + " in an imported schema", "XTSE1520");
            return null;
        }
        catch (QNameException err)
        {
            CompileError("Invalid type name. " + err.Message, "XTSE1520");
        }
        return null;
    }

    /// <summary>The simple type used as a type annotation for a schema type.</summary>
    public static ISimpleType? GetTypeAnnotation(ISchemaType? schemaType) => (ISimpleType?)schemaType;

    /// <summary>Turns an expression giving a map into one giving its entries as single-entry maps.</summary>
    protected static Expression MapToSequence(Expression mapExpr) =>
        VendorFunctionSetHE.Instance.MakeFunction("map-as-sequence-of-maps", 1).MakeFunctionCall(mapExpr);

    /// <summary>Checks the element, once its attributes have been processed.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void Validate(ComponentDeclaration? decl)
    {
    }

    /// <summary>Checks the element after its children have been checked.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void PostValidate()
    {
    }

    /// <summary>Indexes a top-level element by name, before the stylesheet is compiled.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
    }

    /// <summary>
    /// Type-checks an expression in an attribute; a static error is reported, and a dynamic
    /// error becomes an expression that throws it.
    /// </summary>
    /// <param name="name">The attribute's name (a Clark name).</param>
    /// <param name="exp">The expression, or null.</param>
    public Expression? TypeCheck(string name, Expression? exp)
    {
        if (exp is null)
        {
            return null;
        }
        try
        {
            exp = exp.TypeCheck(MakeExpressionVisitor(),
                Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional));
            return ExpressionTool.ResolveCallsToCurrentFunction(exp);
        }
        catch (XPathException err)
        {
            var e2 = err;
            if (e2.IsReportableStatically)
            {
                if (e2.Location is not XPathParser.NestedLocation)
                {
                    e2 = e2.WithLocation(new AttributeLocation(this, StructuredQName.FromClarkName(name)));
                }
                CompileError(e2);
                return exp;
            }
            var erexp = new ErrorExpression(e2);
            ExpressionTool.CopyLocationInfo(exp, erexp);
            return erexp;
        }
    }

    internal void AllocateLocalSlots(Expression exp)
    {
        var slotManager = ContainingSlotManager ?? throw new InvalidOperationException("Slot manager has not been allocated");
        var firstSlot = slotManager.NumberOfVariables;
        var highWater = ExpressionTool.AllocateSlots(exp, firstSlot, slotManager);
        if (highWater > firstSlot)
        {
            slotManager.NumberOfVariables = highWater;
        }
    }

    /// <summary>
    /// Type-checks a pattern in an attribute. A pattern that calls <c>current()</c> in a
    /// predicate is wrapped so that it sets the current item.
    /// </summary>
    /// <exception cref="XPathException">A static error.</exception>
    public MatchPattern? TypeCheck(string name, MatchPattern? pattern)
    {
        if (pattern is null)
        {
            return null;
        }
        try
        {
            var visitor = MakeExpressionVisitor();
            var cisi = Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
            pattern = (MatchPattern)pattern.TypeCheck(visitor, cisi);
            var usesCurrent = false;
            foreach (var o in pattern.Operands())
            {
                if (ExpressionTool.CallsFunction(o.ChildExpression, Current.FnCurrent, false))
                {
                    usesCurrent = true;
                    break;
                }
            }
            if (usesCurrent)
            {
                var p2 = new PatternThatSetsCurrent(pattern);
                pattern.BindCurrent(p2.CurrentBinding);
                return (MatchPattern)p2.TypeCheck(visitor, cisi);
            }
            return pattern;
        }
        catch (XPathException err)
        {
            if (err.IsReportableStatically)
            {
                var e2 = new XPathException("Error in " + name + " pattern", err);
                e2.SetLocation(this);
                e2.ErrorCodeQName = err.ErrorCodeQName;
                throw e2;
            }
            var p = new BasePatternWithPredicate(new ItemTypePattern(ErrorType.Instance), new ErrorExpression(err));
            p.SetLocation(AllocateLocation());
            return p;
        }
    }

    /// <summary>Fixes up references to global variables and the like in this element's descendants.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void FixupReferences()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        foreach (var child in Children())
        {
            if (child is StyleElement se)
            {
                se.FixupReferences();
            }
        }
    }

    /// <summary>The slot manager of the component containing this element, or null.</summary>
    public SlotManager? ContainingSlotManager
    {
        get
        {
            NodeImpl node = this;
            while (true)
            {
                var next = node.Parent!;
                if (next is XSLModuleRoot || next.Fingerprint == StandardNames.XslOverride)
                {
                    return node is IStylesheetComponent sc ? sc.SlotManager : null;
                }
                node = next;
            }
        }
    }

    /// <summary>The root element of the stylesheet module containing this element.</summary>
    public virtual XSLModuleRoot ModuleRoot
    {
        get
        {
            NodeImpl node = this;
            while (true)
            {
                var next = node.Parent;
                if (next is XSLModuleRoot root)
                {
                    return root;
                }
                node = next!;
            }
        }
    }

    /// <summary>Checks this element and its descendants, reporting any errors.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void ValidateSubtree(ComponentDeclaration? decl, bool excludeStylesheet)
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        if (IsActionCompleted(ActionValidate))
        {
            return;
        }
        SetActionCompleted(ActionValidate);
        if (ValidationError is not null)
        {
            switch (ReportingCircumstances)
            {
                case OnFailure.ReportAlways:
                    CompileError(ValidationError);
                    break;
                case OnFailure.ReportUnlessForwardsCompatible when !ForwardsCompatibleModeIsEnabled():
                    CompileError(ValidationError);
                    break;
                case OnFailure.ReportStaticallyUnlessFallbackAvailable:
                    {
                        var hasFallback = false;
                        foreach (var child in Children())
                        {
                            if (child is XSLFallback fb)
                            {
                                hasFallback = true;
                                fb.ValidateSubtree(decl, false);
                            }
                        }
                        if (!hasFallback)
                        {
                            CompileError(ValidationError);
                        }
                        break;
                    }
                case OnFailure.ReportDynamicallyUnlessFallbackAvailable:
                    foreach (var child in Children())
                    {
                        if (child is XSLFallback fb)
                        {
                            fb.ValidateSubtree(decl, false);
                        }
                    }
                    break;
            }
        }
        else
        {
            try
            {
                Validate(decl);
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
            ValidateChildren(decl, excludeStylesheet);
            if (Compilation.ErrorCount == 0)
            {
                PostValidate();
            }
        }
    }

    /// <summary>Checks this element's children.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual void ValidateChildren(ComponentDeclaration? decl, bool excludeStylesheet)
    {
        var containsInstructions = MayContainSequenceConstructor();
        StyleElement? lastChild = null;
        var endsWithTextTemplate = false;
        foreach (var child in Children())
        {
            if (child is StyleElement se)
            {
                if (!(excludeStylesheet && child is XSLStylesheet))
                {
                    endsWithTextTemplate = false;
                    if (containsInstructions && !se.IsInstruction && !IsPermittedChild(se))
                    {
                        se.CompileError("An " + DisplayName + " element must not contain an " +
                                        child.DisplayName + " element", "XTSE0010");
                    }
                    se.ValidateSubtree(decl, excludeStylesheet);
                    lastChild = se;
                }
            }
            else
            {
                endsWithTextTemplate = ExamineTextNode(child);
            }
        }
        if (lastChild is XSLLocalVariable && this is not XSLStylesheet && !endsWithTextTemplate)
        {
            lastChild.IssueWarning("A variable with no following sibling instructions has no effect", SaxonErrorCode.SXWN9001);
        }
    }

    private static bool ExamineTextNode(INodeInfo node)
    {
        if (node is TextValueTemplateNode tvt)
        {
            tvt.Validate();
            return tvt.ContentExpression is not Literal;
        }
        return false;
    }

    /// <summary>Whether a non-instruction element is allowed as a child here.</summary>
    protected internal virtual bool IsPermittedChild(StyleElement child) => false;

    /// <summary>The principal module of the stylesheet being compiled.</summary>
    public PrincipalStylesheetModule PrincipalStylesheetModule => Compilation.PrincipalStylesheetModule!;

    /// <summary>The package being compiled, or null if there is none yet.</summary>
    public StylesheetPackage? ContainingPackage => Compilation.PrincipalStylesheetModule?.StylesheetPackage;

    internal void CheckSortComesFirst(bool sortRequired)
    {
        var sortFound = false;
        var nonSortFound = false;
        foreach (var child in Children())
        {
            if (child is XSLSort sort)
            {
                if (nonSortFound)
                {
                    sort.CompileError("Within " + DisplayName + ", xsl:sort elements must come before other instructions", "XTSE0010");
                }
                sortFound = true;
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    nonSortFound = true;
                }
            }
            else
            {
                nonSortFound = true;
            }
        }
        if (sortRequired && !sortFound)
        {
            CompileError(DisplayName + " must have at least one xsl:sort child", "XTSE0010");
        }
    }

    /// <summary>Reports an error unless this element is top-level (or, if allowed, a child of <c>xsl:override</c>).</summary>
    public void CheckTopLevel(string? errorCode, bool allowOverride)
    {
        var parent = Parent!;
        if (parent.Fingerprint == StandardNames.XslOverride)
        {
            if (!allowOverride)
            {
                CompileError("Element " + DisplayName + " is not allowed as a child of xsl:override");
            }
        }
        else if (!IsTopLevel)
        {
            CompileError("Element " + DisplayName +
                         " must be top-level (a child of xsl:stylesheet, xsl:transform, or xsl:package)", errorCode ?? "XTSE0010");
        }
    }

    /// <summary>Reports XTSE0260 if this element has children.</summary>
    public void CheckEmpty()
    {
        if (HasChildNodes)
        {
            CompileError("Element must be empty", "XTSE0260");
        }
    }

    /// <summary>Reports XTSE3185 if this element has both a <c>select</c> attribute and content.</summary>
    public void CheckSelectXorContent(bool allowFallback)
    {
        if (GetAttributeValue("select") is not null)
        {
            foreach (var child in Children())
            {
                if (child is not XSLFallback || !allowFallback)
                {
                    CompileError("An " + DisplayName + " element with a select attribute must be empty", "XTSE3185");
                    break;
                }
            }
        }
    }

    /// <summary>Reports a missing mandatory attribute (XTSE0010).</summary>
    public void ReportAbsence(string attribute) =>
        CompileError("Element must have an " + Err.Wrap(attribute, Err.Attribute) + " attribute", "XTSE0010");

    /// <summary>Compiles an instruction; null for elements that compile to nothing.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;

    /// <summary>Whether this element is within a construct declared streamable (always false: streaming isn't ported).</summary>
    protected internal virtual bool IsWithinDeclaredStreamableConstruct()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        if (IsInXsltNamespace)
        {
            var streamableAtt = GetAttributeValue("streamable");
            if (streamableAtt is not null)
            {
                return ProcessStreamableAtt(streamableAtt);
            }
        }
        return Parent is StyleElement se && se.IsWithinDeclaredStreamableConstruct();
    }

    /// <summary>The node's generated identifier, as <c>generate-id()</c> gives it (Java <c>generateId</c>).</summary>
    protected string GenerateIdString()
    {
        var buff = new StringBuilder(16);
        GenerateId(buff);
        return buff.ToString();
    }

    /// <summary>Compiles a top-level declaration.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
    }

    /// <summary>Compiles this element's children as a sequence constructor.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression CompileSequenceConstructor(Compilation compilation, ComponentDeclaration decl, bool includeParams)
    {
        var containsEmptyTest = false;
        foreach (var child in Children())
        {
            var fp = child.Fingerprint;
            if (fp is StandardNames.XslOnEmpty or StandardNames.XslOnNonEmpty)
            {
                containsEmptyTest = true;
            }
        }
        if (!containsEmptyTest)
        {
            return CompileSequenceConstructor(compilation, decl, Children().GetEnumerator(), includeParams);
        }
        // Variables and parameters first, then the other instructions, then xsl:on-empty
        var vars = new List<INodeInfo>();
        var onEmpties = new List<INodeInfo>();
        var others = new List<INodeInfo>();
        foreach (var kid in Children())
        {
            var fp = kid.Fingerprint;
            if (fp is StandardNames.XslVariable or StandardNames.XslParam)
            {
                vars.Add(kid);
            }
            else if (fp == StandardNames.XslOnEmpty)
            {
                onEmpties.Add(kid);
            }
            else
            {
                others.Add(kid);
            }
        }
        vars.AddRange(others);
        vars.AddRange(onEmpties);
        return CompileSequenceConstructor(compilation, decl, vars.GetEnumerator(), includeParams);
    }

    /// <summary>Compiles a sequence of nodes as a sequence constructor.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public Expression CompileSequenceConstructor(Compilation compilation, ComponentDeclaration decl,
        IEnumerator<INodeInfo> iter, bool includeParams)
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        var locationId = AllocateLocation();
        var contents = new List<Expression>(10);
        var containsSpecials = false;
        while (iter.MoveNext())
        {
            var node = iter.Current;
            if (node.NodeKind == SaxonType.Text)
            {
                if (IsExpandingText)
                {
                    CompileContentValueTemplate((TextImpl)node, contents);
                }
                else
                {
                    var sibling = (INodeInfo?)node.IterateFollowingSiblingAxis(null).Next();
                    if (sibling is not (XSLLocalParam or XSLSort or XSLContextItem or XSLOnCompletion))
                    {
                        Expression text = new ValueOf(new StringLiteral(node.UnicodeStringValue), false, false);
                        text.SetLocation(new Loc(node));
                        contents.Add(text);
                    }
                }
            }
            else if (node is XSLLocalVariable var)
            {
                var sourceBinding = var.SourceBinding;
                var.CompileLocalVariable(compilation, decl);
                var tail = CompileSequenceConstructor(compilation, decl, iter, includeParams);
                if (!Literal.IsEmptySequence(tail))
                {
                    var let = new LetExpression();
                    let.SetInstruction(true);
                    let.RequiredType = var.RequiredType!;
                    let.VariableQName = sourceBinding.VariableQName;
                    let.Sequence = sourceBinding.SelectExpression!;
                    let.Action = tail;
                    sourceBinding.FixupBinding(let);
                    locationId = var.AllocateLocation();
                    let.SetLocation(locationId);
                    contents.Add(let);
                    if (var.ChangesRetainedStaticContext())
                    {
                        let.SetRetainedStaticContext(MakeRetainedStaticContext());
                    }
                }
            }
            else if (node is StyleElement snode)
            {
                if (snode.Fingerprint is StandardNames.XslOnEmpty or StandardNames.XslOnNonEmpty)
                {
                    containsSpecials = true;
                }
                Expression? child;
                if (snode.ValidationError is not null && snode is not AbsentExtensionElement)
                {
                    child = snode.ReportingCircumstances == OnFailure.ReportIfInstantiated
                        ? new ErrorExpression(snode.ValidationError)
                        : FallbackProcessing(compilation, decl, snode);
                }
                else
                {
                    child = snode.Compile(compilation, decl);
                    if (child is not null)
                    {
                        if (snode.ChangesRetainedStaticContext())
                        {
                            child.SetRetainedStaticContext(snode.MakeRetainedStaticContext());
                        }
                        SetInstructionLocation(snode, child);
                    }
                }
                if (child is not null)
                {
                    contents.Add(child);
                }
            }
        }
        var block = containsSpecials ? new ConditionalBlock(contents) : Block.MakeBlock(contents);
        if (Loc.IsUnknown(block.Location))
        {
            block.SetLocation(locationId);
        }
        if (block.LocalRetainedStaticContext is null)
        {
            block.SetRetainedStaticContext(MakeRetainedStaticContext());
        }
        return block;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "An instance method, as in the Java")]
    internal void CompileContentValueTemplate(TextImpl node, List<Expression> contents)
    {
        if (node is TextValueTemplateNode tvt)
        {
            var exp = tvt.ContentExpression!;
            exp.SetLocation(new Loc(node));
            contents.Add(exp);
        }
        else
        {
            var exp = new StringLiteral(node.UnicodeStringValue);
            exp.SetLocation(new Loc(node));
            contents.Add(exp);
        }
    }

    /// <summary>Gives a compiled instruction the location of its source element, if it has none.</summary>
    protected static void SetInstructionLocation(StyleElement source, Expression child)
    {
        if (Loc.IsUnknown(child.Location))
        {
            child.SetLocation(source.SaveLocation());
        }
    }

    internal Expression FallbackProcessing(Compilation exec, ComponentDeclaration decl, StyleElement instruction)
    {
        Expression? fallback = null;
        foreach (var child in Children())
        {
            if (child is XSLFallback fb)
            {
                var b = fb.CompileSequenceConstructor(exec, decl, true);
                if (fallback is null)
                {
                    fallback = b;
                }
                else
                {
                    fallback = Block.MakeBlock([fallback, b]);
                    fallback.SetLocation(AllocateLocation());
                }
            }
        }
        return fallback ?? new ErrorExpression(instruction.ValidationError!);
    }

    /// <summary>This element's location, made once.</summary>
    protected internal ILocation AllocateLocation() => _savedLocation ??= new Loc(this);

    /// <summary>The sort keys of this element's <c>xsl:sort</c> children, or null if it has none.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    internal SortKeyDefinitionList? MakeSortKeys(Compilation compilation, ComponentDeclaration decl)
    {
        var numberOfSortKeys = 0;
        foreach (var childNode in Children())
        {
            if (childNode is not XSLSortOrMergeKey child)
            {
                continue;
            }
            child.Compile(compilation, decl);
            if (child is XSLSort sort && numberOfSortKeys != 0 && sort.Stable is not null)
            {
                CompileError("stable attribute may appear only on the first xsl:sort element", "XTSE1017");
            }
            numberOfSortKeys++;
        }
        if (numberOfSortKeys == 0)
        {
            return null;
        }
        var keys = new SortKeyDefinition[numberOfSortKeys];
        var k = 0;
        foreach (var childNode in Children())
        {
            if (childNode is not XSLSortOrMergeKey child)
            {
                continue;
            }
            keys[k++] = (SortKeyDefinition)child.SortKeyDefinition.Simplify();
        }
        return new SortKeyDefinitionList(keys);
    }

    internal StructuredQName[] GetUsedAttributeSets(string use)
    {
        var nameList = new List<StructuredQName>(4);
        foreach (var asetname in Tokens(use))
        {
            nameList.Add(MakeQName(asetname, "XTSE0710", "use-attribute-sets"));
        }
        return nameList.ToArray();
    }

    internal Visibility InterpretVisibilityValue(string s, string flags)
    {
        foreach (Visibility v in Enum.GetValues(typeof(Visibility)))
        {
            var name = v.ToString().ToLowerInvariant();
            if (name == s &&
                (flags.IndexOf('h') >= 0 || s != "hidden") &&
                (flags.IndexOf('a') >= 0 || s != "absent"))
            {
                return v;
            }
        }
        InvalidAttribute("visibility", "public|final|private|abstract" +
                                       (flags.IndexOf('h') >= 0 ? "|hidden" : "") +
                                       (flags.IndexOf('a') >= 0 ? "|absent" : ""));
        return Visibility.Undefined;
    }

    /// <summary>Compiles this element's <c>xsl:with-param</c> children, tunnel or not.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public IReadOnlyList<WithParam> GetWithParamInstructions(Expression parent, Compilation compilation,
        ComponentDeclaration decl, bool tunnel)
    {
        var list = new List<WithParam>();
        foreach (var child in Children())
        {
            if (child is XSLWithParam wp && wp.SourceBinding.HasProperty(SourceBinding.BindingProperty.Tunnel) == tunnel)
            {
                var p = wp.CompileWithParam(parent, compilation, decl);
                if (wp.Parent is XSLNextIteration nextIteration && wp.HasChildNodes)
                {
                    // Type-check against the declared type of the xsl:param, unless this was done earlier
                    var required = nextIteration.GetDeclaredParamType(wp.SourceBinding.VariableQName);
                    wp.CheckAgainstRequiredType(required);
                    p.SelectOperand.ChildExpression = wp.SourceBinding.SelectExpression!;
                }
                list.Add(p);
            }
        }
        return list.Count == 0 ? WithParam.EmptyArray : list;
    }

    /// <summary>Reports a static error in this element.</summary>
    public void CompileError(IXmlProcessingError error)
    {
        XmlProcessingIncident.MaybeSetHostLanguage(error, HostLanguage.XSLT);
        if (error.Location is null || ReferenceEquals(error.Location, Loc.None) ||
            ((error.Location is Loc || error.Location is Expression) && this is not IStylesheetComponent))
        {
            XmlProcessingIncident.MaybeSetLocation(error, this);
        }
        Compilation.ReportError(error);
    }

    /// <summary>Reports a static error in this element.</summary>
    public void CompileError(XPathException err)
    {
        if (err.Location is null)
        {
            err.SetLocation(this);
        }
        var se = new XmlProcessingIncident(err.Message, err.ShowErrorCode(), err.Location!)
        {
            HostLanguage = HostLanguage.XSLT,
            FailingExpression = err.FailingExpression,
        };
        CompileError(se);
    }

    /// <summary>Reports a static error XTSE0010 in this element.</summary>
    public void CompileError(string message) => CompileError(message, "XTSE0010");

    /// <summary>Reports a static error in this element.</summary>
    public void CompileError(string message, StructuredQName errorCode)
    {
        var error = new XmlProcessingIncident(message, errorCode.EQName, this) { HostLanguage = HostLanguage.XSLT };
        CompileError(error);
    }

    /// <summary>Reports a static error in this element.</summary>
    public void CompileError(string message, string errorCode) => CompileError(new XPathException(message, errorCode, this));

    /// <summary>Reports a static error at a location.</summary>
    public void CompileError(string message, string errorCode, ILocation loc) =>
        CompileError(new XPathException(message, errorCode, loc));

    /// <summary>Reports a static error in an attribute (given by its Clark name) of this element.</summary>
    public void CompileErrorInAttribute(string message, string errorCode, string attributeName)
    {
        var att = StructuredQName.FromClarkName(attributeName);
        CompileError(new XPathException(message, errorCode, new AttributeLocation(this, att)));
    }

    /// <summary>Reports a static error in an attribute (given by its Clark name) of this element.</summary>
    public void CompileErrorInAttribute(XPathException ex, string attributeName)
    {
        var att = StructuredQName.FromClarkName(attributeName);
        CompileError(ex.WithLocation(new AttributeLocation(this, att)));
    }

    /// <summary>Reports an attribute value that isn't one of those allowed (XTSE0020).</summary>
    protected internal void InvalidAttribute(string attributeName, string allowedValues) =>
        CompileErrorInAttribute("Attribute " + DisplayName + "/@" + attributeName + " must be " + allowedValues,
            "XTSE0020", attributeName);

    /// <summary>
    /// Checks that an XSLT 4.0 attribute may be used: in XSLT 3.0 it is an error, or, in
    /// forwards-compatible mode, ignored with a warning (and false is returned).
    /// </summary>
    protected internal bool RequireXslt40Attribute(string attributeName)
    {
        if (Compilation.CompilerInfo.XsltVersion != 40)
        {
            if (ForwardsCompatibleModeIsEnabled())
            {
                CompileWarning("Attribute " + DisplayName + "/@" + attributeName + " is ignored in forwards compatibility mode " +
                               "(running an XSLT 3.0 processor against an XSLT 4.0 stylesheet)", "XTSE0090");
                return false;
            }
            CompileErrorInAttribute("Attribute " + DisplayName + "/@" + attributeName + " is allowed only if XSLT 4.0 is enabled",
                "XTSE0020", attributeName);
        }
        return true;
    }

    /// <summary>Reports an XSLT 4.0 element used without XSLT 4.0 (XTSE0010).</summary>
    protected void RequireXslt40Element()
    {
        if (Compilation.CompilerInfo.XsltVersion != 40)
        {
            CompileError("Element " + DisplayName + " is allowed only if XSLT 4.0 is enabled", "XTSE0010");
        }
    }

    internal void UndeclaredNamespaceError(string prefix, string? errorCode, string attributeName) =>
        CompileErrorInAttribute("Undeclared namespace prefix " + Err.Wrap(prefix), errorCode ?? "XTSE0280", attributeName);

    /// <summary>Reports a warning in this element.</summary>
    public void CompileWarning(string message, StructuredQName errorCode) =>
        Compilation.ReportWarning(message, errorCode.EQName, this);

    /// <summary>Reports a warning in this element.</summary>
    public void CompileWarning(string message, string errorCode) => Compilation.ReportWarning(message, errorCode, this);

    /// <summary>Reports a warning at a location (this element's, if null).</summary>
    public void IssueWarning(string message, string errorCode, ILocation? locator) =>
        Compilation.ReportWarning(message, errorCode, locator ?? this);

    /// <summary>Reports a warning in this element.</summary>
    public void IssueWarning(string message, string errorCode) => Compilation.ReportWarning(message, errorCode, this);

    /// <summary>Whether this element is top-level: a child of the module's root element.</summary>
    public bool IsTopLevel => Parent is XSLModuleRoot;

    internal bool IsConstructingComplexContent()
    {
        if (!IsInstruction)
        {
            return false;
        }
        INodeInfo? parent = Parent;
        while (true)
        {
            if (!(parent is StyleElement se && se.IsInstruction))
            {
                return false;
            }
            if (parent is XSLGeneralVariable gv)
            {
                return gv.GetAttributeValue(NamespaceUri.Null, "as") is null;
            }
            if (parent is XSLElement or LiteralResultElement or XSLDocument or XSLCopy)
            {
                return true;
            }
            parent = (INodeInfo?)parent.Parent;
        }
    }

    /// <summary>The binding of a variable this element declares, or null.</summary>
    public virtual SourceBinding? GetBindingInformation(StructuredQName name) => null;

    /// <summary>
    /// Finds the declaration of a variable referenced in this element: a local variable or
    /// parameter in scope, else a global one; null if there is none.
    /// </summary>
    public SourceBinding? BindVariable(StructuredQName variableName, StructuredQName? attributeName)
    {
        var decl = BindLocalVariable(variableName, attributeName);
        if (decl is not null)
        {
            return decl;
        }
        var binding = PrincipalStylesheetModule.GetGlobalVariableBinding(variableName);
        if (binding is null ||
            (Navigator.IsAncestorOrSelf(binding.SourceElement, this) && PackageData.HostLanguageVersion < 40))
        {
            return null;
        }
        return binding;
    }

    /// <summary>Finds the declaration of a local variable or parameter in scope here, or null.</summary>
    public SourceBinding? BindLocalVariable(StructuredQName variableName, StructuredQName? attributeName)
    {
        INodeInfo? curr = this;
        INodeInfo? prev = this;
        var implicitBinding = HasImplicitBinding(variableName, attributeName);
        if (implicitBinding is not null)
        {
            return implicitBinding;
        }
        if (IsTopLevel)
        {
            return null;
        }
        while (curr is StyleElement se && !se.SeesAvuncularVariables())
        {
            curr = (INodeInfo?)curr.Parent;
        }
        var preceding = curr!.IteratePrecedingSiblingAxis(null);
        while (true)
        {
            curr = (INodeInfo?)preceding.Next();
            while (curr is null)
            {
                curr = (INodeInfo?)prev!.Parent;
                if (curr is StyleElement cse)
                {
                    implicitBinding = cse.HasImplicitBinding(variableName, null);
                    if (implicitBinding is not null)
                    {
                        return implicitBinding;
                    }
                }
                while (curr is StyleElement se2 && !se2.SeesAvuncularVariables())
                {
                    curr = (INodeInfo?)curr.Parent;
                }
                prev = curr;
                if (curr!.Parent is XSLModuleRoot)
                {
                    break;
                }
                preceding = curr.IteratePrecedingSiblingAxis(null);
                curr = (INodeInfo?)preceding.Next();
            }
            if (curr.Parent is XSLModuleRoot)
            {
                break;
            }
            if (curr is XSLGeneralVariable gv)
            {
                var sourceBinding = gv.GetBindingInformation(variableName);
                if (sourceBinding is not null)
                {
                    return sourceBinding;
                }
            }
        }
        return null;
    }

    /// <summary>Whether variables declared by the preceding siblings of ancestors are in scope in this element's content.</summary>
    protected internal virtual bool SeesAvuncularVariables() => true;

    /// <summary>A variable this element binds implicitly (such as a function's parameter), or null.</summary>
    protected internal virtual SourceBinding? HasImplicitBinding(StructuredQName variableName, StructuredQName? attributeName) => null;

    /// <summary>The name of the object this element declares (a template, function, mode and so on), or null.</summary>
    public virtual StructuredQName? ObjectName
    {
        get => _objectName;
        set => _objectName = value;
    }

    /// <summary>The Clark names of this element's attributes.</summary>
    public IEnumerable<string> Properties
    {
        get
        {
            var list = new List<string>(10);
            foreach (var att in Attributes())
            {
                list.Add(att.NodeName.StructuredQName.ClarkName);
            }
            return list;
        }
    }

    internal bool IsActionCompleted(int action) => (_actionsCompleted & action) != 0;

    internal void SetActionCompleted(int action) => _actionsCompleted |= action;

    private static string Str(int i) => i.ToString(CultureInfo.InvariantCulture);
}
