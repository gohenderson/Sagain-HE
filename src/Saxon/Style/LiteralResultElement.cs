// Ported from net/sf/saxon/style/LiteralResultElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Style;

/// <summary>
/// A literal result element in a stylesheet: an element that isn't an XSLT instruction or an
/// extension instruction, and is copied to the result.
/// </summary>
internal class LiteralResultElement : StyleElement
{
    private StructuredQName[]? _attributeSets;
    private static readonly HashSet<int> StandardAttributes =
    [
        StandardNames.XslUseAttributeSets,
        StandardNames.XslDefaultCollation,
        StandardNames.XslDefaultMode,
        StandardNames.XslDefaultValidation,
        StandardNames.XslExtensionElementPrefixes,
        StandardNames.XslExcludeResultPrefixes,
        StandardNames.XslExpandText,
        StandardNames.XslVersion,
        StandardNames.XslXpathDefaultNamespace,
        StandardNames.XslSchemaRole,
        StandardNames.XslType,
        StandardNames.XslUseWhen,
        StandardNames.XslValidation,
    ];

    private INodeName? _resultNodeName;
    private INodeName[] _attributeNames = [];
    private Expression[] _attributeValues = [];
    private int _numberOfAttributes;
    private bool _toplevel;
    private NamespaceMap _retainedNamespaces = NamespaceMap.Empty;
    private ISchemaType? _schemaType;
    private int _validation = Validation.Strip;
    private bool _inheritNamespaces = true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    public override bool IsInXsltNamespace => false;

