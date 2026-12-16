// Ported from net/sf/saxon/style/PrincipalStylesheetModule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Tree.Util;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// The principal module of a stylesheet package: the module the package is compiled from,
/// which indexes the declarations of all its modules and drives their compilation.
/// </summary>
/// <remarks>
/// Not ported yet: <c>saxon:import-query</c>, XSLT 4.0 type aliases, and timing.
/// </remarks>
internal class PrincipalStylesheetModule : StylesheetModule, IGlobalVariableManager
{
    private readonly HashSet<(DocumentKey Key, int Precedence)> _modulePrecedenceIndex = [];
    private readonly Dictionary<StructuredQName, ComponentDeclaration> _globalVariableIndex = new(20);
    private readonly Dictionary<StructuredQName, ComponentDeclaration> _templateIndex = new(20);
    private readonly Dictionary<SymbolicName, ComponentDeclaration> _functionIndex = new(8);
    private readonly Dictionary<StructuredQName, List<ComponentDeclaration>> _attributeSetDeclarations = [];
    private int _numberOfAliases;
    private List<ComponentDeclaration>? _namespaceAliasList = new(5);
    private Dictionary<NamespaceUri, NamespaceBinding> _namespaceAliasMap = [];
    private HashSet<NamespaceUri> _aliasResultUriSet = [];
    private readonly Dictionary<DocumentKey, XSLModuleRoot> _moduleCache = new(4);
    private readonly List<Action> _fixupActions = [];
    private bool _needsDynamicOutputProperties;

    /// <summary>Makes the principal module for the package's outermost element.</summary>
    /// <param name="sourceElement">The <c>xsl:package</c>, <c>xsl:stylesheet</c> or <c>xsl:transform</c> element.</param>
    public PrincipalStylesheetModule(XSLPackage sourceElement)
        : base(sourceElement ?? throw new ArgumentNullException(nameof(sourceElement)), 0)
    {
        IsDeclaredModes = sourceElement.IsDeclaredModes;
        StylesheetPackage = new StylesheetPackage(Configuration);
        var compilerInfo = sourceElement.Compilation.CompilerInfo;
        StylesheetPackage.TargetEdition = compilerInfo.TargetEdition;
        StylesheetPackage.IsImplicitPackage = sourceElement.LocalPart != "package";
        DecimalFormatManager = StylesheetPackage.DecimalFormatManager;
        RuleManager = new RuleManager(StylesheetPackage);
        StylesheetPackage.RuleManager = RuleManager;
        StylesheetPackage.IsDeclaredModes = IsDeclaredModes;
        var defaultMode = sourceElement.GetDefaultMode();
        StylesheetPackage.DefaultMode = defaultMode;
        if (defaultMode is not null)
        {
            RuleManager.ObtainMode(defaultMode, !IsDeclaredModes);
        }
        CharacterMapIndex = new CharacterMapIndex();
        StylesheetPackage.CharacterMapIndex = CharacterMapIndex;
        try
        {
            SetInputTypeAnnotations(sourceElement.InputTypeAnnotationsAttribute);
        }
        catch (XPathException)
        {
            // it won't happen
        }
    }

    /// <summary>The component with a name, or null.</summary>
    /// <param name="name">The name.</param>
    public Component? GetComponent(SymbolicName name) => StylesheetPackage.GetComponent(name);

    /// <inheritdoc/>
    public override PrincipalStylesheetModule PrincipalModule => this;

    /// <summary>Records that a module has been loaded with an import precedence.</summary>
    /// <param name="key">The module.</param>
    /// <param name="precedence">The precedence.</param>
    public void RegisterModule(DocumentKey key, int precedence) => _modulePrecedenceIndex.Add((key, precedence));

    /// <summary>Whether a module has been loaded with an import precedence.</summary>
    /// <param name="key">The module.</param>
    /// <param name="precedence">The precedence.</param>
    public bool ContainsModuleWithPrecedence(DocumentKey key, int precedence) => _modulePrecedenceIndex.Contains((key, precedence));

    /// <summary>The package being compiled.</summary>
    public StylesheetPackage StylesheetPackage { get; }

    /// <summary>The package's keys.</summary>
    public KeyManager KeyManager => StylesheetPackage.KeyManager;

    private Expr.Accum.AccumulatorRegistry? _accumulatorManager;

    /// <summary>
    /// The registry of the package's accumulators: null until the first <c>xsl:accumulator</c>
    /// is indexed. Setting it sets the package's registry too.
    /// </summary>
    public Expr.Accum.AccumulatorRegistry? AccumulatorManager
    {
        get => _accumulatorManager;
        set
        {
            _accumulatorManager = value;
            StylesheetPackage.AccumulatorRegistry = value;
        }
    }

    /// <summary>The decimal formats.</summary>
    public DecimalFormatManager DecimalFormatManager { get; }

    /// <summary>The template rules and modes.</summary>
    public RuleManager RuleManager { get; }

    /// <summary>Whether modes must be declared (<c>declared-modes</c>).</summary>
    public bool IsDeclaredModes { get; }

    /// <summary>Adds an action to do once all declarations have been compiled.</summary>
    /// <param name="action">The action.</param>
    public void AddFixupAction(Action action) => _fixupActions.Add(action);

    /// <summary>Records that some <c>xsl:result-document</c> chooses its output format at run time.</summary>
    /// <param name="b">Whether it does.</param>
    public void SetNeedsDynamicOutputProperties(bool b) => _needsDynamicOutputProperties = b;

    /// <summary>The character maps.</summary>
    public CharacterMapIndex CharacterMapIndex { get; }

    /// <summary>Caches a stylesheet module by its key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="module">The module.</param>
    public void PutStylesheetDocument(DocumentKey key, XSLStylesheet module) => _moduleCache[key] = module;

