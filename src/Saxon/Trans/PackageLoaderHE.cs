// Ported from net/sf/saxon/trans/PackageLoaderHE.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Api;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Expr.Accum;
using Saxon.Expr.Flwor;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Functions;
using Saxon.Functions.Hof;
using Saxon.Functions.Registry;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.JNode;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Pattern.NodeTest;
using Saxon.Pattern.QName;
using Saxon.Query;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Style;
using Saxon.Sxpath;
using Saxon.Trace;
using Saxon.Trans.Packages;
using Saxon.Trans.Rules;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;
using Saxon.Z;

namespace Saxon.Trans;

/// <summary>
/// Reads the XML exported form of a package (a SEF file) and rebuilds the package in memory.
/// </summary>
/// <remarks>
/// <para>Each kind of expression has a loader, keyed by the local name of its element in the export
/// namespace; patterns have their own set. As in Saxon-HE, features that need Saxon-PE or Saxon-EE
/// (schema awareness, Saxon's extension functions other than <c>saxon:apply</c>, Saxon's own
/// output properties, streaming, the EXPath binary and file functions) fail with a license
/// error.</para>
/// <para>Java bugs not kept (SAXON-BUGS.md): references to Saxon-HE's own vendor functions
/// (such as <c>saxon:dynamic-error-info</c>, which <c>$err:code</c> in <c>xsl:catch</c> becomes)
/// load; function references (<c>fnRef</c>) don't ask for a Saxon-PE license; and a self tail
/// call (<c>ufCall tailCall="self"</c>) stays one, so deep tail recursion doesn't fail.</para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Instance methods, as in the Java: the expression loaders call them on the loader, and Saxon-PE and EE subclass it.")]
internal partial class PackageLoaderHE : IPackageLoader
{
    private static readonly NestedIntegerValue Saxon9911 = new([9, 9, 1, 1]);

    private readonly Configuration _config;
    private readonly XPathParser _parser;
    private readonly ExecutableFunctionLibrary _overriding;
    private readonly ExecutableFunctionLibrary _underriding;
    private readonly Stack<RetainedStaticContext> _contextStack = new();
    private readonly Dictionary<string, Dictionary<int, ILocation>> _locationMap = [];
    private readonly Dictionary<int, Component> _componentIdMap = [];
    private readonly Dictionary<Component, string?> _externalReferences = [];
    private string? _relocatableBase;
    private NestedIntegerValue? _originalVersion;
    private UserFunction? _currentFunction;

    /// <summary>The packages being loaded, innermost on top.</summary>
    protected Stack<StylesheetPackage> PackStack { get; } = new();

    /// <summary>The component references to bind once a package is loaded, one list per
    /// package.</summary>
    public Stack<List<IComponentInvocation>> Fixups { get; } = new();

    /// <summary>Actions run once a package's components are all loaded.</summary>
    public List<Action> CompletionActions { get; } = [];

    /// <summary>All packages loaded so far, by key.</summary>
    public Dictionary<string, StylesheetPackage> AllPackages { get; } = [];

    /// <summary>The local variables in scope where an expression is being loaded.</summary>
    public Stack<ILocalBinding> LocalBindings { get; set; } = new();

    /// <summary>The functions loaded, by name.</summary>
    public Dictionary<SymbolicName, UserFunction> UserFunctions { get; } = [];

    /// <summary>Makes a loader.</summary>
    /// <param name="config">The configuration.</param>
    public PackageLoaderHE(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _overriding = new ExecutableFunctionLibrary(config);
        _underriding = new ExecutableFunctionLibrary(config);
        _parser = new XPathParser(new IndependentContext(config))
        {
            // the Java starts with a null resolver; the port's QNameParser needs one, and each
            // use sets the element's namespaces first
            QNameParser = new QNameParser(NamespaceMap.Empty).WithAcceptEQName(true, 40),
        };
    }

    /// <summary>Sets an instruction's accumulators once the package is loaded.</summary>
    /// <param name="loader">The loader.</param>
    /// <param name="inst">The instruction.</param>
    /// <param name="accumulatorNames">The accumulators' names, as EQNames separated by
    /// whitespace, or null.</param>
    public static void ProcessAccumulatorList(PackageLoaderHE loader, SourceDocument inst, string? accumulatorNames)
    {
        if (loader is null)
        {
            throw new ArgumentNullException(nameof(loader));
        }
        if (accumulatorNames is null)
        {
            return;
        }
        var accNameList = new List<StructuredQName>();
        foreach (var token in Tokens(accumulatorNames))
        {
            accNameList.Add(StructuredQName.FromEQName40(token));
        }
        var pack = loader.PackStack.Peek();
        loader.AddCompletionAction(() =>
        {
            var list = new HashSet<Accumulator>();
            foreach (var sn in accNameList)
            {
                foreach (var test in pack.AccumulatorRegistry!.AllAccumulators)
                {
                    if (sn.Equals(test.AccumulatorName))
                    {
                        list.Add(test);
                    }
                }
            }
            inst.Accumulators = list;
        });
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => _config;

    /// <summary>The package being loaded at the top level.</summary>
    public StylesheetPackage? TopLevelPackage { get; private set; }

    /// <summary>A loaded package, by key.</summary>
    /// <param name="key">The package's key.</param>
    public StylesheetPackage? GetPackage(string key) => AllPackages.TryGetValue(key, out var p) ? p : null;

    /// <summary>The packages being loaded, innermost on top.</summary>
    public Stack<StylesheetPackage> GetPackStack() => PackStack;

    /// <summary>The function being loaded.</summary>
    public UserFunction? CurrentFunction => _currentFunction;

    /// <summary>Adds an action to run once the package's components are all loaded.</summary>
    /// <param name="action">The action.</param>
    public void AddCompletionAction(Action action) => CompletionActions.Add(action);

    private void AddComponentFixup(IComponentInvocation invocation) => Fixups.Peek().Add(invocation);

    /// <inheritdoc/>
    public StylesheetPackage LoadPackage(Source source)
    {
        var filters = new List<CheckSumFilter>(1);
        var options = new ParseOptions()
            .WithSpaceStrippingRule(AllElementsSpaceStrippingRule.Instance)
            .WithSchemaValidationMode(Validation.Skip)
            .WithDtdValidationMode(Validation.Skip)
            .WithFilter(next =>
            {
                var filter = new CheckSumFilter(next) { CheckExistingChecksum = true };
                filters.Add(filter);
                return filter;
            });
        var doc = _config.BuildDocumentTree(source, options).RootNode;
        if (!filters[0].IsChecksumCorrect)
        {
            throw new XPathException("Package cannot be loaded: incorrect checksum", SaxonErrorCode.SXPK0002);
        }
        return LoadPackageDoc(doc);
    }

    /// <inheritdoc/>
    public StylesheetPackage LoadPackageDoc(INodeInfo doc)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        var pack = new StylesheetPackage(_config);
        pack.RuleManager = new RuleManager(pack);
        pack.CharacterMapIndex = new CharacterMapIndex();
        if (PackStack.Count == 0)
        {
            TopLevelPackage = pack;
        }
        PackStack.Push(pack);
        var packageElement = (INodeInfo?)doc.IterateChildAxis(NodeKindType.Element).Next()
            ?? throw new XPathException("Outermost element of XSLT export file must be 'package'", SaxonErrorCode.SXPK0002);
        if (packageElement.NamespaceUri != NamespaceUri.SaxonXsltExport)
        {
            throw new XPathException("Incorrect namespace for XSLT export file", SaxonErrorCode.SXPK0002);
        }
        if (packageElement.LocalPart != "package")
        {
            throw new XPathException("Outermost element of XSLT export file must be 'package'", SaxonErrorCode.SXPK0002);
        }
        var versionAtt = packageElement.GetAttributeValue(NamespaceUri.Null, "version");
        if (versionAtt is not null)
        {
            pack.SetHostLanguage(HostLanguage.XSLT, JavaParseInt(versionAtt));
        }
        // older SEF files don't have saxonVersion
        var saxonVersionAtt = packageElement.GetAttributeValue(NamespaceUri.Null, "saxonVersion") ?? "9.8.0.1";
        _originalVersion = NestedIntegerValue.Parse(saxonVersionAtt);
        // dmk, a Saxonica license key embedded in the file, means nothing to Saxon-HE

        LoadPackageElement(packageElement, pack);

        foreach (var entry in _externalReferences)
        {
            var comp = entry.Key;
            foreach (var token in Tokens(entry.Value ?? ""))
            {
                var target = JavaParseInt(token);
                if (!_componentIdMap.TryGetValue(target, out var targetComponent))
                {
                    throw new XPathException("Unresolved reference to component " + target, SaxonErrorCode.SXPK0005);
                }
                comp.ComponentBindings.Add(new ComponentBinding(targetComponent.Actor.SymbolicName, targetComponent));
            }
        }
        return pack;
    }

