// Ported from net/sf/saxon/sxpath/IndependentContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Sxpath;

/// <summary>
/// A static context for an XPath expression that stands alone, outside XSLT or XQuery: its
/// namespaces, variables and context item type are set through this object.
/// </summary>
/// <remarks>
/// Not ported: imported schemas (Saxon-HE has none).
/// </remarks>
internal class IndependentContext : AbstractStaticContext, INamespaceResolver
{
    private readonly Dictionary<string, NamespaceUri> _namespaces = new(10);
    private readonly Dictionary<StructuredQName, XPathVariable> _variables = new(20);
    private INamespaceResolver? _externalResolver;
    private SequenceType _requiredContextValueType = SequenceType.SingleItem;
    private RetainedStaticContext? _retainedStaticContext;
    private OptimizerOptions _optimizerOptions;

    /// <summary>Creates a context with a new configuration.</summary>
    public IndependentContext()
        : this(new Configuration())
    {
    }

    /// <summary>Creates a context for XPath 3.1.</summary>
    /// <param name="config">The configuration.</param>
    public IndependentContext(Configuration config)
        : this(config, 31)
    {
    }

    /// <summary>Creates a context.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="version">The XPath version, such as 31.</param>
    public IndependentContext(Configuration config, int version)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        SetConfiguration(config);
        ClearNamespaces();
        XPathLanguageLevel = version;
        SetDefaultFunctionLibrary(version);
        UsingDefaultFunctionLibrary = true;
        DefaultCollationName = config.DefaultCollationName;
        _optimizerOptions = config.OptimizerOptions;
        var pd = new PackageData(config);
        pd.SetHostLanguage(HostLanguage.XPATH, version);
        pd.IsSchemaAware = false;
        PackageData = pd;
    }

    /// <summary>Creates a copy of a context, without its variables.</summary>
    /// <param name="ic">The context to copy.</param>
    public IndependentContext(IndependentContext ic)
        : this((ic ?? throw new ArgumentNullException(nameof(ic))).Configuration, ic.XPathVersion)
    {
        PackageData = ic.PackageData;
        BaseUri = ic.StaticBaseUri;
        ContainingLocation = ic.ContainingLocation;
        DefaultElementNamespace = ic.DefaultElementNamespace;
        DefaultFunctionNamespace = ic.DefaultFunctionNamespace;
        IsInBackwardsCompatibleMode = ic.IsInBackwardsCompatibleMode;
        _namespaces = new Dictionary<string, NamespaceUri>(ic._namespaces);
        _variables = new Dictionary<StructuredQName, XPathVariable>(10);
        SetFunctionLibrary((FunctionLibraryList)((FunctionLibraryList)ic.FunctionLibrary).Copy());
        DefaultCollationName = ic.DefaultCollationName;
        _externalResolver = ic._externalResolver;
        IsAllowUndeclaredVariables = ic.IsAllowUndeclaredVariables;
        UnprefixedElementMatchingPolicy = ic.UnprefixedElementMatchingPolicy;
        _requiredContextValueType = ic._requiredContextValueType;
        Executable = ic.Executable;
        _optimizerOptions = ic.OptimizerOptions;
        _retainedStaticContext = null;
        IsContextItemParentless = ic.IsContextItemParentless;
    }

    /// <inheritdoc/>
    public override RetainedStaticContext MakeRetainedStaticContext() =>
        _retainedStaticContext ??= new RetainedStaticContext(this);

    /// <summary>Declares a namespace; the empty prefix sets the default element namespace.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    public void DeclareNamespace(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix), "Null prefix supplied to DeclareNamespace()");
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri), "Null namespace URI supplied to DeclareNamespace()");
        }
        if (prefix.Length == 0)
        {
            DefaultElementNamespace = uri;
        }
        else
        {
            _namespaces[prefix] = uri;
        }
    }

    /// <inheritdoc/>
    public override NamespaceUri DefaultElementNamespace
    {
        get => base.DefaultElementNamespace;
        set
        {
            var uri = value ?? NamespaceUri.Null;
            base.DefaultElementNamespace = uri;
            _namespaces[""] = uri;
        }
    }

    /// <summary>Removes all namespaces except the standard ones: xml, xsl, saxon and xs.</summary>
    public void ClearNamespaces()
    {
        _namespaces.Clear();
        DeclareNamespace("xml", NamespaceUri.Xml);
        DeclareNamespace("xsl", NamespaceUri.Xslt);
        DeclareNamespace("saxon", NamespaceUri.Saxon);
        DeclareNamespace("xs", NamespaceUri.Schema);
        DeclareNamespace("", NamespaceUri.Null);
    }

    /// <summary>Removes all namespaces except xml.</summary>
    public void ClearAllNamespaces()
    {
        _namespaces.Clear();
        DeclareNamespace("xml", NamespaceUri.Xml);
        DeclareNamespace("", NamespaceUri.Null);
    }

    /// <summary>Declares the in-scope namespaces of a node (or of its parent, for a node that isn't an element).</summary>
    /// <param name="node">The node.</param>
    public void SetNamespaces(INodeInfo node)
    {
        _namespaces.Clear();
        _externalResolver = null;
        INodeInfo? n = node ?? throw new ArgumentNullException(nameof(node));
        var kind = n.NodeKind;
        if (kind is SaxonType.Attribute or SaxonType.Text or SaxonType.Comment or SaxonType.ProcessingInstruction or SaxonType.Namespace)
        {
            n = (INodeInfo?)n.Parent;
        }
        if (n is null)
        {
            return;
        }
        var iter = n.IterateNamespaceAxis(AnyGNode.Instance);
        while (iter.Next() is INodeInfo ns)
        {
            var prefix = ns.LocalPart;
            if (prefix.Length == 0)
            {
                DefaultElementNamespace = NamespaceUri.Of(ns.StringValue);
            }
            else
            {
                DeclareNamespace(prefix, NamespaceUri.Of(ns.StringValue));
            }
        }
    }

    /// <summary>Uses another resolver for namespaces instead of the ones declared here.</summary>
    /// <param name="resolver">The resolver.</param>
    public void SetNamespaceResolver(INamespaceResolver resolver) => _externalResolver = resolver;

    /// <summary>Whether a reference to an undeclared variable declares it.</summary>
    public bool IsAllowUndeclaredVariables { get; set; }

    /// <summary>Declares a variable, or returns the one already declared with the name.</summary>
    /// <param name="qname">The name.</param>
    /// <returns>The variable.</returns>
    public XPathVariable DeclareVariable(QNameValue qname) =>
        DeclareVariable((qname ?? throw new ArgumentNullException(nameof(qname))).StructuredQName);

    /// <summary>Declares a variable, or returns the one already declared with the name.</summary>
    /// <param name="namespaceUri">The name's namespace, or null for none.</param>
    /// <param name="localName">The local name.</param>
    /// <returns>The variable.</returns>
    public XPathVariable DeclareVariable(NamespaceUri? namespaceUri, string localName) =>
        DeclareVariable(new StructuredQName("", namespaceUri ?? NamespaceUri.Null, localName));

    /// <summary>Declares a variable, or returns the one already declared with the name.</summary>
    /// <param name="qName">The name.</param>
    /// <returns>The variable.</returns>
    public XPathVariable DeclareVariable(StructuredQName qName)
    {
        if (qName is null)
        {
            throw new ArgumentNullException(nameof(qName));
        }
        if (_variables.TryGetValue(qName, out var v))
        {
            return v;
        }
        v = XPathVariable.Make(qName);
        v.SlotNumber = _variables.Count;
        _variables[qName] = v;
        return v;
    }

    /// <summary>The declared variables.</summary>
    public IEnumerable<XPathVariable> ExternalVariables => _variables.Values;

    /// <summary>The variable declared with a name, or null.</summary>
    /// <param name="qName">The name.</param>
    public XPathVariable? GetExternalVariable(StructuredQName qName) =>
        _variables.TryGetValue(qName, out var v) ? v : null;

    /// <summary>The slot of the variable declared with a name, or -1.</summary>
    /// <param name="qname">The name.</param>
    public int GetSlotNumber(QNameValue qname) =>
        _variables.TryGetValue((qname ?? throw new ArgumentNullException(nameof(qname))).StructuredQName, out var v)
            ? v.LocalSlotNumber
            : -1;

    /// <inheritdoc/>
    public override INamespaceResolver NamespaceResolver => _externalResolver ?? this;

    /// <inheritdoc/>
    public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (_externalResolver is not null)
        {
            return _externalResolver.GetUriForPrefix(prefix, useDefault);
        }
        if (prefix.Length == 0)
        {
            return useDefault ? DefaultElementNamespace : NamespaceUri.Null;
        }
        // The Java looks first in the 4.0 prolog namespaces, which are always empty in Saxon-HE.
        return _namespaces.TryGetValue(prefix, out var uri) ? uri : null;
    }

    /// <inheritdoc/>
    public IEnumerable<string> Prefixes() => _externalResolver is not null ? _externalResolver.Prefixes() : _namespaces.Keys;

    /// <inheritdoc/>
    /// <exception cref="XPathException">The variable isn't declared (<c>XPST0008</c>).</exception>
    public override Expression BindVariable(StructuredQName qName)
    {
        if (qName is null)
        {
            throw new ArgumentNullException(nameof(qName));
        }
        if (_variables.TryGetValue(qName, out var v))
        {
            return new LocalVariableReference(v);
        }
        if (IsAllowUndeclaredVariables)
        {
            return new LocalVariableReference(DeclareVariable(qName));
        }
        throw new XPathException("Undeclared variable in XPath expression: $" + qName.ClarkName, "XPST0008");
    }

    /// <summary>A slot manager for the declared variables, in slot order.</summary>
    public SlotManager GetStackFrameMap()
    {
        var map = new SlotManager();
        var va = new XPathVariable[_variables.Count];
        foreach (var v in _variables.Values)
        {
            va[v.LocalSlotNumber] = v;
        }
        foreach (var v in va)
        {
            map.AllocateSlotNumber(v.VariableQName, v);
        }
        return map;
    }

    /// <summary>The declared variables.</summary>
    public ICollection<XPathVariable> DeclaredVariables => _variables.Values;

    /// <summary>Sets the required type of the context item.</summary>
    /// <param name="type">The type.</param>
    public void SetRequiredContextItemType(IItemType type) =>
        _requiredContextValueType = SequenceType.MakeSequenceType(type, StaticProperty.ExactlyOne);

    /// <summary>Sets the required type of the context value.</summary>
    /// <param name="type">The type.</param>
    public void SetRequiredContextValueType(SequenceType type) => _requiredContextValueType = type;

    /// <inheritdoc/>
    public override IItemType RequiredContextItemType => _requiredContextValueType.PrimaryType;

    /// <inheritdoc/>
    public override SequenceType RequiredContextValueType => _requiredContextValueType;

    /// <inheritdoc/>
    public override OptimizerOptions OptimizerOptions => _optimizerOptions;

    /// <summary>Sets the optimizer options.</summary>
    /// <param name="options">The options.</param>
    public void SetOptimizerOptions(OptimizerOptions options) => _optimizerOptions = options;

    /// <summary>The executable, if any.</summary>
    public Executable? Executable { get; set; }

    /// <summary>The column number: -1, as there is none.</summary>
    public static int ColumnNumber => -1;

    /// <summary>The public ID: null, as there is none.</summary>
    public static string? PublicId => null;

    /// <summary>The line number: -1, as there is none.</summary>
    public static int LineNumber => -1;

    /// <summary>Whether the context item is known to have no parent.</summary>
    public bool IsContextItemParentless { get; set; }
}