    /// <summary>A stylesheet module already loaded, or null (warning, before XSLT 4.0, that it is loaded more than once).</summary>
    /// <param name="key">The key.</param>
    public XSLModuleRoot? GetStylesheetDocument(DocumentKey key)
    {
        if (_moduleCache.TryGetValue(key, out var sheet) && sheet.Compilation.CompilerInfo.XsltVersion < 40)
        {
            sheet.IssueWarning("Stylesheet module " + key + " is included or imported more than once. " +
                               "This is permitted, but may lead to errors or unexpected behavior. " +
                               "Furthermore, the effect in XSLT 4.0 may be different.", SaxonErrorCode.SXWN9019);
        }
        return sheet;
    }

    /// <summary>
    /// Prepares the package for compiling: splices in the declarations of included and
    /// imported modules, indexes them, processes their attributes, and validates them.
    /// </summary>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void Preprocess(Compilation compilation)
    {
        // process any xsl:include and xsl:import elements
        SpliceUsePackages((XSLPackage)RootElement, compilation);

        // import schema documents
        ImportSchemata();

        // build indexes for selected top-level elements
        BuildIndexes();

        // check for use of schema-aware constructs
        CheckForSchemaAwareness();

        // process the attributes of every node in the tree
        ProcessAllAttributes();

        // collect any namespace aliases
        CollectNamespaceAliases();

        // fix up references from XPath expressions to variables and functions, for static typing
        foreach (var topLevelDecl in TopLevel)
        {
            var inst = topLevelDecl.SourceElement;
            if (!inst.IsActionCompleted(StyleElement.ActionFixup))
            {
                inst.SetActionCompleted(StyleElement.ActionFixup);
                inst.FixupReferences();
            }
        }

        // Validate the whole package (i.e. with included and imported stylesheet modules)
        var top = (XSLPackage)StylesheetElement;
        if (!top.IsActionCompleted(StyleElement.ActionValidate))
        {
            top.SetActionCompleted(StyleElement.ActionValidate);
            top.Validate(null);
            foreach (var d in TopLevel)
            {
                d.SourceElement.ValidateSubtree(d, false);
            }
        }

        // Gather the output properties
        var props = GatherOutputProperties(null);
        props.SetProperty(SaxonOutputKeys.SpecVersion, top.EffectiveVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
        StylesheetPackage.SetDefaultOutputProperties(props);

        // Handle named output formats for use at run-time
        var outputNames = new HashSet<StructuredQName>();
        foreach (var outputDecl in TopLevel)
        {
            if (outputDecl.SourceElement is XSLOutput { FormatQName: { } qName })
            {
                outputNames.Add(qName);
            }
        }
        if (outputNames.Count == 0)
        {
            if (_needsDynamicOutputProperties)
            {
                throw new XPathException(
                    "The stylesheet contains xsl:result-document instructions that calculate the output " +
                    "format name at run-time, but there are no named xsl:output declarations", "XTDE1460");
            }
        }
        else
        {
            foreach (var qName in outputNames)
            {
                StylesheetPackage.SetNamedOutputProperties(qName, GatherOutputProperties(qName));
            }
        }

        // Index the character maps
        foreach (var d in TopLevel)
        {
            if (d.SourceElement is XSLCharacterMap xcm)
            {
                var qn = xcm.CharacterMapName;
                var map = new Dictionary<int, string>();
                xcm.Assemble(map);
                CharacterMapIndex.PutCharacterMap(qn, new CharacterMap(qn, map));
            }
        }
    }

    /// <summary>
    /// Brings in the components of used packages, then splices in included and imported
    /// modules.
    /// </summary>
    /// <param name="xslpackage">The package element.</param>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="XPathException">A static error.</exception>
    protected void SpliceUsePackages(XSLPackage xslpackage, Compilation compilation)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        var useDeclarations = new List<XSLUsePackage>();
        GatherUsePackageDeclarations(compilation, xslpackage, useDeclarations);

        // First pass: gather all the named overriding declarations and add them to the
        // top-level declaration list
        var overrides = new HashSet<SymbolicName>();
        foreach (var use in useDeclarations)
        {
            use.FindUsedPackage(compilation.CompilerInfo);
            use.GatherNamedOverrides(this, TopLevel, overrides);
        }

        // Second pass: make modified copies of the named components in the used packages
        var thisPackage = StylesheetPackage;
        foreach (var use in useDeclarations)
        {
            thisPackage.AddComponentsFromUsedPackage(use.UsedPackage!, use.Acceptors, overrides);
        }

        // Third pass: process the overriding template rules, creating new mode objects
        foreach (var use in useDeclarations)
        {
            use.GatherRuleOverrides(this, overrides);
        }

        // Now process the declarations contained within this package, both in the top-level
        // module and within its included and imported modules
        SpliceIncludes();
    }

    private static void GatherUsePackageDeclarations(Compilation compilation, StyleElement wrapper, List<XSLUsePackage> declarations)
    {
        foreach (var use in wrapper.Children())
        {
            if (use is XSLUsePackage usePackage)
            {
                declarations.Add(usePackage);
            }
            else if (use is XSLInclude)
            {
                var hrefAtt = use.GetAttributeValue(NamespaceUri.Null, "href");
                if (hrefAtt is null)
                {
                    continue;
                }
                var href = Whitespace.Trim(hrefAtt);
                var key = DocumentFn.ComputeStylesheetDocumentKey(href, use.BaseUri, compilation.PackageData);
                if (compilation.StylesheetModules.TryGetValue(key, out var includedTree))
                {
                    // Can be null when the URI reference has a fragment ID that hasn't been found
                    var incWrapper = includedTree.DocumentElement as StyleElement
                        ?? throw new XPathException("Included document " + href + " is not a stylesheet", "XTSE0165");
                    GatherUsePackageDeclarations(compilation, incWrapper, declarations);
                }
                // otherwise, in 4.0, this can be due to an ignored redundant include
            }
        }
    }

