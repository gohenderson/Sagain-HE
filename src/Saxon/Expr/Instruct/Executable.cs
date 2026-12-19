// Ported from net/sf/saxon/expr/instruct/Executable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A compiled query, stylesheet or XPath expression as a whole: the run-time information
/// shared by all its parts.
/// </summary>
internal class Executable
{
    private readonly List<PackageData> _packages = [];

    /// <summary>An executable for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public Executable(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>The top-level package.</summary>
    public PackageData? TopLevelPackage { get; set; }

    /// <summary>Adds a package.</summary>
    /// <param name="data">The package.</param>
    public void AddPackage(PackageData data) => _packages.Add(data);

    /// <summary>The packages added.</summary>
    public IEnumerable<PackageData> Packages => _packages;

    /// <summary>The library containing all the functions available at run time (for <c>function-lookup()</c>, for example).</summary>
    public Functions.FunctionLibraryList? FunctionLibrary { get; set; }

    /// <summary>The host language.</summary>
    public HostLanguage HostLanguage { get; set; } = HostLanguage.XSLT;

    /// <summary>Whether the executable is schema-aware.</summary>
    public bool IsSchemaAware { get; set; }

    private readonly Dictionary<StructuredQName, GlobalParam> _globalParams = [];
    private Dictionary<NamespaceUri, List<QueryModule>>? _queryLibraryModules;
    private HashSet<string>? _queryLocationHintsProcessed;
    private OutputProperties? _defaultOutputProperties;

    /// <summary>Sets the default serialization parameters.</summary>
    /// <param name="properties">The parameters.</param>
    public void SetDefaultOutputProperties(OutputProperties properties) => _defaultOutputProperties = properties;

    /// <summary>The serialization parameters of the principal result, with the character maps.</summary>
    public SerializationProperties PrimarySerializationProperties =>
        new(_defaultOutputProperties ??= new OutputProperties(), CharacterMapIndex);

    /// <summary>A copy of the default serialization parameters (with them as its defaults).</summary>
    public OutputProperties GetOutputProperties() => new(_defaultOutputProperties);

    private CharacterMapIndex? _characterMapIndex;
    private Dictionary<StructuredQName, OutputProperties>? _outputDeclarations;

    /// <summary>The character maps (XSLT), made empty when first asked for.</summary>
    public CharacterMapIndex CharacterMapIndex
    {
        get => _characterMapIndex ??= new CharacterMapIndex();
        set => _characterMapIndex = value;
    }

    /// <summary>Sets the serialization parameters of a named output declaration (XSLT <c>xsl:output</c> with a name).</summary>
    /// <param name="qName">The output format's name.</param>
    /// <param name="properties">The parameters.</param>
    public void SetOutputProperties(StructuredQName qName, OutputProperties properties) =>
        (_outputDeclarations ??= new Dictionary<StructuredQName, OutputProperties>(5))[qName] = properties;

    /// <summary>The serialization parameters of a named output declaration, or null if there's none.</summary>
    /// <param name="qName">The output format's name.</param>
    public OutputProperties? GetOutputProperties(StructuredQName qName) =>
        _outputDeclarations is not null && _outputDeclarations.TryGetValue(qName, out var p) ? p : null;

    /// <summary>Whether the executable may write secondary results (XSLT <c>xsl:result-document</c>).</summary>
    public bool CreatesSecondaryResult { get; set; }

    /// <summary>Adds an XQuery library module.</summary>
    /// <param name="module">The module.</param>
    public void AddQueryLibraryModule(QueryModule module)
    {
        if (module is null)
        {
            throw new ArgumentNullException(nameof(module));
        }
        _queryLibraryModules ??= new Dictionary<NamespaceUri, List<QueryModule>>(5);
        var uri = module.ModuleNamespace!;
        if (!_queryLibraryModules.TryGetValue(uri, out var existing))
        {
            _queryLibraryModules[uri] = [module];
        }
        else if (!existing.Contains(module))
        {
            existing.Add(module);
        }
    }

    /// <summary>The library modules with a module namespace, or null if there are none.</summary>
    /// <param name="ns">The namespace.</param>
    public IReadOnlyList<QueryModule>? GetQueryLibraryModules(NamespaceUri ns) =>
        _queryLibraryModules is not null && _queryLibraryModules.TryGetValue(ns, out var list) ? list : null;

    /// <summary>The module with a system ID: the top module, or one of the library modules; or null.</summary>
    /// <param name="systemId">The system ID.</param>
    /// <param name="topModule">The top module.</param>
    public QueryModule? GetQueryModuleWithSystemId(string systemId, QueryModule topModule)
    {
        if (systemId == (topModule ?? throw new ArgumentNullException(nameof(topModule))).SystemId)
        {
            return topModule;
        }
        foreach (var sqc in GetQueryLibraryModules())
        {
            var uri = sqc.SystemId;
            if (uri is not null && uri == systemId)
            {
                return sqc;
            }
        }
        return null;
    }

    /// <summary>All the library modules.</summary>
    public IReadOnlyList<QueryModule> GetQueryLibraryModules()
    {
        if (_queryLibraryModules is null)
        {
            return [];
        }
        var modules = new List<QueryModule>();
        foreach (var queryModules in _queryLibraryModules.Values)
        {
            modules.AddRange(queryModules);
        }
        return modules;
    }

    /// <summary>Records that a module location hint has been processed.</summary>
    /// <param name="uri">The location hint.</param>
    public void AddQueryLocationHintProcessed(string uri) => (_queryLocationHintsProcessed ??= []).Add(uri);