    /// <summary>Fails: a feature this file needs is a Saxon-PE one.</summary>
    /// <param name="name">The feature.</param>
    public void NeedsPELicense(string name) =>
        _config.CheckLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition, name, -1);

    /// <summary>Fails: a feature this file needs is a Saxon-EE one.</summary>
    /// <param name="name">The feature.</param>
    public void NeedsEELicense(string name) =>
        _config.CheckLicensedFeature(Configuration.LicenseFeature.EnterpriseXslt, name, -1);

    /// <summary>Loads a package element, and the packages it uses.</summary>
    /// <param name="packageElement">The package element.</param>
    /// <param name="pack">The package to fill in.</param>
    public void LoadPackageElement(INodeInfo packageElement, StylesheetPackage pack)
    {
        if (packageElement is null)
        {
            throw new ArgumentNullException(nameof(packageElement));
        }
        if (pack is null)
        {
            throw new ArgumentNullException(nameof(pack));
        }
        Fixups.Push([]);
        var packageName = packageElement.GetAttributeValue(NamespaceUri.Null, "name");
        var packageId = packageElement.GetAttributeValue(NamespaceUri.Null, "id");
        var packageKey = packageId ?? packageName; // 9.8 files have no id
        var relocatable = packageElement.GetAttributeValue(NamespaceUri.Null, "relocatable") == "true";
        if (packageName is not null)
        {
            pack.PackageName = packageName;
            AllPackages[packageKey!] = pack;
        }
        pack.PackageVersion = new PackageVersion(packageElement.GetAttributeValue(NamespaceUri.Null, "packageVersion")!);
        var xsltVersion = GetIntegerAttribute(packageElement, "version");
        pack.SetLanguageVersion(xsltVersion);
        pack.IsSchemaAware = packageElement.GetAttributeValue(NamespaceUri.Null, "schemaAware") == "1";
        if (pack.IsSchemaAware)
        {
            NeedsEELicense("schema-awareness");
        }
        var implicitAtt = packageElement.GetAttributeValue(NamespaceUri.Null, "implicit");
        // Files from before 9.9.1.2 are treated as implicit packages, so that a main template
        // with no visibility can still be the initial template.
        pack.IsImplicitPackage = implicitAtt is not null
            ? implicitAtt == "true"
            : _originalVersion!.CompareTo(Saxon9911) <= 0;
        pack.StripsTypeAnnotations = packageElement.GetAttributeValue(NamespaceUri.Null, "stripType") == "1";
        pack.KeyManager = new KeyManager(pack.Configuration, pack);
        pack.IsDeclaredModes = packageElement.GetAttributeValue(NamespaceUri.Null, "declaredModes") == "1";
        var usePacks = new List<INodeInfo>();
        foreach (var n in Children(packageElement))
        {
            if (n.LocalPart == "package")
            {
                usePacks.Add(n);
            }
        }
        foreach (var usePack in usePacks)
        {
            var subPack = new StylesheetPackage(_config);
            subPack.RuleManager = new RuleManager(pack);
            subPack.CharacterMapIndex = new CharacterMapIndex();
            PackStack.Push(subPack);
            LoadPackageElement(usePack, subPack);
            PackStack.Pop();
            pack.AddUsedPackage(subPack);
        }

        var functionLibrary = new FunctionLibraryList();
        var xpathVersion = xsltVersion <= 31 ? 31 : 40;
        xsltVersion = xsltVersion < 40 ? 30 : 40;
        functionLibrary.AddFunctionLibrary(_config.GetXsltFunctionSet(xsltVersion));
        AddVendorFunctionLibrary(functionLibrary, _config);
        functionLibrary.AddFunctionLibrary(MapFunctionSet.GetInstance(xpathVersion));
        functionLibrary.AddFunctionLibrary(ArrayFunctionSet.GetInstance(xpathVersion));
        functionLibrary.AddFunctionLibrary(MathFunctionSet.GetInstance(xpathVersion));
        functionLibrary.AddFunctionLibrary(new StylesheetFunctionLibrary(pack, true));
        functionLibrary.AddFunctionLibrary(new ConstructorFunctionLibrary(_config));
        functionLibrary.AddFunctionLibrary(new XQueryFunctionLibrary(_config));
        functionLibrary.AddFunctionLibrary(_config.IntegratedFunctionLibrary);
        // Configuration.addExtensionBinders does nothing in Saxon-HE
        functionLibrary.AddFunctionLibrary(new StylesheetFunctionLibrary(pack, false));
        pack.SetFunctionLibraryDetails(functionLibrary, _overriding, _underriding);

        var rsc = new RetainedStaticContext(_config, pack);
        if (relocatable)
        {
            // a relocatable package takes its base URI from where the SEF file is
            _relocatableBase = packageElement.BaseUri;
            rsc.StaticBaseUriString = _relocatableBase;
        }
        rsc.PackageData = pack;
        _contextStack.Push(rsc);
        LocalBindings = new Stack<ILocalBinding>();

        ReadGlobalContext(packageElement);
        ReadKeys(packageElement);
        ReadComponents(packageElement, false);
        INodeInfo? overridden = null;
        foreach (var n in ExportChildren(packageElement, "overridden"))
        {
            overridden = n;
            break;
        }
        if (overridden is not null)
        {
            ReadComponents(overridden, true);
        }
        ReadAccumulators(packageElement);
        ReadOutputProperties(packageElement);
        ReadCharacterMaps(packageElement);
        ReadSpaceStrippingRules(packageElement);
        ReadDecimalFormats(packageElement);
        ResolveFixups();
        Fixups.Pop();
        foreach (var a in new List<Action>(CompletionActions))
        {
            a();
        }

        var defaultModeName = GetQNameAttribute(packageElement, "defaultMode");
        pack.DefaultMode = defaultModeName ?? Mode.UnnamedModeName;
    }

    /// <summary>Adds the vendor function library: nothing in Saxon-HE.</summary>
    /// <param name="targetList">The list to add it to.</param>
    /// <param name="config">The configuration.</param>
    protected virtual void AddVendorFunctionLibrary(FunctionLibraryList targetList, Configuration config)
    {
    }

    // The element children of a node.
    private static IEnumerable<INodeInfo> Children(INodeInfo parent)
    {
        foreach (var n in parent.Children(NodeKindType.Element))
        {
            yield return n;
        }
    }

    // The element children of a node with a local name in the export namespace.
    private static IEnumerable<INodeInfo> ExportChildren(INodeInfo parent, string localName)
    {
        foreach (var n in Children(parent))
        {
            if (n.LocalPart == localName && n.NamespaceUri == NamespaceUri.SaxonXsltExport)
            {
                yield return n;
            }
        }
    }

    private void ReadGlobalContext(INodeInfo packageElement)
    {
        GlobalContextRequirement? req = null;
        foreach (var varElement in Children(packageElement))
        {
            if (varElement.LocalPart != "glob")
            {
                continue;
            }
            if (req is null)
            {
                req = new GlobalContextRequirement();
                PackStack.Peek().SetContextItemRequirements(req);
            }
            switch (varElement.GetAttributeValue(NamespaceUri.Null, "use"))
            {
                case "opt": req.ContextValueOptionality = Optionality.Optional; break;
                case "pro": req.ContextValueOptionality = Optionality.Prohibited; break;
                case "req": req.ContextValueOptionality = Optionality.Required; break;
            }
            var requiredType = ParseItemTypeAttribute(varElement, "type");
            if (requiredType is not null)
            {
                req.AddRequiredSequenceType(SequenceType.MakeSequenceType(requiredType, StaticProperty.ExactlyOne), true);
            }
        }
    }

    private void ReadKeys(INodeInfo packageElement)
    {
        var pack = PackStack.Peek();
        foreach (var keyElement in ExportChildren(packageElement, "key"))
        {
            var keyName = GetQNameAttribute(keyElement, "name")!;
            var symbol = new SymbolicName(StandardNames.XslKey, keyName);
            var flags = keyElement.GetAttributeValue(NamespaceUri.Null, "flags") ?? "";
            var match = GetFirstChildPattern(keyElement);
            var use = GetSecondChildExpression(keyElement);
            var collationName = keyElement.GetAttributeValue(NamespaceUri.Null, "collation")
                ?? Lib.NamespaceConstant.CodepointCollationUri;
            var collation = _config.GetCollation(collationName);
            var keyDefinition = new KeyDefinition(symbol, match, use!, collationName, collation);
            var slots = GetIntegerAttribute(keyElement, "slots");
            if (slots != int.MinValue)
            {
                keyDefinition.StackFrameMap = new SlotManager(slots);
            }
            var binds = keyElement.GetAttributeValue(NamespaceUri.Null, "binds");
            var keyComponent = keyDefinition.MakeDeclaringComponent(Visibility.Private, pack);
            _externalReferences[keyComponent] = binds;
            if (flags.IndexOf('b') >= 0)
            {
                keyDefinition.IsBackwardsCompatible = true;
            }
            if (flags.IndexOf('r') >= 0)
            {
                keyDefinition.IsRangeKey = true;
            }
            if (flags.IndexOf('c') >= 0)
            {
                keyDefinition.IsComposite = true;
            }
            keyDefinition.IsStrictComparison = flags.IndexOf('s') >= 0;
            keyDefinition.IsConvertUntypedToOther = flags.IndexOf('v') >= 0;
            pack.KeyManager.AddKeyDefinition(keyName, keyDefinition, flags.IndexOf('u') >= 0, pack.Configuration);
        }
    }

    private void ReadComponents(INodeInfo packageElement, bool overridden)
    {
        var pack = PackStack.Peek();
        foreach (var child in ExportChildren(packageElement, "co"))
        {
            var id = GetIntegerAttribute(child, "id");
            var visAtt = child.GetAttributeValue(NamespaceUri.Null, "vis");
            var vis = visAtt is null ? Visibility.Private : ParseVisibility(visAtt);
            var provenance = visAtt is null ? VisibilityProvenance.Defaulted : VisibilityProvenance.Explicit;
            var binds = child.GetAttributeValue(NamespaceUri.Null, "binds");
            var dPackKey = child.GetAttributeValue(NamespaceUri.Null, "dpack");
            StylesheetPackage declaringPackage;
            if (dPackKey is null)
            {
                declaringPackage = pack;
            }
            else if (!AllPackages.TryGetValue(dPackKey, out declaringPackage!))
            {
                declaringPackage = new StylesheetPackage(_config);
                declaringPackage.PackageName = dPackKey;
                declaringPackage.TargetEdition = _config.EditionCode;
            }
            Component component;
            var baseId = GetIntegerAttribute(child, "base");
            if (baseId != int.MinValue)
            {
                // this can't be a forwards reference
                var baseComponent = _componentIdMap.TryGetValue(baseId, out var bc)
                    ? bc
                    : throw new InvalidOperationException(baseId.ToString(CultureInfo.InvariantCulture));
                component = Component.MakeComponent(baseComponent.Actor, vis, provenance, pack, declaringPackage);
                component.BaseComponent = baseComponent;
                if (component is Component.M)
                {
                    // make the mode even if it has no children: test case override-v-015
                    pack.RuleManager!.ObtainMode(baseComponent.Actor.ComponentName, true);
                }
            }
            else
            {
                var grandchild = (INodeInfo?)child.IterateChildAxis(NodeKindType.Element).Next()
                    ?? throw new InvalidOperationException("Sequence contains no elements");
                var kind = grandchild.LocalPart;
                Actor cc = kind switch
                {
                    "template" => ReadNamedTemplate(grandchild),
                    "globalVariable" => ReadGlobalVariable(grandchild),
                    "globalParam" => ReadGlobalParam(grandchild),
                    "function" => ReadGlobalFunction(grandchild),
                    "mode" => ReadMode(grandchild),
                    "attributeSet" => ReadAttributeSet(grandchild),
                    _ => throw new XPathException("unknown component kind " + kind),
                };
                component = Component.MakeComponent(cc, vis, provenance, pack, declaringPackage);
                cc.DeclaringComponent = component;
                cc.DeclaredVisibility = vis;
            }
            _externalReferences[component] = binds;
            _componentIdMap[id] = component;
            if (overridden)
            {
                pack.AddOverriddenComponent(component);
            }
            else if (component.Visibility == Visibility.Hidden)
            {
                pack.AddHiddenComponent(component);
            }
            else
            {
                pack.AddComponent(component);
            }
        }
    }

    // Java Visibility.valueOf(visAtt.toUpperCase()).
    private static Visibility ParseVisibility(string value) => value.ToUpperInvariant() switch
    {
        "PUBLIC" => Visibility.Public,
        "PRIVATE" => Visibility.Private,
        "FINAL" => Visibility.Final,
        "ABSTRACT" => Visibility.Abstract,
        "HIDDEN" => Visibility.Hidden,
        _ => throw new ArgumentException("No enum constant Visibility." + value.ToUpperInvariant()),
    };

    private static void SetVariableFlags(GlobalVariable var, string? flags)
    {
        if (flags is null)
        {
            return;
        }
        if (flags.IndexOf('a') >= 0)
        {
            var.IsAssignable = true;
        }
        if (flags.IndexOf('x') >= 0)
        {
            var.SetIndexedVariable();
        }
        if (flags.IndexOf('r') >= 0)
        {
            var.IsRequiredParam = true;
        }
        if (var is GlobalParam gp && flags.IndexOf('i') >= 0)
        {
            gp.IsImplicitlyRequiredParam = true;
        }
    }

    private void ReadVariableBody(GlobalVariable var, INodeInfo varElement)
    {
        var slots = GetIntegerAttribute(varElement, "slots");
        if (slots > 0)
        {
            var.SetContainsLocals(new SlotManager(slots));
        }
        var bodyElement = (INodeInfo?)varElement.IterateChildAxis(NodeKindType.Element).Next();
        if (bodyElement is null)
        {
            var.Body = Literal.MakeEmptySequence();
        }
        else
        {
            var body = LoadExpression(bodyElement)!;
            var.Body = body;
            body.SetRetainedStaticContext(body.LocalRetainedStaticContext); // to pass it down the subtree
        }
    }

    private GlobalVariable ReadGlobalVariable(INodeInfo varElement)
    {
        var pack = PackStack.Peek();
        var var = new GlobalVariable { VariableQName = GetQNameAttribute(varElement, "name")! };
        var.PackageData = pack;
        var.RequiredType = ParseAlphaCode(varElement, "as");
        SetVariableFlags(var, varElement.GetAttributeValue(NamespaceUri.Null, "flags"));
        ReadVariableBody(var, varElement);
        pack.AddGlobalVariable(var);
        return var;
    }

    private GlobalParam ReadGlobalParam(INodeInfo varElement)
    {
        var pack = PackStack.Peek();
        LocalBindings = new Stack<ILocalBinding>();
        var var = new GlobalParam { VariableQName = GetQNameAttribute(varElement, "name")! };
        var.PackageData = pack;
        var.RequiredType = ParseAlphaCode(varElement, "as");
        SetVariableFlags(var, varElement.GetAttributeValue(NamespaceUri.Null, "flags"));
        ReadVariableBody(var, varElement);
        return var;
    }

    private NamedTemplate ReadNamedTemplate(INodeInfo templateElement)
    {
        var pack = PackStack.Peek();
        LocalBindings = new Stack<ILocalBinding>();
        var templateName = GetQNameAttribute(templateElement, "name")!;
        var flags = templateElement.GetAttributeValue(NamespaceUri.Null, "flags")!;
        var slots = GetIntegerAttribute(templateElement, "slots");
        var contextItemType = ParseAlphaCode(templateElement, "cxt").PrimaryType;
        var template = new NamedTemplate(templateName);
        template.StackFrameMap = new SlotManager(slots);
        template.PackageData = pack;
        template.RequiredType = ParseAlphaCode(templateElement, "as");
        // 'o' = may be absent; 's' = may be present
        var optionality = flags.IndexOf('o') >= 0
            ? (flags.IndexOf('s') >= 0 ? Optionality.Optional : Optionality.Prohibited)
            : Optionality.Required;
        template.SetContextItemRequirements(contextItemType, optionality);
        var bodyElement = GetChildWithRole(templateElement, "body");
        if (bodyElement is null)
        {
            template.Body = Literal.MakeEmptySequence();
        }
        else
        {
            var body = LoadExpression(bodyElement)!;
            template.Body = body;
            body.SetRetainedStaticContext(body.LocalRetainedStaticContext);
        }
        return template;
    }

    private UserFunction ReadGlobalFunction(INodeInfo functionElement)
    {
        LocalBindings = new Stack<ILocalBinding>();
        var function = ReadFunction(functionElement);
        UserFunctions[function.SymbolicName] = function;
        _underriding.AddFunction(function);
        return function;
    }

    /// <summary>Loads a function (a global one, or an inline one).</summary>
    /// <param name="functionElement">The function element.</param>
    public UserFunction ReadFunction(INodeInfo functionElement)
    {
        if (functionElement is null)
        {
            throw new ArgumentNullException(nameof(functionElement));
        }
        var pack = PackStack.Peek();
        var functionName = GetQNameAttribute(functionElement, "name")!;
        var slots = GetIntegerAttribute(functionElement, "slots");
        var flags = functionElement.GetAttributeValue(NamespaceUri.Null, "flags") ?? "";
        var function = MakeFunction(flags);
        function.FunctionName = functionName;
        function.StackFrameMap = new SlotManager(slots);
        function.PackageData = pack;
        function.RetainedStaticContext = MakeRetainedStaticContext(functionElement);
        function.SetResultType(ParseAlphaCode(functionElement, "as"));
        function.IncrementReferenceCount(); // so that it's in any re-export

        if (flags.IndexOf('p') >= 0)
        {
            function.Determinism = UserFunction.FunctionDeterminism.Proactive;
        }
        else if (flags.IndexOf('e') >= 0)
        {
            function.Determinism = UserFunction.FunctionDeterminism.Elidable;
        }
        else if (flags.IndexOf('d') >= 0)
        {
            function.Determinism = UserFunction.FunctionDeterminism.Deterministic;
        }
        // the "m" flag (memo functions) is Saxon-PE's

        // Streamability (the flags U, A, I, F, S, D and C) isn't ported (Saxon-EE): the Java
        // records it, and its prepareForStreaming does nothing in Saxon-HE, so a streamable
        // function runs as an ordinary one.

        _currentFunction = function;
        var parameters = new List<UserFunctionParameter>();
        var slot = 0;
        foreach (var argElement in ExportChildren(functionElement, "arg"))
        {
            var arg = new UserFunctionParameter
            {
                VariableQName = GetQNameAttribute(argElement, "name")!,
                RequiredType = ParseAlphaCode(argElement, "as"),
                SlotNumber = slot++,
            };
            if (GetFirstChildExpression(argElement) is not null)
            {
                // default values of parameters come with XSLT 4.0, Saxon-PE's
                throw NotPorted("default values of function parameters (XSLT 4.0)");
            }
            parameters.Add(arg);
            LocalBindings.Push(arg);
        }
        function.SetParameterDefinitions(parameters.ToArray());
        var bodyElement = GetChildWithRole(functionElement, "body");
        if (bodyElement is null)
        {
            function.Body = Literal.MakeEmptySequence();
        }
        else
        {
            var body = LoadExpression(bodyElement)!;
            function.Body = body;
            body.SetRetainedStaticContext(body.LocalRetainedStaticContext);
        }
        for (var i = 0; i < function.Arity; i++)
        {
            LocalBindings.Pop();
        }
        return function;
    }

    /// <summary>Makes an empty function.</summary>
    /// <param name="flags">The function's flags.</param>
    protected virtual UserFunction MakeFunction(string flags) => new();

    private AttributeSet ReadAttributeSet(INodeInfo aSetElement)
    {
        var pack = PackStack.Peek();
        LocalBindings = new Stack<ILocalBinding>();
        var aSet = new AttributeSet();
        aSet.SetName(GetQNameAttribute(aSetElement, "name")!);
        aSet.SetStackFrameMap(new SlotManager(GetIntegerAttribute(aSetElement, "slots")));
        aSet.PackageData = pack;
        aSet.Body = GetFirstChildExpression(aSetElement)!;
        aSet.IsDeclaredStreamable = aSetElement.GetAttributeValue(NamespaceUri.Null, "flags") == "s";
        return aSet;
    }

    private SimpleMode ReadMode(INodeInfo modeElement)
    {
        var pack = PackStack.Peek();
        var modeName = GetQNameAttribute(modeElement, "name") ?? Mode.UnnamedModeName;
        var mode = (SimpleMode)pack.RuleManager!.ObtainMode(modeName, true)!;
        mode.AllocatePatternSlots(GetIntegerAttribute(modeElement, "patternSlots"));
        var flags = modeElement.GetAttributeValue(NamespaceUri.Null, "flags") ?? "";
        var onNoMatch = modeElement.GetAttributeValue(NamespaceUri.Null, "onNo");
        if (onNoMatch is not null)
        {
            var asAtt = modeElement.GetAttributeValue(NamespaceUri.Null, "as");
            var requiredType = asAtt is null ? SequenceType.AnySequence : AlphaCode.ToSequenceType(asAtt, _config);
            var copyNamespaces = flags.IndexOf('n') < 0;
            mode.SetBuiltInRuleSet(Mode.GetBuiltInRuleSetForCode(onNoMatch, requiredType, copyNamespaces));
        }
        mode.IsDeclaredStreamable = flags.IndexOf('s') >= 0;
        if (flags.IndexOf('t') >= 0)
        {
            mode.SetExplicitProperty("typed", "yes", 1);
        }
        if (flags.IndexOf('u') >= 0)
        {
            mode.SetExplicitProperty("typed", "no", 1);
        }
        if (flags.IndexOf('F') >= 0)
        {
            mode.RecoveryPolicy = RecoveryPolicy.DoNotRecover;
        }
        if (flags.IndexOf('W') >= 0)
        {
            mode.RecoveryPolicy = RecoveryPolicy.RecoverWithWarnings;
        }
        if (flags.IndexOf('e') >= 0)
        {
            mode.HasRules = false;
        }

        var accNames = GetListOfQNameAttribute(modeElement, "useAcc");
        AddCompletionAction(() =>
        {
            var registry = pack.AccumulatorRegistry!;
            var accumulators = new HashSet<Accumulator>();
            foreach (var qn in accNames)
            {
                accumulators.Add(registry.GetAccumulator(qn)!);
            }
            mode.Accumulators = accumulators;
        });

        // the rules, in reverse order
        var ruleStack = new LinkedList<INodeInfo>();
        foreach (var n in Descendants(modeElement))
        {
            if (n.LocalPart == "templateRule" && n.NamespaceUri == NamespaceUri.SaxonXsltExport)
            {
                // process rules in reverse order
                ruleStack.AddFirst(n);
            }
        }
        foreach (var templateRuleElement in ruleStack)
        {
            var precedence = GetIntegerAttribute(templateRuleElement, "prec");
            var rank = GetIntegerAttribute(templateRuleElement, "rank");
            var priority = JavaParseDouble(templateRuleElement.GetAttributeValue(NamespaceUri.Null, "prio")!);
            var sequence = GetIntegerAttribute(templateRuleElement, "seq");
            var part = GetIntegerAttribute(templateRuleElement, "part");
            if (part == int.MinValue)
            {
                part = 0;
            }
            var minImportPrecedence = GetIntegerAttribute(templateRuleElement, "minImp");
            var slots = GetIntegerAttribute(templateRuleElement, "slots");
            var streamable = templateRuleElement.GetAttributeValue(NamespaceUri.Null, "streamable") == "1";
            var tflags = templateRuleElement.GetAttributeValue(NamespaceUri.Null, "flags")!;
            var contextItemType = ParseAlphaCode(templateRuleElement, "cxt").PrimaryType;
            var match = LoadPattern(GetChildWithRole(templateRuleElement, "match")!);

            LocalBindings = new Stack<ILocalBinding>();
            var template = _config.MakeTemplateRule();
            template.MatchPattern = match;
            template.StackFrameMap = new SlotManager(slots);
            template.PackageData = pack;
            template.RequiredType = ParseAlphaCode(templateRuleElement, "as");
            // a template rule's streamability is Saxon-EE's (Java setDeclaredStreamable)
            _ = streamable;
            template.SetContextItemRequirements(contextItemType,
                tflags.IndexOf('s') >= 0 ? Optionality.Optional : Optionality.Prohibited);
            var bodyElement = GetChildWithRole(templateRuleElement, "action");
            if (bodyElement is null)
            {
                template.Body = Literal.MakeEmptySequence();
            }
            else
            {
                var body = LoadExpression(bodyElement)!;
                template.Body = body;
                body.SetRetainedStaticContext(body.LocalRetainedStaticContext);
            }
            var rule = mode.MakeRule(match, template, precedence, minImportPrecedence, priority, sequence, part);
            rule.Rank = rank;
            mode.AddRule(match, rule);
            mode.HasRules = true;
        }
        // Java mode.prepareStreamability does nothing in Saxon-HE
        return mode;
    }

    // The attributes of an element, by local name (Java: a Properties object).
    private static Dictionary<string, string> AttributesByLocalName(INodeInfo element)
    {
        var props = new Dictionary<string, string>();
        foreach (var att in element.Attributes())
        {
            props[att.NodeName.LocalPart] = att.Value;
        }
        return props;
    }

    // The whitespace-separated tokens of a string (Java Whitespace.tokenize).
    private static string[] Tokens(string s) =>
        s.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

    // The element descendants of a node, in document order.
    private static IEnumerable<INodeInfo> Descendants(INodeInfo parent)
    {
        var iter = parent.IterateDescendantAxis(NodeKindType.Element);
        while (iter.Next() is INodeInfo n)
        {
            yield return n;
        }
    }

    private void ReadAccumulators(INodeInfo packageElement)
    {
        var pack = PackStack.Peek();
        foreach (var accElement in ExportChildren(packageElement, "accumulator"))
        {
            var acc = new Accumulator();
            var component = Component.MakeComponent(acc, Visibility.Private, VisibilityProvenance.Defaulted, pack, pack);
            acc.DeclaringComponent = component;
            acc.SlotManagerForInitialValueExpression = new SlotManager(GetIntegerAttribute(accElement, "slots"));
            acc.AccumulatorName = GetQNameAttribute(accElement, "name")!;
            _externalReferences[component] = accElement.GetAttributeValue(NamespaceUri.Null, "binds");
            var flags = accElement.GetAttributeValue(NamespaceUri.Null, "flags");
            acc.IsDeclaredStreamable = accElement.GetAttributeValue(NamespaceUri.Null, "streamable") == "1";
            acc.IsUniversallyApplicable = flags is not null && flags.IndexOf('u') >= 0;
            acc.InitialValueExpression = GetExpressionWithRole(accElement, "init")!;
            ReadAccumulatorRules(acc, GetChild(accElement, 1)!);
            ReadAccumulatorRules(acc, GetChild(accElement, 2)!);
            pack.AccumulatorRegistry!.AddAccumulator(acc);
        }
    }

    private void ReadAccumulatorRules(Accumulator acc, INodeInfo owner)
    {
        var preDescent = owner.LocalPart == "pre";
        var mode = preDescent ? acc.PreDescentRules : acc.PostDescentRules;
        mode.SetStackFrameSlotsNeeded(GetIntegerAttribute(owner, "slots"));
        foreach (var accRuleElement in ExportChildren(owner, "accRule"))
        {
            var slots = GetIntegerAttribute(accRuleElement, "slots");
            var rank = GetIntegerAttribute(accRuleElement, "rank");
            var flags = accRuleElement.GetAttributeValue(NamespaceUri.Null, "flags");
            var pattern = GetFirstChildPattern(accRuleElement);
            var select = GetSecondChildExpression(accRuleElement)!;
            var rule = new AccumulatorRule(select, new SlotManager(slots), !preDescent);
            if (flags is not null && flags.IndexOf('c') >= 0)
            {
                rule.IsCapturing = true;
            }
            mode.AddRule(pattern, mode.MakeRule(pattern, rule, rank, 0, rank, 0, 0));
        }
        mode.ComputeRankings(1);
    }

    private void ReadOutputProperties(INodeInfo packageElement)
    {
        var pack = PackStack.Peek();
        foreach (var outputElement in ExportChildren(packageElement, "output"))
        {
            var outputName = GetQNameAttribute(outputElement, "name");
            var props = new OutputProperties();
            foreach (var propertyElement in ExportChildren(outputElement, "property"))
            {
                var name = propertyElement.GetAttributeValue(NamespaceUri.Null, "name")!;
                if (name.StartsWith("Q{", StringComparison.Ordinal))
                {
                    name = name.Substring(1);
                }
                if (name == "{http://saxon.sf.net/}stylesheet-version")
                {
                    // in old SEF files
                    name = SaxonOutputKeys.SpecVersion;
                }
                var value = propertyElement.GetAttributeValue(NamespaceUri.Null, "value")!;
                if (name.StartsWith("{http://saxon.sf.net/}", StringComparison.Ordinal) && name != SaxonOutputKeys.SpecVersion)
                {
                    NeedsPELicense("Saxon output properties");
                }
                props.SetProperty(name, value);
            }
            if (outputName is null)
            {
                pack.SetDefaultOutputProperties(props);
            }
            else
            {
                pack.SetNamedOutputProperties(outputName, props);
            }
        }
    }

    private void ReadCharacterMaps(INodeInfo packageElement)
    {
        var pack = PackStack.Peek();
        foreach (var charMapElement in ExportChildren(packageElement, "charMap"))
        {
            var mapName = GetQNameAttribute(charMapElement, "name")!;
            var map = new Dictionary<int, string>();
            foreach (var mappingElement in ExportChildren(charMapElement, "m"))
            {
                map[GetIntegerAttribute(mappingElement, "c")] = mappingElement.GetAttributeValue(NamespaceUri.Null, "s")!;
            }
            pack.CharacterMapIndex!.PutCharacterMap(mapName, new CharacterMap(mapName, map));
        }
    }

    private void ReadSpaceStrippingRules(INodeInfo packageElement)
    {
        var pack = PackStack.Peek();
        foreach (var element in Children(packageElement))
        {
            switch (element.LocalPart)
            {
                case "strip.all":
                    pack.StripperRules = AllElementsSpaceStrippingRule.Instance;
                    pack.StripsWhitespace = true;
                    break;
                case "strip.none":
                    pack.StripperRules = NoElementsSpaceStrippingRule.Instance;
                    break;
                case "strip":
                    {
                        var rules = new SelectedElementsSpaceStrippingRule(false);
                        foreach (var element2 in Children(element))
                        {
                            var which = element2.LocalPart == "s" ? SelectedElementsSpaceStrippingRule.StripRuleTarget.Strip : SelectedElementsSpaceStrippingRule.StripRuleTarget.Preserve;
                            var value = element2.GetAttributeValue(NamespaceUri.Null, "test")!;
                            // See Saxon bug 4096: this isn't a true item type, it also allows
                            // *:name and name:*
                            var t = value == "*"
                                ? NodeKindType.Element
                                : (INodeTest)ParseAlphaCodeForItemType(element2, "test");
                            var prec = GetIntegerAttribute(element2, "prec");
                            rules.AddRule(new NodeTestPattern(t), which, prec, prec);
                        }
                        pack.StripperRules = rules;
                        pack.StripsWhitespace = true;
                        break;
                    }
            }
        }
    }

    private void ReadDecimalFormats(INodeInfo packageElement)
    {
        var decimalFormatManager = PackStack.Peek().DecimalFormatManager;
        foreach (var formatElement in ExportChildren(packageElement, "decimalFormat"))
        {
            var name = GetQNameAttribute(formatElement, "name");
            var symbols = name is null
                ? decimalFormatManager.DefaultDecimalFormat
                : decimalFormatManager.ObtainNamedDecimalFormat(name);
            foreach (var att in formatElement.Attributes())
            {
                if (DecimalSymbols.IsValidPropertyName(att.NodeName.LocalPart))
                {
                    // before 13.x, single-character properties were written as a decimal code point
                    UnicodeString val = new StringValue(att.Value).UnicodeStringValue;
                    var s = val.ToString();
                    if (s.Length >= 2 && IsAsciiDigits(s))
                    {
                        val = new UnicodeChar(JavaParseInt(s));
                    }
                    symbols.SetProperty(att.NodeName.LocalPart, val);
                }
            }
            symbols.SetHostLanguage(HostLanguage.XSLT, 31);
        }
    }

    /// <summary>The n'th element child of an element (counting from 0), or null.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="n">Which child.</param>
    public INodeInfo? GetChild(INodeInfo parent, int n)
    {
        var iter = parent.IterateChildAxis(NodeKindType.Element);
        var node = (INodeInfo?)iter.Next();
        while (node is not null && n-- > 0)
        {
            node = (INodeInfo?)iter.Next();
        }
        return node;
    }

    /// <summary>The first element child of an element with a role attribute, or null.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="role">The role.</param>
    public INodeInfo? GetChildWithRole(INodeInfo parent, string role)
    {
        foreach (var n in Children(parent))
        {
            if (n.GetAttributeValue(NamespaceUri.Null, "role") == role)
            {
                return n;
            }
        }
        return null;
    }

    /// <summary>The expression of an element's first element child.</summary>
    /// <param name="parent">The element.</param>
    public Expression? GetFirstChildExpression(INodeInfo parent) => LoadExpression(GetChild(parent, 0));

    /// <summary>The expression of an element's second element child.</summary>
    /// <param name="parent">The element.</param>
    public Expression? GetSecondChildExpression(INodeInfo parent) => LoadExpression(GetChild(parent, 1));

    /// <summary>The expression of an element's n'th element child (counting from 0).</summary>
    /// <param name="parent">The element.</param>
    /// <param name="n">Which child.</param>
    public Expression? GetNthChildExpression(INodeInfo parent, int n) => LoadExpression(GetChild(parent, n));

    /// <summary>The expression of an element's child with a role attribute, or null.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="role">The role.</param>
    public Expression? GetExpressionWithRole(INodeInfo parent, string role)
    {
        var node = GetChildWithRole(parent, role);
        return node is null ? null : LoadExpression(node);
    }

    /// <summary>Loads an expression from its element.</summary>
    /// <param name="element">The element, or null.</param>
    /// <returns>The expression, or null for a null element.</returns>
    public Expression? LoadExpression(INodeInfo? element)
    {
        if (element is null)
        {
            return null;
        }
        var tag = element.LocalPart;
        if (!EMap.TryGetValue(tag, out var loader))
        {
            var message = "Cannot load expression with tag " + tag;
            if (LicensableConstructs.TryGetValue(tag, out var req))
            {
                message += ". The stylesheet uses Saxon-" + req + " features";
            }
            throw new XPathException(message, SaxonErrorCode.SXPK0002);
        }
        var rsc = MakeRetainedStaticContext(element);
        _contextStack.Push(rsc);
        var exp = loader(this, element);
        exp.SetRetainedStaticContextLocally(rsc);
        _contextStack.Pop();
        exp.SetLocation(MakeLocation(element));
        return exp;
    }

    private ILocation MakeLocation(INodeInfo element)
    {
        var lineAtt = GetInheritedAttribute(element, "line");
        var moduleAtt = GetInheritedAttribute(element, "module");
        return lineAtt is not null && moduleAtt is not null
            ? AllocateLocation(moduleAtt, JavaParseInt(lineAtt))
            : Loc.None;
    }

    /// <summary>The static context of an element: a new one if the element changes anything,
    /// otherwise the enclosing one.</summary>
    /// <param name="element">The element.</param>
    public RetainedStaticContext MakeRetainedStaticContext(INodeInfo element)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        var pack = PackStack.Peek();
        var baseUriAtt = element.GetAttributeValue(NamespaceUri.Null, "baseUri");
        var defaultCollAtt = element.GetAttributeValue(NamespaceUri.Null, "defaultCollation");
        var defaultElementNs = element.GetAttributeValue(NamespaceUri.Null, "defaultElementNS");
        var nsAtt = element.GetAttributeValue(NamespaceUri.Null, "ns");
        var versionAtt = element.GetAttributeValue(NamespaceUri.Null, "vn");
        var schemaRoleAtt = element.GetAttributeValue(NamespaceUri.Null, "schemaRole");
        if (baseUriAtt is null && defaultCollAtt is null && nsAtt is null && versionAtt is null
            && defaultElementNs is null && schemaRoleAtt is null
            && _contextStack.Peek().DecimalFormatManager is not null) // null means not fully set up
        {
            return _contextStack.Peek();
        }
        var rsc = new RetainedStaticContext(_config, pack);
        rsc.DefaultCollationName = defaultCollAtt ?? Lib.NamespaceConstant.CodepointCollationUri;
        if (baseUriAtt is not null)
        {
            rsc.StaticBaseUriString = baseUriAtt;
        }
        else if (_relocatableBase is not null)
        {
            rsc.StaticBaseUriString = _relocatableBase;
        }
        else
        {
            var b = Navigator.GetInheritedAttributeValue(element, NamespaceUri.Null, "baseUri");
            if (b is not null)
            {
                rsc.StaticBaseUriString = b;
            }
        }
        nsAtt ??= Navigator.GetInheritedAttributeValue(element, NamespaceUri.Null, "ns");
        if (!string.IsNullOrEmpty(nsAtt))
        {
            rsc.SetNamespaces(FromExportedNamespaces(nsAtt));
        }
        defaultElementNs ??= Navigator.GetInheritedAttributeValue(element, NamespaceUri.Null, "defaultElementNS");
        if (defaultElementNs is not null)
        {
            rsc.DefaultElementNamespace = NamespaceUri.Of(defaultElementNs);
        }
        if (schemaRoleAtt is not null)
        {
            // Saxon-HE has no imported schemas
            throw new InvalidOperationException("Cannot find schema with role " + schemaRoleAtt);
        }
        rsc.DecimalFormatManager = pack.DecimalFormatManager;
        return rsc;
    }

    /// <summary>Reads the in-scope namespaces of an exported expression ("prefix=uri ...", with
    /// "~" for the conventional URI of the prefix).</summary>
    /// <param name="nsAtt">The attribute value.</param>
    public static NamespaceMap FromExportedNamespaces(string? nsAtt)
    {
        var map = NamespaceMap.Empty;
        if (string.IsNullOrEmpty(nsAtt))
        {
            return map;
        }
        foreach (var ns in nsAtt!.Split(' '))
        {
            var eq = ns.IndexOf('=');
            if (eq < 0)
            {
                throw new InvalidOperationException("ns=" + nsAtt);
            }
            var prefix = ns.Substring(0, eq);
            var uri = ns.Substring(eq + 1);
            if (uri == "~")
            {
                uri = Lib.NamespaceConstant.GetUriForConventionalPrefix(prefix)!;
            }
            map = map.Put(prefix, NamespaceUri.Of(uri));
        }
        return map;
    }

    private MatchPattern GetFirstChildPattern(INodeInfo parent) => LoadPattern(GetChild(parent, 0)!);

    private MatchPattern GetSecondChildPattern(INodeInfo parent) => LoadPattern(GetChild(parent, 1)!);

    /// <summary>The pattern of an element's child with a role attribute, or null.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="role">The role.</param>
    public MatchPattern? GetPatternWithRole(INodeInfo parent, string role)
    {
        var node = GetChildWithRole(parent, role);
        return node is null ? null : LoadPattern(node);
    }

    private MatchPattern LoadPattern(INodeInfo element)
    {
        var tag = element.LocalPart;
        if (!PMap.TryGetValue(tag, out var loader))
        {
            throw new XPathException("Cannot load pattern with tag " + tag, SaxonErrorCode.SXPK0002);
        }
        var pat = loader(this, element);
        pat.SetLocation(MakeLocation(element));
        pat.SetRetainedStaticContext(MakeRetainedStaticContext(element));
        if (pat is GeneralNodePattern gnp)
        {
            AddCompletionAction(gnp.MakeTopNodeEquivalent);
        }
        return pat;
    }

    /// <summary>The schema type named by an attribute (only built-in types in Saxon-HE), or
    /// null.</summary>
    /// <param name="element">The element.</param>
    /// <param name="attName">The attribute.</param>
    public ISchemaType? GetTypeAttribute(INodeInfo element, string attName)
    {
        var val = element.GetAttributeValue(NamespaceUri.Null, attName);
        if (val is null)
        {
            return null;
        }
        var name = val.StartsWith("xs:", StringComparison.Ordinal)
            ? new StructuredQName("xs", NamespaceUri.Schema, val.Substring(3))
            : GetQNameAttribute(element, attName)!;
        return name.HasUri(NamespaceUri.Schema) ? BuiltInType.GetSchemaTypeByLocalName(name.LocalPart) : null;
    }

    /// <summary>The EQName value of an attribute, or null.</summary>
    /// <param name="element">The element.</param>
    /// <param name="localName">The attribute.</param>
    public StructuredQName? GetQNameAttribute(INodeInfo element, string localName)
    {
        var val = element.GetAttributeValue(NamespaceUri.Null, localName);
        return val is null ? null : StructuredQName.FromEQName40(val);
    }

    /// <summary>The names in an attribute, separated by spaces.</summary>
    /// <param name="element">The element.</param>
    /// <param name="localName">The attribute.</param>
    public List<StructuredQName> GetListOfQNameAttribute(INodeInfo element, string localName)
    {
        var val = element.GetAttributeValue(NamespaceUri.Null, localName);
        var list = new List<StructuredQName>();
        if (val is not null)
        {
            foreach (var s in val.Split(' '))
            {
                list.Add(ResolveQName(s, element));
            }
        }
        return list;
    }

    private static StructuredQName ResolveQName(string val, INodeInfo element)
    {
        if (val.StartsWith("Q{", StringComparison.Ordinal))
        {
            return StructuredQName.FromEQName40(val);
        }
        if (val.IndexOf(':') >= 0)
        {
            return StructuredQName.FromLexicalQName(val, true, 0, element.AllNamespaces ?? NamespaceMap.Empty);
        }
        return new StructuredQName("", NamespaceUri.Null, val);
    }

    /// <summary>An integer attribute, or <see cref="int.MinValue"/> if it's absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="localName">The attribute.</param>
    /// <exception cref="XPathException">The attribute isn't an integer.</exception>
    public int GetIntegerAttribute(INodeInfo element, string localName)
    {
        var val = element.GetAttributeValue(NamespaceUri.Null, localName);
        if (val is null)
        {
            return int.MinValue;
        }
        if (!int.TryParse(val, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result))
        {
            throw new XPathException("Expected integer value for " + element.DisplayName + "/" + localName
                + ", found '" + val + "'", SaxonErrorCode.SXPK0002);
        }
        return result;
    }

    /// <summary>A long integer attribute, or <see cref="long.MinValue"/> if it's absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="localName">The attribute.</param>
    /// <exception cref="XPathException">The attribute isn't an integer.</exception>
    public long GetLongAttribute(INodeInfo element, string localName)
    {
        var val = element.GetAttributeValue(NamespaceUri.Null, localName);
        if (val is null)
        {
            return long.MinValue;
        }
        if (!long.TryParse(val, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result))
        {
            throw new XPathException("Expected long integer value for " + element.DisplayName + "/" + localName
                + ", found '" + val + "'", SaxonErrorCode.SXPK0002);
        }
        return result;
    }

    /// <summary>An attribute of the element or of its nearest ancestor that has it.</summary>
    /// <param name="element">The element.</param>
    /// <param name="localName">The attribute.</param>
    public string? GetInheritedAttribute(INodeInfo? element, string localName)
    {
        while (element is not null)
        {
            var val = element.GetAttributeValue(NamespaceUri.Null, localName);
            if (val is not null)
            {
                return val;
            }
            element = element.Parent as INodeInfo;
        }
        return null;
    }

    /// <summary>The sequence type in an attribute, in XPath syntax; <c>item()*</c> if it's
    /// absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute.</param>
    public SequenceType ParseSequenceType(INodeInfo element, string name)
    {
        var env = MakeStaticContext(element);
        var attValue = element.GetAttributeValue(NamespaceUri.Null, name);
        return attValue is null ? SequenceType.AnySequence : _parser.ParseSequenceType(attValue, env);
    }

    /// <summary>The sequence type in an attribute, as an alphacode; <c>item()*</c> if it's
    /// absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute.</param>
    public SequenceType ParseAlphaCode(INodeInfo element, string name)
    {
        var attValue = element.GetAttributeValue(NamespaceUri.Null, name);
        if (attValue is null)
        {
            return SequenceType.AnySequence;
        }
        try
        {
            return AlphaCode.ToSequenceType(attValue, _config);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            throw new XPathException("Invalid alpha code " + element.DisplayName + "/@" + name + "='" + attValue + "': " + e.Message);
        }
    }

    /// <summary>The item type in an attribute, as an alphacode; <c>item()</c> if it's
    /// absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute.</param>
    public IItemType ParseAlphaCodeForItemType(INodeInfo element, string name)
    {
        var attValue = element.GetAttributeValue(NamespaceUri.Null, name);
        if (attValue is null)
        {
            return AnyItemType.Instance;
        }
        try
        {
            return AlphaCode.ToItemType(attValue, _config);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            throw new XPathException("Invalid alpha code " + element.DisplayName + "/@" + name + "='" + attValue + "': " + e.Message);
        }
    }

    /// <summary>The node test in an attribute; any node if it's absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute.</param>
    /// <param name="axis">The axis the test is used on.</param>
    public INodeTest ParseAlphaCodeForNodeTest(INodeInfo element, string name, int axis)
    {
        var attValue = element.GetAttributeValue(NamespaceUri.Null, name);
        return attValue is null ? AnyGNodeType.Instance : ParseAlphaCodeForNodeTest(attValue, axis);
    }

    private IndependentContext MakeStaticContext(INodeInfo element)
    {
        var pack = PackStack.Peek();
        var env = new IndependentContext(_config);
        var resolver = element.AllNamespaces ?? NamespaceMap.Empty;
        env.SetNamespaceResolver(resolver);
        env.SetXPathLanguageLevel(pack.HostLanguageVersion);
        _parser.QNameParser = _parser.QNameParser!.WithNamespaceResolver(resolver);
        return env;
    }

    private INodeTest ParseAlphaCodeForNodeTest(string attValue, int axis)
    {
        if (attValue.StartsWith("$ST(", StringComparison.Ordinal))
        {
            // a SelectorTest: JNodes, which aren't ported
            throw new XPathException("Cannot load a JNode selector test: JNodes are not supported", SaxonErrorCode.SXPK0002);
        }
        if (attValue.StartsWith("$NT-", StringComparison.Ordinal))
        {
            return ParseCombinedNodeTest(attValue, axis);
        }
        try
        {
            var it = AlphaCode.ToItemType(attValue, _config);
            if (it is INodeTest nt)
            {
                return nt;
            }
            if (it is ChoiceItemType cit)
            {
                var test = cit.ToMultipleNodeKindTest();
                if (test is not null)
                {
                    return test;
                }
                var memberTypes = cit.MemberTypes;
                if (memberTypes.Count == 2)
                {
                    var m0 = memberTypes[0];
                    var m1 = memberTypes[1];
                    if ((ReferenceEquals(m0, AnyJNodeType.Instance) && (ReferenceEquals(m1, NodeKindType.Element) || ReferenceEquals(m1, NodeKindType.Attribute)))
                        || (ReferenceEquals(m1, AnyJNodeType.Instance) && (ReferenceEquals(m0, NodeKindType.Element) || ReferenceEquals(m0, NodeKindType.Attribute))))
                    {
                        return new NodeTestStar(AxisInfo.PrincipalNodeType[axis]);
                    }
                }
                var qNameTests = new List<IQNameTest>();
                var failed = false;
                var kind = -1;
                foreach (var m in memberTypes)
                {
                    if (m is NamedXNodeType named)
                    {
                        if (kind == -1)
                        {
                            kind = named.NodeKind;
                        }
                        else if (kind != named.NodeKind)
                        {
                            failed = true;
                            break;
                        }
                        qNameTests.Add(named.QNameTest);
                    }
                    else
                    {
                        failed = true;
                        break;
                    }
                }
                if (!failed)
                {
                    return new NamedXNodeType(kind, new UnionQNameTest(qNameTests), _config);
                }
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            throw new XPathException("Invalid alpha code " + attValue + "': " + e.Message);
        }
        throw new XPathException("Bad alpha code " + attValue);
    }

    private CombinedNodeTest ParseCombinedNodeTest(string value, int axis)
    {
        var lparen = value.IndexOf('(');
        var op = value.Substring(4, lparen - 4);
        var hash1 = value.IndexOf('#', lparen + 1);
        var len1 = JavaParseInt(value.Substring(lparen + 1, hash1 - lparen - 1));
        var end1 = hash1 + 1 + len1;
        var test1 = ParseAlphaCodeForNodeTest(value.Substring(hash1 + 1, len1), axis);
        var comma = value.IndexOf(',', end1);
        var hash2 = value.IndexOf('#', comma + 1);
        var len2 = JavaParseInt(value.Substring(comma + 1, hash2 - comma - 1));
        var test2 = ParseAlphaCodeForNodeTest(value.Substring(hash2 + 1, len2), axis);
        var symbol = op switch
        {
            "union" => OperatorSymbol.Union,
            "intersect" => OperatorSymbol.Intersect,
            "except" => OperatorSymbol.Except,
            _ => throw new XPathException("Invalid operator symbol " + op),
        };
        return new CombinedNodeTest(test1, symbol, test2);
    }

    /// <summary>The item type in an attribute, in XPath syntax; <c>item()</c> if it's
    /// absent.</summary>
    /// <param name="element">The element.</param>
    /// <param name="attName">The attribute.</param>
    public IItemType ParseItemTypeAttribute(INodeInfo element, string attName)
    {
        var attValue = element.GetAttributeValue(NamespaceUri.Null, attName);
        return attValue is null ? AnyItemType.Instance : _parser.ParseItemType(attValue, MakeStaticContext(element));
    }

    /// <summary>Makes the comparer an exported comparer name stands for.</summary>
    /// <param name="name">The exported name.</param>
    /// <param name="element">The element it is on.</param>
    public IAtomicComparer MakeAtomicComparer(string name, INodeInfo element)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        switch (name)
        {
            case "CCC": return CodepointCollatingComparer.Instance;
            case "CAVC": return ContextFreeAtomicComparer.Instance;
            case "CFAC40": return ContextFreeAtomicComparer40.Instance;
            case "CalVC": return new CalendarValueComparer(null);
            case "EQC": return EqualityComparer.Instance;
            case "NC": return NumericComparer.Instance;
            case "NC11": return NumericComparer11.Instance;
            case "QUNC": return new UntypedNumericComparer();
            case "DblSC": return DoubleSortComparer.Instance;
            case "DecSC": return DecimalSortComparer.Instance;
        }
        if (name.StartsWith("GAC|", StringComparison.Ordinal))
        {
            var collator = _config.GetCollation(name.Substring(4));
            return new GenericAtomicComparer(collator!, PackStack.Peek().HostLanguageVersion, null);
        }
        if (name.StartsWith("CAC|", StringComparison.Ordinal))
        {
            return new CollatingAtomicComparer(_config.GetCollation(name.Substring(4)));
        }
        if (name.StartsWith("AtSC|", StringComparison.Ordinal))
        {
            var nextBar = name.IndexOf('|', 5);
            var fp = JavaParseInt(name.Substring(5, nextBar - 5));
            var collName = name.Substring(nextBar + 1);
            return AtomicSortComparer.MakeSortComparer(_config.GetCollation(collName), fp,
                PackStack.Peek().HostLanguageVersion, new EarlyEvaluationContext(_config));
        }
        if (name.StartsWith("DESC|", StringComparison.Ordinal))
        {
            return new DescendingComparer(MakeAtomicComparer(name.Substring(5), element));
        }
        if (name.StartsWith("TEXT|", StringComparison.Ordinal))
        {
            return new TextComparer(MakeAtomicComparer(name.Substring(5), element));
        }
        throw new XPathException("Unknown comparer " + name, SaxonErrorCode.SXPK0002);
    }

    private SortKeyDefinitionList LoadSortKeyDefinitions(INodeInfo element)
    {
        var skdl = new List<SortKeyDefinition>(4);
        var version = PackStack.Peek().HostLanguageVersion;
        foreach (var sortKeyElement in ExportChildren(element, "sortKey"))
        {
            var skd = new SortKeyDefinition(version);
            var compAtt = sortKeyElement.GetAttributeValue(NamespaceUri.Null, "comp");
            if (compAtt is not null)
            {
                skd.FinalComparator = MakeAtomicComparer(compAtt, sortKeyElement);
            }
            skd.SetSortKey(GetExpressionWithRole(sortKeyElement, "select")!, true);
            skd.Order = GetExpressionWithRole(sortKeyElement, "order")!;
            skd.Language = GetExpressionWithRole(sortKeyElement, "lang")!;
            skd.CollationNameExpression = GetExpressionWithRole(sortKeyElement, "collation");
            skd.CaseOrder = GetExpressionWithRole(sortKeyElement, "caseOrder")!;
            skd.Stable = GetExpressionWithRole(sortKeyElement, "stable");
            skd.DataTypeExpression = GetExpressionWithRole(sortKeyElement, "dataType");
            skdl.Add(skd);
        }
        return new SortKeyDefinitionList(skdl.ToArray());
    }

    private WithParam[] LoadWithParams(INodeInfo element, Expression parent, bool needTunnel)
    {
        var wps = new List<WithParam>(4);
        foreach (var wpElement in ExportChildren(element, "withParam"))
        {
            var flags = wpElement.GetAttributeValue(NamespaceUri.Null, "flags");
            var isTunnel = flags is not null && flags.IndexOf('t') >= 0;
            if (needTunnel == isTunnel)
            {
                var wp = new WithParam { VariableQName = GetQNameAttribute(wpElement, "name")! };
                wp.SetSelectExpression(parent, GetFirstChildExpression(wpElement)!);
                wp.RequiredType = ParseAlphaCode(wpElement, "as");
                wp.IsTypeChecked = flags is not null && flags.IndexOf('c') >= 0;
                wps.Add(wp);
            }
        }
        return wps.ToArray();
    }

    private static OutputProperties ImportProperties(string value)
    {
        var props = new OutputProperties();
        using var reader = new StringReader(value);
        while (reader.ReadLine() is { } line)
        {
            var eq = line.IndexOf('=');
            var key = line.Substring(0, eq);
            var val = eq == line.Length - 1 ? "" : line.Substring(eq + 1);
            if (key == "item-separator" || key == "Q" + SaxonOutputKeys.Newline)
            {
                try
                {
                    val = ExpressionPresenter.JsUnescape(val);
                }
                catch (Exception e) when (e is ArgumentException or FormatException or XPathException)
                {
                    // left as it is
                }
            }
            if (key.StartsWith("Q{", StringComparison.Ordinal))
            {
                key = key.Substring(1);
            }
            props.SetProperty(key, val);
        }
        return props;
    }

    /// <summary>Loads an expression from its element.</summary>
    public delegate Expression ExpressionLoader(PackageLoaderHE loader, INodeInfo element);

    /// <summary>Loads a pattern from its element.</summary>
    public delegate MatchPattern PatternLoader(PackageLoaderHE loader, INodeInfo element);

    /// <summary>The expression loaders, by element name.</summary>
    protected static readonly Dictionary<string, ExpressionLoader> EMap = new(200);

    /// <summary>Elements that need another edition, with the edition.</summary>
    protected static readonly Dictionary<string, string> LicensableConstructs = new() { ["gcEE"] = "EE" };

    /// <summary>The pattern loaders, by element name.</summary>
    private static readonly Dictionary<string, PatternLoader> PMap = new(20)
    {
        ["p.anchor"] = (loader, element) => AnchorPattern.Instance,
        ["p.any"] = (loader, element) => new UniversalPattern(),
        ["p.booleanExp"] = (loader, element) => new BooleanExpressionPattern(loader.GetFirstChildExpression(element)!),
        ["p.genNode"] = (loader, element) =>
        {
            var type = loader.ParseAlphaCodeForItemType(element, "test");
            return new GeneralNodePattern(loader.GetFirstChildExpression(element)!, type);
        },
        ["p.genPos"] = (loader, element) =>
        {
            var type = loader.ParseAlphaCodeForItemType(element, "test");
            var exp = loader.GetFirstChildExpression(element)!;
            var flags = element.GetAttributeValue(NamespaceUri.Null, "flags");
            var pat = new GeneralPositionalPattern((INodeTest)type, exp);
            pat.SetUsesPosition(flags != "P");
            return pat;
        },
        ["p.nodeSet"] = (loader, element) =>
        {
            var type = loader.ParseAlphaCodeForItemType(element, "test");
            var pat = new NodeSetPattern(loader.GetFirstChildExpression(element)!);
            pat.SetItemType(type);
            return pat;
        },
        ["p.nodeTest"] = (loader, element) =>
        {
            var test = loader.ParseAlphaCodeForItemType(element, "test");
            var flags = element.GetAttributeValue(NamespaceUri.Null, "flags");
            return flags == "t" || test is not INodeTest nt
                ? new ItemTypePattern(test)
                : new NodeTestPattern(nt);
        },
        ["p.venn"] = (loader, element) =>
        {
            var p0 = loader.GetFirstChildPattern(element);
            var p1 = loader.GetSecondChildPattern(element);
            return element.GetAttributeValue(NamespaceUri.Null, "op") switch
            {
                "union" => new UnionPattern(p0, p1),
                "intersect" => new IntersectPattern(p0, p1),
                "except" => new ExceptPattern(p0, p1),
                // Java returns null, and fails later
                var op => throw new XPathException("Unknown pattern operator " + op, SaxonErrorCode.SXPK0002),
            };
        },
        ["p.simPos"] = (loader, element) =>
        {
            var test = (INodeTest)loader.ParseAlphaCodeForItemType(element, "test");
            return new SimplePositionalPattern(test, loader.GetIntegerAttribute(element, "pos"));
        },
        ["p.withCurrent"] = (loader, element) =>
        {
            var let = new LocalVariableBinding(Current.FnCurrent, SequenceType.SingleItem) { SlotNumber = 0 };
            loader.LocalBindings.Push(let);
            var p0 = loader.GetFirstChildPattern(element);
            loader.LocalBindings.Pop();
            return new PatternThatSetsCurrent(p0, let);
        },
        ["p.withUpper"] = (loader, element) =>
        {
            var axis = AxisInfo.GetAxisNumber(element.GetAttributeValue(NamespaceUri.Null, "axis")!);
            var basePattern = loader.GetFirstChildPattern(element);
            var upperPattern = loader.GetSecondChildPattern(element);
            return new AncestorQualifiedPattern(basePattern, upperPattern, axis);
        },
        ["p.withPredicate"] = (loader, element) =>
        {
            var basePattern = loader.GetFirstChildPattern(element);
            return new BasePatternWithPredicate(basePattern, loader.GetSecondChildExpression(element)!);
        },
    };

    /// <summary>Fails: EXPath Binary functions are Saxon-PE's.</summary>
    /// <param name="qName">The function's name.</param>
    /// <param name="arity">The function's arity.</param>
    protected virtual SystemFunction MakeEXPathBinaryFunction(StructuredQName qName, int arity) =>
        throw new XPathException("Cannot reload SEF file: EXPath Binary functions require Saxon-PE/EE");

    /// <summary>Fails: EXPath File functions are Saxon-PE's.</summary>
    /// <param name="qName">The function's name.</param>
    /// <param name="arity">The function's arity.</param>
    protected virtual SystemFunction MakeEXPathFileFunction(StructuredQName qName, int arity) =>
        throw new XPathException("Cannot reload SEF file: EXPath File functions require Saxon-PE/EE");

    private static int GetLevelCode(string? levelAtt) => levelAtt switch
    {
        null => NumberInstruction.SingleLevel,
        "single" => NumberInstruction.SingleLevel,
        "multi" => NumberInstruction.MultiLevel,
        "any" => NumberInstruction.AnyLevel,
        "simple" => NumberInstruction.SimpleLevel,
        _ => throw new InvalidOperationException("Unknown level " + levelAtt),
    };

    // The nearest binding of a variable, from the top of the stack down (a .NET Stack
    // enumerates from the top).
    private static ILocalBinding? FindLocalBinding(Stack<ILocalBinding> locals, StructuredQName name)
    {
        foreach (var b in locals)
        {
            if (b.VariableQName.Equals(name))
            {
                return b;
            }
        }
        return null;
    }

    /// <summary>The expressions of an element's element children.</summary>
    /// <param name="loader">The loader.</param>
    /// <param name="element">The element.</param>
    protected static List<Expression> GetChildExpressionList(PackageLoaderHE loader, INodeInfo element)
    {
        if (loader is null)
        {
            throw new ArgumentNullException(nameof(loader));
        }
        var list = new List<Expression>();
        foreach (var c in Children(element))
        {
            list.Add(loader.LoadExpression(c)!);
        }
        return list;
    }

    /// <summary>The expressions of an element's element children.</summary>
    /// <param name="loader">The loader.</param>
    /// <param name="element">The element.</param>
    protected static Expression[] GetChildExpressionArray(PackageLoaderHE loader, INodeInfo element) =>
        GetChildExpressionList(loader, element).ToArray();

    /// <summary>The general comparison operator an exported name stands for.</summary>
    /// <param name="opAtt">The name.</param>
    protected static OperatorSymbol GetOperator(string? opAtt) => opAtt switch
    {
        "=" => OperatorSymbol.EqualsSymbol,
        "!=" => OperatorSymbol.NE,
        "<=" => OperatorSymbol.LE,
        ">=" => OperatorSymbol.GE,
        "<" => OperatorSymbol.LT,
        ">" => OperatorSymbol.GT,
        _ => throw new InvalidOperationException("Unknown operator " + opAtt),
    };

    private static OperatorSymbol ParseValueComparisonOperator(string? opAtt) => opAtt switch
    {
        "eq" => OperatorSymbol.FEQ,
        "ne" => OperatorSymbol.FNE,
        "le" => OperatorSymbol.FLE,
        "ge" => OperatorSymbol.FGE,
        "lt" => OperatorSymbol.FLT,
        "gt" => OperatorSymbol.FGT,
        _ => throw new InvalidOperationException("Unknown operator " + opAtt),
    };

    private void ResolveFixups()
    {
        var pack = PackStack.Peek();
        foreach (var call in Fixups.Peek())
        {
            ProcessComponentReference(pack, call); // Saxon bug #5798
        }
        pack.AllocateBinderySlots();
    }

    /// <summary>Binds a component reference to its component in the package.</summary>
    /// <param name="pack">The package.</param>
    /// <param name="invocation">The reference.</param>
    /// <returns>True for a reference to <c>xsl:original</c> with nothing to bind.</returns>
    protected virtual bool ProcessComponentReference(StylesheetPackage pack, IComponentInvocation invocation)
    {
        if (pack is null)
        {
            throw new ArgumentNullException(nameof(pack));
        }
        if (invocation is null)
        {
            throw new ArgumentNullException(nameof(invocation));
        }
        var sn = invocation.SymbolicName;
        var c = pack.GetComponent(sn);
        if (c is null)
        {
            if (sn.ComponentName.HasUri(NamespaceUri.Xslt) && sn.ComponentName.LocalPart == "original")
            {
                return true;
            }
            throw new XPathException("Loading compiled package: unresolved component reference to " + sn);
        }
        switch (invocation)
        {
            case GlobalVariableReference gvr:
                gvr.Target = c;
                break;
            case UserFunctionCall ufc:
                ufc.SetFunction((UserFunction)c.Actor);
                ufc.SetStaticType(((UserFunction)c.Actor).ResultType);
                break;
            case UserFunctionReference ufr:
                ufr.SetFunction((UserFunction)c.Actor);
                break;
            case CallTemplate ct:
                ct.TargetTemplate = (NamedTemplate)c.Actor;
                break;
            case UseAttributeSet uas:
                uas.TargetAttributeSet = (AttributeSet)c.Actor;
                break;
            case ApplyTemplates at:
                at.Mode = (SimpleMode)c.Actor;
                break;
            default:
                throw new XPathException("Unknown component reference " + invocation.GetType());
        }
        return false;
    }

    private ILocation AllocateLocation(string module, int lineNumber)
    {
        if (!_locationMap.TryGetValue(module, out var lineMap))
        {
            lineMap = [];
            _locationMap[module] = lineMap;
        }
        if (!lineMap.TryGetValue(lineNumber, out var loc))
        {
            loc = new Loc(module, lineNumber, -1);
            lineMap[lineNumber] = loc;
        }
        return loc;
    }

    // Java Integer.parseInt.
    private static bool IsAsciiDigits(string s)
    {
        foreach (var c in s)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }
        return true;
    }

    private static int JavaParseInt(string s) =>
        int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v)
            ? v
            : throw new FormatException("For input string: \"" + s + "\"");

    // Java Double.parseDouble, for what the exporter writes (including Infinity and NaN).
    private static double JavaParseDouble(string s) => s switch
    {
        "Infinity" => double.PositiveInfinity,
        "-Infinity" => double.NegativeInfinity,
        "NaN" => double.NaN,
        _ => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture),
    };
}