    /// <summary>Reports <c>xsl:import-schema</c>, which needs Saxon-EE (XTSE1650).</summary>
    /// <exception cref="XPathException">There is one.</exception>
    protected void ImportSchemata()
    {
        for (var i = TopLevel.Count - 1; i >= 0; i--)
        {
            var decl = TopLevel[i];
            if (decl.SourceElement.Fingerprint == StandardNames.XslImportSchema)
            {
                throw new XPathException("xsl:import-schema requires Saxon-EE")
                    .WithErrorCode("XTSE1650")
                    .WithLocation(decl.SourceElement);
            }
        }
    }

    private void BuildIndexes()
    {
        // Scan the declarations in reverse order, that is, highest precedence first
        for (var i = TopLevel.Count - 1; i >= 0; i--)
        {
            var decl = TopLevel[i];
            decl.SourceElement.Index(decl, this);
        }
    }

    /// <summary>Processes the attributes of every element in the package.</summary>
    public void ProcessAllAttributes()
    {
        RootElement.ProcessDefaultCollationAttribute();
        RootElement.ProcessDefaultMode();
        RootElement.PrepareAttributes();
        foreach (var xss in _moduleCache.Values)
        {
            xss.PrepareAttributes();
        }
        foreach (var decl in TopLevel)
        {
            var inst = decl.SourceElement;
            if (!inst.IsActionCompleted(StyleElement.ActionProcessAttributes))
            {
                inst.SetActionCompleted(StyleElement.ActionProcessAttributes);
                try
                {
                    inst.ProcessAllAttributes();
                }
                catch (XPathException err)
                {
                    decl.SourceElement.CompileError(err);
                }
            }
        }
    }

    /// <summary>Adds a function declaration to the index, checking for duplicates.</summary>
    /// <param name="decl">The declaration.</param>
    protected internal void IndexFunction(ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var componentIndex = StylesheetPackage.ComponentIndex;
        var sourceFunction = (XSLFunction)decl.SourceElement;
        var compiledFunction = sourceFunction.CompiledFunction;
        var declaringComponent = compiledFunction.ObtainDeclaringComponent(sourceFunction);
        var maxArity = sourceFunction.NumberOfParameters;
        var minArity = maxArity - sourceFunction.NumberOfOptionalParameters;
        for (var arity = minArity; arity <= maxArity; arity++)
        {
            var sName = new SymbolicName.F(sourceFunction.ObjectName!, arity);
            _functionIndex.TryGetValue(sName, out var otherDecl);
            componentIndex.TryGetValue(sName, out var otherComp);
            if (otherDecl is null && otherComp is null)
            {
                if (arity == maxArity)
                {
                    componentIndex[sName] = declaringComponent;
                }
                _functionIndex[sName] = decl;
            }
            else if (otherDecl is not null)
            {
                // check the precedences
                if (decl.Precedence == otherDecl.Precedence)
                {
                    var otherFunction = ((XSLFunction)otherDecl.SourceElement).CompiledFunction;
                    if (minArity == maxArity && otherFunction.MinimumArity == otherFunction.Arity)
                    {
                        sourceFunction.CompileError("Function " + sName.ShortName + " is declared twice - see "
                                                    + Err.Show(otherFunction.Location), "XTSE0770");
                    }
                    else
                    {
                        sourceFunction.CompileError("Function " + sName.ComponentName.DisplayName
                                                    + " has overlapping arity range " + ShowArityRanges(compiledFunction, otherFunction)
                                                    + " with another function of the same name - see "
                                                    + Err.Show(otherFunction.Location), "XTSE0770");
                    }
                }
                // else ignore the function with lower precedence
                break;
            }
            else
            {
                componentIndex.TryGetValue(new SymbolicName.F(sourceFunction.ObjectName!, maxArity), out var other);
                if (other is not null && other.DeclaringPackage == StylesheetPackage)
                {
                    var otherFunction = _functionIndex[sName];
                    if (decl.Precedence == otherFunction.Precedence)
                    {
                        var message = "Duplicate named function (see line " +
                                      otherFunction.SourceElement.LineNumber + " of " + otherFunction.SourceElement.SystemId + ')';
                        if (maxArity != ((UserFunction)other.Actor).Arity)
                        {
                            message += ". The arity ranges of the two functions overlap";
                        }
                        sourceFunction.CompileError(message, "XTSE0770");
                        break;
                    }
                    if (decl.Precedence > otherFunction.Precedence)
                    {
                        componentIndex[sName] = declaringComponent;
                        _functionIndex[sName] = decl;
                    }
                    // else it's not an error, but the function with lower precedence is ignored
                }
                else if (sourceFunction.FindAncestorElement(StandardNames.XslOverride) is not null)
                {
                    componentIndex[sName] = declaringComponent;
                    _functionIndex[sName] = decl;
                }
                else
                {
                    sourceFunction.CompileError("Function " + sName.ShortName +
                                                " conflicts with a public function in package " + other?.DeclaringPackage?.PackageName, "XTSE3050");
                }
            }
        }
    }

    private static string ShowArityRanges(UserFunction fn1, UserFunction fn2) =>
        "(" + ShowArityRange(fn1) + "; " + ShowArityRange(fn2) + ")";

    private static string ShowArityRange(UserFunction fn) => fn.MinimumArity + "-" + fn.Arity;