    /// <summary>Whether a module location hint has been processed.</summary>
    /// <param name="uri">The location hint.</param>
    public bool IsQueryLocationHintProcessed(string uri) =>
        _queryLocationHintsProcessed is not null && _queryLocationHintsProcessed.Contains(uri);

    /// <summary>
    /// Fixes up the modules of a query once they're all parsed: binds forward references to
    /// variables and functions, checks for circular definitions, and compiles, type-checks and
    /// optimizes the global variables and functions.
    /// </summary>
    /// <param name="main">The main module.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void FixupQueryModules(QueryModule main)
    {
        if (main is null)
        {
            throw new ArgumentNullException(nameof(main));
        }
        // bind forward references to variables
        main.BindUnboundVariables();
        foreach (var env in GetQueryLibraryModules())
        {
            env.BindUnboundVariables();
        }
        var varDefinitions = main.FixupGlobalVariables(main.GlobalStackFrameMap);
        // The Java then calls bindUnboundFunctionCalls on each module, which does nothing:
        // calls are bound when their functions are compiled.
        // The checks for circularities have to come before functions are compiled and optimized,
        // as function inlining can eliminate them (tests K-InternalVariablesWith-17, errata8-002).
        QueryModule.CheckForCircularities(varDefinitions, main.GlobalFunctionLibrary);
        main.FixupGlobalFunctions();
        main.TypeCheckGlobalVariables(varDefinitions);
        main.OptimizeGlobalFunctions();
    }

    /// <summary>Registers a parameter that must be supplied.</summary>
    /// <param name="param">The parameter.</param>
    public void RegisterGlobalParameter(GlobalParam param) =>
        _globalParams[(param ?? throw new ArgumentNullException(nameof(param))).VariableQName] = param;

    /// <summary>The parameters that must be supplied, by name.</summary>
    public IReadOnlyDictionary<StructuredQName, GlobalParam> GlobalParameters => _globalParams;

    /// <summary>A required parameter, or null.</summary>
    /// <param name="name">The parameter's name.</param>
    public GlobalParam? GetGlobalParameter(StructuredQName name) => _globalParams.TryGetValue(name, out var p) ? p : null;

    /// <summary>Checks the supplied parameters: nothing to check here (XSLT checks its static parameters).</summary>
    /// <param name="parameters">The parameters.</param>
    public virtual void CheckSuppliedParameters(GlobalParameterSet parameters)
    {
    }

    /// <summary>What the query or stylesheet requires of its global context item, if anything.</summary>
    public GlobalContextRequirement? GlobalContextRequirement { get; set; }

    /// <summary>
    /// Checks the global context value against the requirement, supplying the default value
    /// (XQuery) if there's none.
    /// </summary>
    /// <param name="contextValue">The value supplied, or null.</param>
    /// <param name="context">The dynamic context, for evaluating the default.</param>
    /// <returns>The global context value, or null.</returns>
    /// <exception cref="XPathException">The value doesn't meet the requirement.</exception>
    public IGroundedValue? CheckInitialContextValue(IGroundedValue? contextValue, IXPathContext context)
    {
        var requirement = GlobalContextRequirement;
        if (requirement is null)
        {
            return contextValue;
        }
        if (contextValue is not null && requirement.ContextValueOptionality == Optionality.Prohibited)
        {
            throw new XPathException("The global context value is required to be absent", "XPDY0002");
        }
        var th = Configuration.TypeHierarchy;
        if (contextValue is null)
        {
            if (requirement.ContextValueOptionality == Optionality.Required)
            {
                // Bug 30173 allocates an error code
                throw new XPathException("A global context item is required, but none has been supplied", "XTDE3086");
            }
            if (requirement.DefaultValue is not null)
            {
                // XQuery only
                try
                {
                    contextValue = SequenceExtent.From(requirement.DefaultValue.Iterate(context));
                }
                catch (XPathException e)
                {
                    // XPDY0002 here means the default value depends on the context item: a circularity
                    if (e.HasErrorCode("XPDY0002") && !e.Message.Contains("last()") && !e.Message.Contains("position()"))
                    {
                        e.SetErrorCode("XQDY0054");
                    }
                    throw;
                }
            }
        }
        if (contextValue is not null)
        {
            var top = TopLevelPackage!;
            // Issue 2040: for now, in 4.0, coerce if there's only one required item type
            if (top.HostLanguageVersion >= 40)
            {
                var type = requirement.RequiredTypes[0];
                var rules = CoercionRules.ForVersion(Configuration, top.HostLanguageVersion);
                var errorCode = top.HostLanguage == HostLanguage.XSLT ? "XTTE0590" : "XPTY0004";
                contextValue = rules.Coerce(contextValue, type, SequenceType.AnySequence, Configuration,
                    () => new RoleDiagnostic(RoleDiagnostic.Misc, "defaulted global context item", 0, errorCode),
                    Loc.None).Materialize();
            }
            foreach (var type in requirement.RequiredTypes)
            {
                if (!type.Matches(contextValue))
                {
                    if (contextValue.Length == 0)
                    {
                        throw new XPathException("The global context item must not be an empty sequence", "XPTY0004")
                            .AsTypeError();
                    }
                    var role = new RoleDiagnostic(RoleDiagnostic.Misc, "defaulted global context item", 0);
                    throw new XPathException(role.ComposeErrorMessage(type.PrimaryType, contextValue.Head()!, th), "XPTY0004");
                }
            }
        }
        return contextValue;
    }

    /// <summary>Writes the global variables of every package to an expression presenter.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExplainGlobalVariables(ExpressionPresenter presenter)
    {
        presenter.StartElement("globalVariables");
        foreach (var pack in Packages)
        {
            foreach (var v in pack.GlobalVariableList)
            {
                v.Export(presenter);
            }
        }
        presenter.EndElement();
    }
}