    /// <inheritdoc/>
    public override void ProcessStandardAttributes(NamespaceUri ns)
    {
        var processorVersion = Compilation.CompilerInfo.XsltVersion;
        if (Parent is DocumentImpl && processorVersion >= 40)
        {
            if (GetAttributeValue(ns, "version") is null)
            {
                Version = processorVersion;
            }
            else
            {
                ProcessVersionAttribute(ns);
            }
            if (Version >= 40 && GetAttributeValue(ns, "expand-text") is null)
            {
                ExpandText = true;
            }
            else
            {
                ProcessExpandTextAttribute(ns);
            }
            ProcessExtensionElementAttribute(ns);
            ProcessExcludedNamespaces(ns);
            ProcessDefaultXPathNamespaceAttribute(ns);
            ProcessDefaultValidationAttribute(ns);
        }
        else
        {
            base.ProcessStandardAttributes(ns);
        }
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        var atts = Attributes();
        var num = atts.Count;
        if (num == 0)
        {
            _numberOfAttributes = 0;
        }
        else
        {
            _attributeNames = new INodeName[num];
            _attributeValues = new Expression[num];
            _numberOfAttributes = 0;
            foreach (var att in atts)
            {
                var name = att.NodeName;
                var fp = name.Fingerprint;
                var attUri = name.NamespaceUri;
                if (attUri.Equals(NamespaceUri.Xslt))
                {
                    if (!StandardAttributes.Contains(fp))
                    {
                        if (fp == StandardNames.XslInheritNamespaces)
                        {
                            _inheritNamespaces = ProcessBooleanAttribute("xsl:inherit-namespaces", att.Value);
                        }
                        else if (!ForwardsCompatibleModeIsEnabled())
                        {
                            CompileError("Unknown XSLT attribute " +
                                         Err.Wrap(name.DisplayName, Err.Attribute), "XTSE0805");
                        }
                    }
                }
                else
                {
                    _attributeNames[_numberOfAttributes] = name;
                    _attributeValues[_numberOfAttributes] = MakeAttributeValueTemplate(att.Value, att);
                    _numberOfAttributes++;
                }
            }
            if (_numberOfAttributes < _attributeNames.Length)
            {
                Array.Resize(ref _attributeNames, _numberOfAttributes);
                Array.Resize(ref _attributeValues, _numberOfAttributes);
            }
        }
        _resultNodeName = NodeName;
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _toplevel = Parent is XSLStylesheet;
        _resultNodeName = NodeName;
        if (_toplevel)
        {
            if (NamespaceUri.IsEmpty)
            {
                CompileError("Top level elements must have a non-null namespace URI", "XTSE0130");
            }
            return;
        }
        _retainedNamespaces = AllNamespaces!;
        var sheet = PrincipalStylesheetModule;
        if (sheet.HasNamespaceAliases)
        {
            var aliasedNamespaces = _retainedNamespaces;
            foreach (var nb in _retainedNamespaces)
            {
                var suri = nb.NamespaceUri;
                var ncode = sheet.GetNamespaceAlias(suri);
                if (ncode is not null && !ncode.NamespaceUri.Equals(suri))
                {
                    aliasedNamespaces = aliasedNamespaces.Remove(nb.Prefix);
                    if (!ncode.NamespaceUri.IsEmpty)
                    {
                        aliasedNamespaces = aliasedNamespaces.Put(ncode.Prefix, ncode.NamespaceUri);
                    }
                }
            }
            _retainedNamespaces = aliasedNamespaces;
            var elementUri = NamespaceUri;
            var elementAlias = sheet.GetNamespaceAlias(elementUri);
            if (elementAlias is not null && !elementAlias.NamespaceUri.Equals(elementUri))
            {
                _resultNodeName = new FingerprintedQName(elementAlias.Prefix, elementAlias.NamespaceUri, LocalPart);
            }
        }
        var useAttSets = GetAttributeValue(NamespaceUri.Xslt, "use-attribute-sets");
        if (useAttSets is not null)
        {
            _attributeSets = GetUsedAttributeSets(useAttSets);
        }
        _validation = GetDefaultValidation();
        var type = GetAttributeValue(NamespaceUri.Xslt, "type");
        if (type is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The xsl:type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _schemaType = GetSchemaType(type);
            _validation = Validation.ByType;
        }
        var validate = GetAttributeValue(NamespaceUri.Xslt, "validation");
        if (validate is not null)
        {
            _validation = ValidateValidationAttribute(validate);
            if (_schemaType is not null)
            {
                CompileError("The attributes xsl:type and xsl:validation are mutually exclusive", "XTSE1505");
            }
        }
        if (_numberOfAttributes > 0)
        {
            var changed = false;
            for (var i = 0; i < _numberOfAttributes; i++)
            {
                var anameCode = _attributeNames[i];
                var alias = anameCode;
                var attUri = anameCode.NamespaceUri;
                if (!attUri.IsEmpty)
                {
                    var newBinding = sheet.GetNamespaceAlias(attUri);
                    if (newBinding is not null && !newBinding.NamespaceUri.Equals(attUri))
                    {
                        alias = new FingerprintedQName(newBinding.Prefix, newBinding.NamespaceUri, anameCode.LocalPart);
                        changed = true;
                    }
                }
                _attributeNames[i] = alias;
                _attributeValues[i] = TypeCheck(alias.DisplayName, _attributeValues[i])!;
            }
            if (changed && _numberOfAttributes > 1)
            {
                var names = new HashSet<int>();
                for (var i = 0; i < _numberOfAttributes; i++)
                {
                    var fp = _attributeNames[i].ObtainFingerprint(NamePool);
                    if (!names.Add(fp))
                    {
                        CompileError("As a result of namespace aliasing, two attributes have the same expanded name", "XTSE0813");
                    }
                }
            }
        }
        var afterExclusions = _retainedNamespaces;
        foreach (var nb in _retainedNamespaces)
        {
            var uri = nb.NamespaceUri;
            if (IsExcludedNamespace(uri) && !sheet.IsAliasResultNamespace(uri))
            {
                afterExclusions = afterExclusions.Remove(nb.Prefix);
            }
        }
        _retainedNamespaces = afterExclusions;
    }

    /// <inheritdoc/>
    protected override void ValidateChildren(ComponentDeclaration? decl, bool excludeStylesheet)
    {
        if (!_toplevel)
        {
            base.ValidateChildren(decl, excludeStylesheet);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_toplevel)
        {
            return null;
        }
        var inst = new FixedElement(_resultNodeName!, _retainedNamespaces, _inheritNamespaces, true, _schemaType, _validation);
        inst.SetLocation(AllocateLocation());
        var content = CompileSequenceConstructor(compilation, decl, true);
        if (_numberOfAttributes > 0)
        {
            for (var i = _attributeNames.Length - 1; i >= 0; i--)
            {
                var att = new FixedAttribute(_attributeNames[i], Validation.Strip, null);
                att.SetRetainedStaticContext(MakeRetainedStaticContext());
                att.Select = _attributeValues[i];
                att.SetLocation(AllocateLocation());
                if (content is null)
                {
                    content = att;
                }
                else
                {
                    content = Block.MakeBlock(att, content)!;
                    content.SetLocation(AllocateLocation());
                }
            }
        }
        if (_attributeSets is not null)
        {
            var use = UseAttributeSet.MakeUseAttributeSets(_attributeSets, this);
            if (content is null)
            {
                content = use;
            }
            else
            {
                content = Block.MakeBlock(use, content)!;
                content.SetLocation(AllocateLocation());
            }
        }
        content ??= Literal.MakeEmptySequence();
        inst.ContentExpression = content;
        inst.SetRetainedStaticContext(MakeRetainedStaticContext());
        inst.SetLocation(AllocateLocation());
        return inst;
    }