    /// <summary>Adds a global variable or parameter declaration to the index, checking for duplicates.</summary>
    /// <param name="decl">The declaration.</param>
    protected internal void IndexVariableDeclaration(ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var varDecl = (XSLGlobalVariable)decl.SourceElement;
        var qName = varDecl.SourceBinding.VariableQName;
        var compiledVariable = (GlobalVariable)varDecl.Actor!;
        var declaringComponent = compiledVariable.ObtainDeclaringComponent(varDecl);
        var componentIndex = StylesheetPackage.ComponentIndex;
        if (qName is null)
        {
            return;
        }
        var sName = varDecl.SymbolicName!;
        if (!componentIndex.TryGetValue(sName, out var other))
        {
            _globalVariableIndex[qName] = decl;
            componentIndex[new SymbolicName(StandardNames.XslVariable, qName)] = varDecl.Actor!.DeclaringComponent!;
        }
        else if (other.DeclaringPackage == StylesheetPackage)
        {
            // if the precedences are equal, it's an error; otherwise the one with lower precedence is redundant
            var otherVarDecl = _globalVariableIndex[sName.ComponentName];
            if (decl.Precedence == otherVarDecl.Precedence)
            {
                var v2 = otherVarDecl.SourceElement;
                if (v2 == varDecl)
                {
                    varDecl.CompileError(
                        "Global variable or parameter $" + qName.DisplayName + " is declared more than once " +
                        "(caused by including the containing module more than once)", "XTSE0630");
                }
                else
                {
                    varDecl.CompileError("Duplicate global variable/parameter $" + qName.DisplayName + " (see line " +
                                         v2.LineNumber + " of " + v2.SystemId + ')', "XTSE0630");
                }
            }
            else if (decl.Precedence < otherVarDecl.Precedence && varDecl != otherVarDecl.SourceElement)
            {
                varDecl.IsRedundant = true;
            }
            else if (varDecl != otherVarDecl.SourceElement)
            {
                ((XSLGlobalVariable)otherVarDecl.SourceElement).IsRedundant = true;
                _globalVariableIndex[qName] = decl;
                componentIndex[new SymbolicName(StandardNames.XslVariable, qName)] = varDecl.Actor!.DeclaringComponent!;
            }
        }
        else if (varDecl.FindAncestorElement(StandardNames.XslOverride) is not null)
        {
            componentIndex[sName] = declaringComponent;
            _globalVariableIndex[sName.ComponentName] = decl;
        }
        else
        {
            var kind = varDecl is XSLGlobalParam ? "parameter" : "variable";
            varDecl.CompileError("Global " + kind + " $" + sName.ComponentName.DisplayName +
                                 " conflicts with a public variable/parameter in package " + other.DeclaringPackage?.PackageName, "XTSE3050");
        }
    }

    /// <summary>The declaration of a global variable or parameter, as a binding, or null.</summary>
    /// <param name="qName">The variable's name.</param>
    public SourceBinding? GetGlobalVariableBinding(StructuredQName qName) =>
        _globalVariableIndex.TryGetValue(qName, out var decl) ? ((XSLGlobalVariable)decl.SourceElement).SourceBinding : null;

    /// <summary>Adds a named template to the index, checking for duplicates.</summary>
    /// <param name="decl">The declaration.</param>
    protected internal void IndexNamedTemplate(ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var componentIndex = StylesheetPackage.ComponentIndex;
        var sourceTemplate = (XSLTemplate)decl.SourceElement;
        var sName = sourceTemplate.SymbolicName;
        if (sName is null)
        {
            return;
        }
        if (!componentIndex.TryGetValue(sName, out var other))
        {
            var compiledTemplate = sourceTemplate.CompiledNamedTemplate;
            var declaringComponent = compiledTemplate!.ObtainDeclaringComponent(sourceTemplate);
            componentIndex[sName] = declaringComponent;
            SetLocalParamDetails(sourceTemplate, compiledTemplate);
            _templateIndex[sName.ComponentName] = decl;
        }
        else if (other.DeclaringPackage == StylesheetPackage)
        {
            // check the precedences
            var otherTemplate = _templateIndex[sName.ComponentName];
            if (decl.Precedence == otherTemplate.Precedence)
            {
                var errorCode = sourceTemplate.Parent is XSLOverride ? "XTSE3055" : "XTSE0660";
                sourceTemplate.CompileError("Duplicate named template (see line " +
                                            otherTemplate.SourceElement.LineNumber + " of " + otherTemplate.SourceElement.SystemId + ')', errorCode);
            }
            else if (decl.Precedence > otherTemplate.Precedence)
            {
                // can't happen, but we'll play safe
                var compiledTemplate = new NamedTemplate(sName.ComponentName);
                var declaringComponent = compiledTemplate!.ObtainDeclaringComponent(sourceTemplate);
                componentIndex[sName] = declaringComponent;
                _templateIndex[sName.ComponentName] = decl;
                SetLocalParamDetails(sourceTemplate, compiledTemplate);
            }
            // else ignore the template with lower precedence
        }
        else if (sourceTemplate.FindAncestorElement(StandardNames.XslOverride) is not null)
        {
            var compiledTemplate = sourceTemplate.CompiledNamedTemplate;
            var declaringComponent = compiledTemplate!.ObtainDeclaringComponent(sourceTemplate);
            componentIndex[sName] = declaringComponent;
            _templateIndex[sName.ComponentName] = decl;
        }
        else
        {
            sourceTemplate.CompileError("Named template " + sName.ComponentName.DisplayName +
                                        " conflicts with a public named template in package " + other.DeclaringPackage?.PackageName, "XTSE3050");
        }
    }

    private static void SetLocalParamDetails(XSLTemplate source, NamedTemplate nt)
    {
        var details = new List<NamedTemplate.LocalParamInfo>();
        foreach (var child in source.Children())
        {
            if (child is XSLLocalParam lp)
            {
                lp.PrepareTemplateSignatureAttributes();
                details.Add(new NamedTemplate.LocalParamInfo
                {
                    Name = lp.VariableQName,
                    RequiredType = lp.RequiredType,
                    IsRequired = lp.IsRequiredParam,
                    IsTunnel = lp.IsTunnelParam,
                });
            }
        }
        nt.LocalParamDetails = details;
    }

    /// <summary>The named template with a name, or null.</summary>
    /// <param name="name">The name.</param>
    public NamedTemplate? GetNamedTemplate(StructuredQName name) =>
        StylesheetPackage.ComponentIndex.TryGetValue(new SymbolicName(StandardNames.XslTemplate, name), out var component)
            ? (NamedTemplate)component.Actor
            : null;

    /// <summary>The <c>xsl:character-map</c> declaration with a name, searching backwards; or null.</summary>
    /// <param name="name">The name of the character map.</param>
    public ComponentDeclaration? GetCharacterMap(StructuredQName name)
    {
        for (var i = TopLevel.Count - 1; i >= 0; i--)
        {
            var decl = TopLevel[i];
            if (decl.SourceElement is XSLCharacterMap t && t.CharacterMapName.Equals(name))
            {
                return decl;
            }
        }
        return null;
    }

    /// <summary>Adds an attribute set to the index.</summary>
    /// <param name="decl">The declaration of the attribute set.</param>
    /// <exception cref="XPathException">XTSE0010, if like-named attribute sets differ in visibility.</exception>
    protected internal void IndexAttributeSet(ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var sourceAttributeSet = (XSLAttributeSet)decl.SourceElement;
        var name = sourceAttributeSet.AttributeSetName;
        if (!_attributeSetDeclarations.TryGetValue(name, out var entries))
        {
            entries = [];
            _attributeSetDeclarations[name] = entries;
        }
        else
        {
            var thisVis = TrimOrNull(sourceAttributeSet.GetAttributeValue(NamespaceUri.Null, "visibility"));
            var firstVis = TrimOrNull(entries[0].SourceElement.GetAttributeValue(NamespaceUri.Null, "visibility"));
            if (thisVis != firstVis)
            {
                throw new XPathException("Visibility attributes on attribute-sets sharing the same name must all be the same", "XTSE0010");
            }
        }
        entries.Insert(0, decl);
    }

    private static string? TrimOrNull(string? s) => s is null ? null : Whitespace.Trim(s);

    /// <summary>The attribute set declarations in the package with a name, or null if there are none.</summary>
    /// <param name="name">The name.</param>
    public IList<ComponentDeclaration>? GetAttributeSetDeclarations(StructuredQName name) =>
        _attributeSetDeclarations.TryGetValue(name, out var list) ? list : null;

    /// <summary>
    /// Combines the like-named <c>xsl:attribute-set</c> declarations of the package into one
    /// component each, whose actor is an <see cref="AttributeSet"/>, saved in the package.
    /// </summary>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void CombineAttributeSets(Compilation compilation)
    {
        var index = new Dictionary<StructuredQName, AttributeSet>();
        foreach (var entry in _attributeSetDeclarations)
        {
            var attributeSet = new AttributeSet { PackageData = StylesheetPackage };
            attributeSet.SetName(entry.Key);
            var firstDecl = entry.Value[0].SourceElement;
            attributeSet.SystemId = firstDecl.SystemId;
            attributeSet.LineNumber = firstDecl.LineNumber;
            attributeSet.ColumnNumber = firstDecl.ColumnNumber;
            index[entry.Key] = attributeSet;
            var declaringComponent = attributeSet.DeclaringComponent
                ?? attributeSet.MakeDeclaringComponent(Visibility.Private, StylesheetPackage);
            StylesheetPackage.AddComponent(declaringComponent);
        }
        foreach (var entry in _attributeSetDeclarations)
        {
            var content = new List<Expression>();
            var vis = Visibility.Undefined;
            var explicitVisibility = false;
            var streamable = false;

            // Bug 3195. If the same xsl:attribute-set element is present more than
            // once in the list, we need to remove all but the last occurrence, otherwise
            // the same expression will be present more than once in the tree. This can
            // happen when a stylesheet module is included/imported more than once.
            var entries = new List<ComponentDeclaration>();
            var elements = new HashSet<XSLAttributeSet>();
            for (var i = entry.Value.Count - 1; i >= 0; i--)
            {
                var attSetDecl = entry.Value[i];
                var src = (XSLAttributeSet)attSetDecl.SourceElement;
                if (elements.Add(src))
                {
                    entries.Insert(0, attSetDecl);
                }
            }
            foreach (var decl in entries)
            {
                var src = (XSLAttributeSet)decl.SourceElement;
                streamable |= src.IsDeclaredStreamable;
                src.CompileDeclaration(compilation, decl);
                content.AddRange(src.ContainedInstructions);
                vis = src.Visibility;
                explicitVisibility = explicitVisibility || src.GetAttributeValue(NamespaceUri.Null, "visibility") is not null;
            }

            var aSet = index[entry.Key];
            aSet.IsDeclaredStreamable = streamable;
            var block = Block.MakeBlock(content);
            aSet.Body = block;
            var frame = new SlotManager();
            ExpressionTool.AllocateSlots(block, 0, frame);
            aSet.SetStackFrameMap(frame);
            var provenance = explicitVisibility ? VisibilityProvenance.Explicit : VisibilityProvenance.Defaulted;
            aSet.DeclaringComponent!.SetVisibility(vis, provenance);
            // (The Java checks streamability here: Saxon-EE only.)
        }
    }