    /// <summary>
    /// Makes a simplified stylesheet (a literal result element as the outermost element) into
    /// a full one: <c>xsl:stylesheet</c> holding one template rule whose body is the element.
    /// </summary>
    /// <param name="top">The outermost element of the simplified stylesheet.</param>
    /// <param name="topLevel">Whether this is the principal stylesheet module.</param>
    /// <returns>The new stylesheet's document node.</returns>
    /// <exception cref="XPathException">The element isn't a simplified stylesheet (XTSE0150).</exception>
    public static DocumentImpl MakeStylesheet(StyleElement top, bool topLevel)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        var processorVersion = top.Compilation.CompilerInfo.XsltVersion;
        var nodeFactory = top.Compilation.GetStyleNodeFactory(topLevel);
        if (!top.IsInScopeNamespace(NamespaceUri.Xslt) && processorVersion < 40)
        {
            var message = top.LocalPart is "stylesheet" or "transform"
                ? "Namespace for stylesheet element should be " + NamespaceConstant.Xslt
                : "The supplied file does not appear to be a stylesheet";
            var err = new XPathException(message)
                .WithLocation(top.AllocateLocation())
                .WithErrorCode("XTSE0150")
                .AsStaticError();
            top.CompileError(err);
            throw err;
        }
        var version = top.GetAttributeValue(NamespaceUri.Xslt, "version");
        if (version is null && processorVersion < 40)
        {
            var err = new XPathException("Simplified stylesheet: xsl:version attribute is missing")
                .WithErrorCode("XTSE0150")
                .AsStaticError()
                .WithLocation(top.AllocateLocation());
            top.CompileError(err);
            throw err;
        }
        try
        {
            var oldRoot = (DocumentImpl)top.Root!;
            var builder = new LinkedTreeBuilder(top.Configuration.MakePipelineConfiguration(), Durability.Lasting)
            {
                NodeFactory = nodeFactory,
                SystemId = top.SystemId,
            };
            builder.Open();
            builder.StartDocument(ReceiverOption.None);
            ILocation loc = Loc.None;
            var map = top.AllNamespaces!.Put("xsl", NamespaceUri.Xslt);
            IAttributeMap atts = EmptyAttributeMap.Instance;
            atts = atts.Put(new AttributeInfo(new NoNamespaceName("version"), BuiltInAtomicType.UntypedAtomic,
                version ?? "4.0", loc, ReceiverOption.None));
            if (processorVersion >= 40 && top.GetAttributeValue(NamespaceUri.Xslt, "expand-text") is null)
            {
                atts = atts.Put(new AttributeInfo(new NoNamespaceName("expand-text"), BuiltInAtomicType.UntypedAtomic,
                    "yes", loc, ReceiverOption.None));
            }
            builder.StartElement(new CodedName(StandardNames.XslStylesheet, "xsl", top.NamePool), Untyped.Instance,
                atts, map, loc, ReceiverOption.None);
            atts = EmptyAttributeMap.Instance;
            var match = processorVersion < 40 ? "/" : ".";
            atts = atts.Put(new AttributeInfo(new NoNamespaceName("match"), BuiltInAtomicType.UntypedAtomic, match, loc, ReceiverOption.None));
            builder.StartElement(new CodedName(StandardNames.XslTemplate, "xsl", top.NamePool), Untyped.Instance,
                atts, map, loc, ReceiverOption.None);
            builder.GraftElement(top);
            builder.EndElement();
            builder.EndElement();
            builder.EndDocument();
            builder.Close();
            var newRoot = (DocumentImpl)builder.CurrentRoot!;
            newRoot.GraftLocationMap(oldRoot);
            return newRoot;
        }
        catch (XPathException err)
        {
            throw err.WithLocation(top.AllocateLocation());
        }
    }

    /// <summary>The element's name.</summary>
    public override StructuredQName? ObjectName
    {
        get => QName;
        set => base.ObjectName = value;
    }
}