    /// <summary>Adds the <c>xsl:attribute-set</c> declarations with a name to a list.</summary>
    /// <param name="name">The name.</param>
    /// <param name="list">The list.</param>
    protected internal void GetAttributeSets(StructuredQName name, IList<ComponentDeclaration> list)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        foreach (var decl in TopLevel)
        {
            if (decl.SourceElement is XSLAttributeSet t && t.AttributeSetName.Equals(name))
            {
                list.Add(decl);
            }
        }
    }

    /// <summary>Adjusts the visibility of components by applying the <c>xsl:expose</c> rules.</summary>
    /// <exception cref="XPathException">An <c>xsl:expose</c> makes a non-abstract component abstract.</exception>
    public void AdjustExposedVisibility()
    {
        var exposeDeclarations = new List<XSLExpose>(); // xsl:expose declarations in reverse order
        foreach (var decl in TopLevel)
        {
            if (decl.SourceElement is XSLExpose expose)
            {
                exposeDeclarations.Insert(0, expose);
            }
        }
        if (exposeDeclarations.Count == 0)
        {
            return;
        }

        var pool = Configuration.NamePool;
        foreach (var component in StylesheetPackage.ComponentIndex.Values)
        {
            var fp = component.ComponentKind;
            if (fp == StandardNames.XslMode && ((Mode)component.Actor).IsUnnamedMode)
            {
                continue;
            }
            var exactNameTest = new ComponentTest(fp, new SpecificQNameTest(component.Actor.ComponentName, pool), -1);
            ComponentTest? exactFunctionTest = null;
            if (fp == StandardNames.XslFunction)
            {
                var fn = (UserFunction)component.Actor;
                exactFunctionTest = new ComponentTest(fp, new SpecificQNameTest(fn.FunctionName, pool), fn.Arity);
            }
            var matched = false;
            foreach (var exposure in exposeDeclarations)
            {
                var explicitComponentTests = exposure.ExplicitComponentTests;
                if (explicitComponentTests.Contains(exactNameTest) ||
                    (exactFunctionTest is not null && explicitComponentTests.Contains(exactFunctionTest)))
                {
                    component.SetVisibility(exposure.Visibility, VisibilityProvenance.Exposed);
                    matched = true;
                    break;
                }
            }
            if (!matched && component.VisibilityProvenance == VisibilityProvenance.Defaulted)
            {
                matched = LookForMatchingWildcard(exposeDeclarations, component, matched);
                if (!matched)
                {
                    LookForAnyWildcard(exposeDeclarations, component);
                }
            }
        }
    }

    private static void LookForAnyWildcard(List<XSLExpose> exposeDeclarations, Component component)
    {
        foreach (var exposure in exposeDeclarations)
        {
            foreach (var test in exposure.WildcardComponentTests)
            {
                if (test.Matches(component.Actor))
                {
                    CheckNotMadeAbstract(exposure, component);
                    component.SetVisibility(exposure.Visibility, VisibilityProvenance.Exposed);
                    return;
                }
            }
        }
    }

    private static bool LookForMatchingWildcard(List<XSLExpose> exposeDeclarations, Component component, bool matched)
    {
        // Look for a matching wildcard
        foreach (var exposure in exposeDeclarations)
        {
            foreach (var test in exposure.WildcardComponentTests)
            {
                if (test.IsPartialWildcard && test.Matches(component.Actor))
                {
                    CheckNotMadeAbstract(exposure, component);
                    component.SetVisibility(exposure.Visibility, VisibilityProvenance.Exposed);
                    return true;
                }
            }
        }
        return matched;
    }

    private static void CheckNotMadeAbstract(XSLExpose exposure, Component component)
    {
        if (exposure.Visibility == Visibility.Abstract && component.Visibility != Visibility.Abstract)
        {
            throw new XPathException("The non-abstract component " + component.Actor.SymbolicName +
                                     " cannot be made abstract by means of xsl:expose", "XTSE3025")
                .WithLocation(exposure);
        }
    }

    /// <summary>Checks a mode declaration against modes in used packages.</summary>
    /// <param name="decl">The declaration.</param>
    public void IndexMode(ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var sourceMode = (XSLMode)decl.SourceElement;
        var modeName = sourceMode.ObjectName;
        if (modeName is null)
        {
            return; // Not a named mode
        }
        var other = StylesheetPackage.RuleManager!.ObtainMode(modeName, false);
        var otherPackage = other?.DeclaringComponent?.DeclaringPackage;
        if (other is not null && otherPackage != StylesheetPackage)
        {
            sourceMode.CompileError("Mode " + modeName.DisplayName +
                                    " conflicts with a public mode declared in package " + otherPackage?.PackageName, "XTSE3050");
        }
    }

    /// <summary>
    /// Checks that a template rule can be added to a mode: one declared in another package
    /// needs to be in an <c>xsl:override</c> of the <c>xsl:use-package</c> that uses a non-final mode.
    /// </summary>
    /// <param name="template">The template rule.</param>
    /// <param name="mode">The mode.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "An instance method, as in the Java")]
    public bool CheckAcceptableModeForPackage(XSLTemplate template, Mode mode)
    {
        if (template is null)
        {
            throw new ArgumentNullException(nameof(template));
        }
        if (mode?.DeclaringComponent is null)
        {
            return true;
        }
        var templatePack = template.ContainingPackage;
        var modePack = mode.DeclaringComponent.DeclaringPackage;
        if (modePack is not null && templatePack != modePack)
        {
            bool bad;
            if (template.Parent is not XSLOverride parent)
            {
                bad = true;
            }
            else if (parent.Parent is not XSLUsePackage grandParent)
            {
                bad = true;
            }
            else
            {
                var usedMode = grandParent.UsedPackage?.GetComponent(mode.SymbolicName);
                bad = usedMode is null || usedMode.Visibility == Visibility.Final;
            }
            if (!bad)
            {
                return true;
            }
            template.CompileError("A template rule cannot be added to a mode declared in a used package " +
                                  "unless the xsl:template declaration appears within an xsl:override child of the appropriate xsl:use-package element",
                                  "XTSE3050");
            return false;
        }
        return true;
    }

    // Saxon-HE has no schema-aware processing; the Java looks for xsl:import-schema only when
    // the configuration is licensed for it.
    private static void CheckForSchemaAwareness()
    {
    }

    /// <summary>Records a namespace alias.</summary>
    /// <param name="node">The <c>xsl:namespace-alias</c> declaration.</param>
    protected internal void AddNamespaceAlias(ComponentDeclaration node)
    {
        _namespaceAliasList!.Add(node);
        _numberOfAliases++;
    }

    /// <summary>The binding a namespace is aliased to, or null.</summary>
    /// <param name="uri">The stylesheet namespace.</param>
    protected internal NamespaceBinding? GetNamespaceAlias(NamespaceUri uri) =>
        _namespaceAliasMap.TryGetValue(uri, out var b) ? b : null;

    /// <summary>Whether a namespace is the result namespace of some alias.</summary>
    /// <param name="uri">The namespace.</param>
    protected internal bool IsAliasResultNamespace(NamespaceUri uri) => _aliasResultUriSet.Contains(uri);

    private void CollectNamespaceAliases()
    {
        _namespaceAliasMap = new Dictionary<NamespaceUri, NamespaceBinding>(_numberOfAliases);
        _aliasResultUriSet = [];
        var aliasesAtThisPrecedence = new HashSet<NamespaceUri>();
        var currentPrecedence = -1;
        // Note that we are processing the list in reverse stylesheet order,
        // that is, highest precedence first.
        for (var i = 0; i < _numberOfAliases; i++)
        {
            var decl = _namespaceAliasList![i];
            var xna = (XSLNamespaceAlias)decl.SourceElement;
            var scode = xna.StylesheetUri;
            var resultBinding = xna.ResultNamespaceBinding;
            var prec = decl.Precedence;

            // check that there isn't a conflict with another xsl:namespace-alias
            // at the same precedence
            if (currentPrecedence != prec)
            {
                currentPrecedence = prec;
                aliasesAtThisPrecedence.Clear();
            }
            if (aliasesAtThisPrecedence.Contains(scode) && _namespaceAliasMap[scode].NamespaceUri != resultBinding.NamespaceUri)
            {
                xna.CompileError("More than one alias is defined for the same namespace", "XTSE0810");
            }
            if (!_namespaceAliasMap.ContainsKey(scode))
            {
                _namespaceAliasMap[scode] = resultBinding;
                _aliasResultUriSet.Add(resultBinding.NamespaceUri);
            }
            aliasesAtThisPrecedence.Add(scode);
        }
        _namespaceAliasList = null; // throw it in the garbage
    }

    /// <summary>Whether there are any namespace aliases.</summary>
    protected internal bool HasNamespaceAliases => _numberOfAliases > 0;

    /// <summary>
    /// The serialization parameters of the unnamed output format (with a null name) or of a
    /// named one, gathered from all its <c>xsl:output</c> declarations.
    /// </summary>
    /// <param name="formatQName">The format's name, or null.</param>
    /// <exception cref="XPathException">A conflict between declarations.</exception>
    public OutputProperties GatherOutputProperties(StructuredQName? formatQName)
    {
        var found = formatQName is null;
        var details = new OutputProperties(Configuration.DefaultSerializationProperties);
        var precedences = new Dictionary<string, int>(10);
        for (var i = TopLevel.Count - 1; i >= 0; i--)
        {
            var decl = TopLevel[i];
            if (decl.SourceElement is XSLOutput xo &&
                (formatQName is null ? xo.FormatQName is null : formatQName.Equals(xo.FormatQName)))
            {
                found = true;
                xo.GatherOutputProperties(details, precedences, decl.Precedence);
            }
        }
        if (!found)
        {
            CompileError("Requested output format " + formatQName!.DisplayName + " has not been defined", "XTDE1460");
        }
        return details;
    }

    /// <summary>Compiles the package's declarations, and builds what is needed at run time.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="XPathException">A static error.</exception>
    protected internal void Compile(Compilation compilation)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        try
        {
            // Register template rules with the rule manager
            var allowImplicit = !StylesheetPackage.IsDeclaredModes;
            foreach (var decl in TopLevel)
            {
                var snode = decl.SourceElement;
                if (snode is XSLMode)
                {
                    RuleManager.ObtainMode(snode.ObjectName, true);
                }
                if (allowImplicit)
                {
                    RegisterImplicitModes(snode, RuleManager);
                }
            }
            RuleManager.CheckConsistency();

            foreach (var decl in TopLevel)
            {
                var snode = decl.SourceElement;
                if (snode is XSLTemplate template)
                {
                    template.Register(decl);
                }
                if (snode is XSLMode)
                {
                    foreach (var n in snode.Children())
                    {
                        if (n is XSLTemplate t)
                        {
                            t.Register(decl);
                        }
                    }
                }
            }

            // Adjust the visibility of components based on xsl:expose declarations
            AdjustExposedVisibility();

            // Call compile method for each top-level object in the stylesheet
            // Note, some declarations (templates) need to be compiled repeatedly if the module
            // is imported repeatedly; others (variables, functions) do not
            foreach (var decl in TopLevel)
            {
                var snode = decl.SourceElement;
                if (!snode.IsActionCompleted(StyleElement.ActionCompile))
                {
                    snode.SetActionCompleted(StyleElement.ActionCompile);
                    snode.CompileDeclaration(compilation, decl);
                }
            }

            // Type-check functions. This is done after all functions are compiled, so that
            // the static types of all function calls are known.
            foreach (var decl in _functionIndex.Values)
            {
                var node = decl.SourceElement;
                if (!node.IsActionCompleted(StyleElement.ActionTypecheck))
                {
                    node.SetActionCompleted(StyleElement.ActionTypecheck);
                    if (node.Visibility != Visibility.Abstract)
                    {
                        ((XSLFunction)node).CompiledFunction.TypeCheck(node.MakeExpressionVisitor());
                    }
                }
            }

            if (compilation.ErrorCount > 0)
            {
                // not much point carrying on
                return;
            }

            OptimizeTopLevel();

            // optimize functions that aren't overridden
            foreach (var decl in _functionIndex.Values)
            {
                var node = decl.SourceElement;
                if (!node.IsActionCompleted(StyleElement.ActionOptimize))
                {
                    node.SetActionCompleted(StyleElement.ActionOptimize);
                    ((IStylesheetComponent)node).Optimize(decl);
                }
            }

            DecimalFormatManager.CheckConsistency();

            // Build the index of template rules
            RuleManager.ComputeRankings();
            // (The Java inverts streamable templates and optimizes rule sets: Saxon-EE only.)

            // Build a run-time function library. This supports the use of function-available()
            // with a dynamic argument, and extensions such as saxon:evaluate(). The run-time
            // function library differs from the compile-time function library in that both
            // the StylesheetFunctionLibrary's are replaced by ExecutableFunctionLibrary's.
            // This reduces the dependence on the stylesheet tree at run-time.
            var config = Configuration;
            var overriding = new ExecutableFunctionLibrary(config);
            var underriding = new ExecutableFunctionLibrary(config);
            foreach (var decl in StylesheetPackage.ComponentIndex.Values)
            {
                if (decl.Actor is UserFunction f)
                {
                    if (f.IsOverrideExtensionFunction)
                    {
                        overriding.AddFunction(f);
                    }
                    else
                    {
                        underriding.AddFunction(f);
                    }
                }
            }
            StylesheetPackage.SetFunctionLibraryDetails(null, overriding, underriding);

            // Allocate binding slots to named templates
            foreach (var decl in TopLevel)
            {
                if (decl.SourceElement is XSLTemplate { CompiledNamedTemplate: { } proc } && proc.TemplateName is null)
                {
                    proc.AllocateAllBindingSlots(StylesheetPackage);
                }
            }

            // Allocate binding slots in component references
            foreach (var decl in new List<Component>(StylesheetPackage.ComponentIndex.Values))
            {
                decl.Actor?.AllocateAllBindingSlots(StylesheetPackage);
            }
            // Allocate binding slots in key definitions
            foreach (var keySet in KeyManager.AllKeyDefinitionSets)
            {
                foreach (var keyDef in keySet.KeyDefinitions)
                {
                    keyDef.MakeDeclaringComponent(Visibility.Private, StylesheetPackage);
                    keyDef.AllocateAllBindingSlots(StylesheetPackage);
                }
            }
            // Allocate binding slots in accumulators
            if (AccumulatorManager is { } accMan)
            {
                foreach (var acc in accMan.AllAccumulators)
                {
                    acc.AllocateAllBindingSlots(StylesheetPackage);
                }
            }
        }
        catch (Exception err) when (err is not XPathException && compilation.ErrorCount > 0)
        {
            // if errors have been reported, any exception is a consequence of them
        }
    }

    // Declares modes named in mode attributes, where modes needn't be declared.
    private void RegisterImplicitModes(StyleElement element, RuleManager manager)
    {
        if (element is XSLApplyTemplates or XSLTemplate)
        {
            var modeAtt = element.GetAttributeValue("mode");
            if (modeAtt is not null)
            {
                foreach (var s in System.Text.RegularExpressions.Regex.Split(Whitespace.Trim(modeAtt), "[ \t\n\r]+"))
                {
                    if (!s.StartsWith("#", StringComparison.Ordinal))
                    {
                        var modeName = element.MakeQName(s, null, "mode");
                        var sName = new SymbolicName(StandardNames.XslMode, modeName);
                        if (StylesheetPackage.ComponentIndex.TryGetValue(sName, out var existing) &&
                            existing.DeclaringPackage != StylesheetPackage)
                        {
                            if (element is XSLTemplate && element.Parent is not XSLOverride)
                            {
                                element.CompileError("A template rule cannot be added to a mode declared in a used package " +
                                                     "unless the xsl:template declaration appears within an xsl:override child of the appropriate xsl:use-package element",
                                                     "XTSE3050");
                            }
                        }
                        else
                        {
                            manager.ObtainMode(modeName, true);
                        }
                    }
                }
            }
        }
        foreach (var child in element.Children())
        {
            if (child is StyleElement se)
            {
                RegisterImplicitModes(se, manager);
            }
        }
    }

    /// <summary>Optimizes the top-level declarations other than functions.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void OptimizeTopLevel()
    {
        // Optimize the body of each top-level object (except functions)
        foreach (var decl in TopLevel)
        {
            var node = decl.SourceElement;
            if (node is IStylesheetComponent component && node is not XSLFunction &&
                !node.IsActionCompleted(StyleElement.ActionOptimize))
            {
                node.SetActionCompleted(StyleElement.ActionOptimize);
                component.Optimize(decl);
            }
            if (node is XSLTemplate template)
            {
                template.AllocatePatternSlotNumbers();
            }
        }
    }

    /// <summary>Reports a static error, at the package's outermost element.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code.</param>
    protected internal void CompileError(string message, string errorCode) => CompileError(new XPathException(message, errorCode));

    /// <summary>Reports a static error, at the package's outermost element.</summary>
    /// <param name="error">The error.</param>
    protected internal void CompileError(XPathException error)
    {
        if (error is null)
        {
            throw new ArgumentNullException(nameof(error));
        }
        error.IsStaticError = true;
        RootElement.CompileError(error);
    }

    /// <summary>Does the actions waiting until every declaration is compiled.</summary>
    /// <exception cref="XPathException">An action fails.</exception>
    protected internal void Fixup()
    {
        foreach (var a in _fixupActions)
        {
            a();
        }
    }

    /// <summary>Completes the package.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    protected internal void Complete() => StylesheetPackage.Complete();

    /// <summary>The slot manager for global variables (none: each has its own).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "An instance property, as in the Java")]
    public SlotManager? SlotManager => null;

    /// <summary>A global variable with the same select expression (Saxon-EE only; always null).</summary>
    /// <param name="selectExpression">The expression.</param>
    public GlobalVariable? GetEquivalentVariable(Expression selectExpression) => null;

    /// <summary>Adds a global variable made by the optimizer, as a private component.</summary>
    /// <param name="variable">The variable.</param>
    public void AddGlobalVariable(GlobalVariable variable) => AddGlobalVariable(variable, Visibility.Private);

    /// <summary>Adds a global variable made by the optimizer, as a component with a visibility.</summary>
    /// <param name="variable">The variable.</param>
    /// <param name="visibility">The visibility.</param>
    public void AddGlobalVariable(GlobalVariable variable, Visibility visibility)
    {
        if (variable is null)
        {
            throw new ArgumentNullException(nameof(variable));
        }
        var component = variable.MakeDeclaringComponent(visibility, StylesheetPackage);
        variable.PackageData ??= StylesheetPackage;
        if (visibility == Visibility.Hidden)
        {
            StylesheetPackage.AddHiddenComponent(component);
        }
        else
        {
            StylesheetPackage.ComponentIndex[new SymbolicName(StandardNames.XslVariable, variable.VariableQName)] = component;
        }
    }
}
