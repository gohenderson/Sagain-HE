// Ported from net/sf/saxon/query/QueryModule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Functions.Registry;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;
using NamespaceConstant = Saxon.Lib.NamespaceConstant;

namespace Saxon.Query;

/// <summary>
/// The static context of a query module, main or library: its prolog's declarations, and the
/// namespaces in scope while it's parsed.
/// </summary>
/// <remarks>
/// Not ported: schema imports and validation (Saxon-EE), XQuery Update, tracing (code
/// injectors), the error reporter (static errors are thrown, not reported), type aliases,
/// keys and <c>getForwardReferenceCount</c>.
/// </remarks>
public class QueryModule : IStaticContext
{
    private readonly Dictionary<string, NamespaceUri> _prologNamespaces = new(10);
    private readonly Stack<NamespaceMap> _constructedNamespaces = new();
    private readonly Dictionary<StructuredQName, GlobalVariable> _variables = new(10);
    private readonly Dictionary<StructuredQName, GlobalVariable>? _libraryVariables;
    private readonly Dictionary<StructuredQName, UndeclaredVariable> _undeclaredVariables = new(5);
    private readonly HashSet<NamespaceUri> _importedModuleNamespaces = new();
    private readonly HashSet<QueryModule> _importedModules = [];
    private readonly QueryModule _topModule;
    private FunctionLibraryList _functionLibraryList = new();
    private XQueryFunctionLibrary? _globalFunctionLibrary;
    private int _localFunctionLibraryNr;
    private int _importedFunctionLibraryNr;
    private NamespaceUri _defaultFunctionNamespace = NamespaceUri.Fn;
    private NamespaceUri _defaultElementNamespace = NamespaceUri.Null;
    private bool _fixedDefaultElementNamespace;
    private string? _defaultCollationName;
    private int _revalidationMode = Validation.Skip;
    private SequenceType _requiredContextValueType = SequenceType.SingleItem;
    private DecimalFormatManager? _decimalFormatManager;
    private RetainedStaticContext? _moduleStaticContext;
    private ILocation _moduleLocation = Loc.None;
    private OptimizerOptions _optimizerOptions;
    private int _languageLevel;
    private Uri? _locationUri;

    /// <summary>The main module of a query.</summary>
    /// <param name="sqc">The static context the user supplied.</param>
    /// <exception cref="XPathException">The base URI isn't a valid URI.</exception>
    public QueryModule(StaticQueryContext sqc)
    {
        if (sqc is null)
        {
            throw new ArgumentNullException(nameof(sqc));
        }
        Configuration = sqc.Configuration;
        IsMainModule = true;
        _topModule = this;
        _languageLevel = sqc.LanguageVersion;
        StaticBaseUri = sqc.BaseUri;
        _defaultCollationName = sqc.DefaultCollationName;
        if (StaticBaseUri is not null && !Uri.TryCreate(StaticBaseUri, UriKind.RelativeOrAbsolute, out _locationUri))
        {
            throw new XPathException("Invalid location URI: " + StaticBaseUri);
        }
        Executable = sqc.MakeExecutable();
        _optimizerOptions = sqc.OptimizerOptions;
        _libraryVariables = new Dictionary<StructuredQName, GlobalVariable>(10);
        Init(sqc);
        var pd = new PackageData(Configuration);
        pd.SetHostLanguage(HostLanguage.XQUERY, XPathVersion);
        pd.IsSchemaAware = IsSchemaAware;
        PackageData = pd;
        foreach (var variable in sqc.DeclaredGlobalVariables)
        {
            DeclareVariable(variable);
            pd.AddGlobalVariable(variable);
            variable.PackageData = pd;
            // Not in the Java, where a value that isn't atomic or empty has no retained static
            // context and compiling the query throws NullPointerException (SAXON-BUGS.md, 64).
            // A context of its own, not the module's shared one, which would be made here
            // before the prolog declares its namespaces.
            if (variable.Body is { LocalRetainedStaticContext: null } body)
            {
                body.SetRetainedStaticContextLocally(new RetainedStaticContext(this));
            }
        }
        Executable.TopLevelPackage = pd;
        Executable.AddPackage(pd);
        _moduleLocation = sqc.ModuleLocation ?? new Loc(sqc.SystemId, 1, -1);
        _optimizerOptions = sqc.OptimizerOptions;
        UnprefixedElementMatchingPolicy = sqc.UnprefixedElementMatchingPolicy;
    }

    /// <summary>A library module, imported by another module.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="importer">The module that imports it.</param>
    public QueryModule(Configuration config, QueryModule importer)
    {
        if (importer is null)
        {
            throw new ArgumentNullException(nameof(importer));
        }
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        _topModule = importer._topModule;
        Init(importer.UserQueryContext);
        PackageData = importer.PackageData;
        _optimizerOptions = importer._optimizerOptions;
    }

    private void Init(StaticQueryContext? sqc)
    {
        UserQueryContext = sqc;
        ModuleNamespace = null;
        if (sqc is not null)
        {
            IsInheritNamespaces = sqc.IsInheritNamespaces;
            IsPreserveNamespaces = sqc.IsPreserveNamespaces;
            IsPreserveBoundarySpace = sqc.IsPreserveBoundarySpace;
            IsEmptyLeast = sqc.IsEmptyLeast;
            _defaultFunctionNamespace = sqc.DefaultFunctionNamespace;
            _defaultElementNamespace = sqc.DefaultElementNamespace;
            _defaultCollationName = sqc.DefaultCollationName;
            ConstructionMode = sqc.ConstructionMode;
            if (ConstructionMode == Validation.Preserve && !StaticQueryContext.IsSchemaAware)
            {
                // if not schema-aware, construction mode preserve has the same effect as strip
                ConstructionMode = Validation.Strip;
            }
            _requiredContextValueType = sqc.RequiredContextValueType;
            CodeInjector = sqc.CodeInjector;
            _optimizerOptions = sqc.OptimizerOptions;
        }
    }

    /// <summary>What adds tracing code to the module's functions and query body, or null for none.</summary>
    public ICodeInjector? CodeInjector { get; private set; }

    /// <summary>
    /// Makes the function libraries: the built-in functions, constructor functions, the
    /// functions declared in this module and those of the modules it imports.
    /// </summary>
    public void InitializeFunctionLibraries()
    {
        var sqc = UserQueryContext!;
        var config = Configuration;
        if (IsTopLevelModule)
        {
            _globalFunctionLibrary = new XQueryFunctionLibrary(config);
        }
        _functionLibraryList = new FunctionLibraryList();
        _functionLibraryList.AddFunctionLibrary(BuiltInFunctionSet);
        _functionLibraryList.AddFunctionLibrary(config.GetBuiltInExtensionLibraryList(sqc.LanguageVersion));
        _functionLibraryList.AddFunctionLibrary(new ConstructorFunctionLibrary(config));
        _localFunctionLibraryNr = _functionLibraryList.AddFunctionLibrary(new XQueryFunctionLibrary(config));
        _importedFunctionLibraryNr = _functionLibraryList.AddFunctionLibrary(
            new ImportedFunctionLibrary(this, TopLevelModule.GlobalFunctionLibrary));
        // The Java then adds the static context's extension function library, which isn't
        // ported, before the integrated extension functions; Saxon-HE has no extension binders.
        _functionLibraryList.AddFunctionLibrary(config.IntegratedFunctionLibrary);
    }

    /// <summary>The built-in functions (XQuery Update's functions aren't ported).</summary>
    public BuiltInFunctionSet BuiltInFunctionSet => Configuration.GetXPathFunctionSet(_languageLevel);

    /// <inheritdoc/>
    public Configuration Configuration { get; }

    /// <inheritdoc/>
    public PackageData PackageData { get; set; } = null!;

    /// <summary>Whether this is the query's top-level module, the main module.</summary>
    public bool IsTopLevelModule => this == _topModule;

    /// <summary>Whether this is a main module (or a library module).</summary>
    public bool IsMainModule { get; set; }

    /// <summary>Whether the query is schema-aware (never, in Saxon-HE).</summary>
    public bool IsSchemaAware => Executable!.IsSchemaAware;

    /// <inheritdoc/>
    public OptimizerOptions OptimizerOptions => _optimizerOptions;

    /// <inheritdoc/>
    public RetainedStaticContext MakeRetainedStaticContext()
    {
        // The retained static context is shared by expressions within the module, unless
        // there are namespaces declared on constructed elements
        if (_constructedNamespaces.Count == 0)
        {
            return _moduleStaticContext ??= new RetainedStaticContext(this);
        }
        return new RetainedStaticContext(this);
    }

    /// <summary>Whether namespaces are inherited by copied elements (<c>declare copy-namespaces</c>).</summary>
    public bool IsInheritNamespaces { get; set; } = true;

    /// <summary>Whether namespaces are kept on copied elements (<c>declare copy-namespaces</c>).</summary>
    public bool IsPreserveNamespaces { get; set; } = true;

    /// <summary>The construction mode, <see cref="Validation.Preserve"/> or <see cref="Validation.Strip"/>.</summary>
    public int ConstructionMode { get; set; } = Validation.Preserve;

    /// <summary>Whether boundary whitespace is kept in element constructors (<c>declare boundary-space</c>).</summary>
    public bool IsPreserveBoundarySpace { get; set; }

    /// <summary>Whether empty sequences sort first by default (<c>declare default order empty</c>).</summary>
    public bool IsEmptyLeast { get; set; } = true;

    /// <summary>All the functions declared in the query: kept by the top-level module only.</summary>
    public XQueryFunctionLibrary GlobalFunctionLibrary => _globalFunctionLibrary!;

    /// <summary>The library of the functions in the namespaces this module imports.</summary>
    public ImportedFunctionLibrary ImportedFunctionLibrary =>
        (ImportedFunctionLibrary)_functionLibraryList.Get(_importedFunctionLibraryNr);

    /// <summary>Records that the module imports a module namespace.</summary>
    /// <param name="uri">The namespace.</param>
    public void AddImportedNamespace(NamespaceUri uri)
    {
        _importedModuleNamespaces.Add(uri);
        ImportedFunctionLibrary.AddImportedNamespace(uri);
    }

    /// <summary>Whether the module imports a module namespace.</summary>
    /// <param name="uri">The namespace.</param>
    public bool ImportsNamespace(NamespaceUri uri) => _importedModuleNamespaces.Contains(uri);

    /// <summary>The query's main module.</summary>
    public QueryModule TopLevelModule => _topModule;

    /// <summary>The executable the query is compiled into.</summary>
    public Executable? Executable { get; set; }

    /// <summary>The static context the user supplied.</summary>
    public StaticQueryContext? UserQueryContext { get; private set; }

    /// <inheritdoc/>
    public ILocation ContainingLocation => _moduleLocation;

    /// <summary>The module's namespace, for a library module; null for a main module.</summary>
    public NamespaceUri? ModuleNamespace { get; set; }

    /// <summary>The module's location, which identifies it.</summary>
    public Uri? LocationUri
    {
        get => _locationUri;
        set
        {
            _locationUri = value;
            _moduleLocation = new Loc(value?.OriginalString, 1, -1);
        }
    }

    /// <inheritdoc/>
    public string? SystemId => _locationUri?.OriginalString;

    /// <inheritdoc/>
    public string? StaticBaseUri { get; set; }

    /// <summary>The slots of the global variables.</summary>
    public SlotManager GlobalStackFrameMap => PackageData.GlobalSlotManager!;

    /// <summary>Declares a global variable in the module.</summary>
    /// <param name="variable">The variable.</param>
    /// <exception cref="XPathException">XQST0049: the variable is declared twice.</exception>
    public void DeclareVariable(GlobalVariable variable)
    {
        if (variable is null)
        {
            throw new ArgumentNullException(nameof(variable));
        }
        var key = variable.VariableQName;
        if (_variables.TryGetValue(key, out var oldVar) &&
            oldVar != variable && oldVar.UltimateOriginalVariable != variable.UltimateOriginalVariable)
        {
            var oldloc = " (see line " + oldVar.LineNumber;
            var oldSysId = oldVar.SystemId;
            if (oldSysId is not null && oldSysId != variable.SystemId)
            {
                oldloc += " in module " + oldVar.SystemId;
            }
            oldloc += ")";
            throw new XPathException("Duplicate definition of global variable " + key.DisplayName + oldloc)
                .WithErrorCode("XQST0049").AsStaticError().WithLocation(variable);
        }
        _variables[key] = variable;
        PackageData.AddGlobalVariable(variable);
        var libVars = _topModule._libraryVariables!;
        if (libVars.TryGetValue(key, out var old) &&
            old != variable && old.UltimateOriginalVariable != variable.UltimateOriginalVariable)
        {
            throw new XPathException("Duplicate definition of global variable " + key.DisplayName +
                                     " (see line " + old.LineNumber + " in module " + (old.SystemId ?? "null") + ')')
                .WithErrorCode("XQST0049").AsStaticError().WithLocation(variable);
        }
        if (!IsMainModule)
        {
            libVars[key] = variable;
        }
    }

    /// <summary>The variables declared in library modules.</summary>
    public IEnumerable<GlobalVariable> ImportedGlobalVariables => _libraryVariables!.Values;

    /// <summary>All the global variables of the query.</summary>
    public IEnumerable<GlobalVariable> AllGlobalVariables
    {
        get
        {
            if (IsMainModule)
            {
                var allVars = new List<GlobalVariable>(_libraryVariables!.Values);
                allVars.AddRange(_variables.Values);
                return allVars;
            }
            return _topModule.AllGlobalVariables;
        }
    }

    /// <summary>
    /// Compiles the global variables of this module and the library modules, giving each a slot.
    /// </summary>
    /// <param name="globalVariableMap">The slots of the global variables.</param>
    /// <returns>The variables.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public List<GlobalVariable> FixupGlobalVariables(SlotManager globalVariableMap)
    {
        if (globalVariableMap is null)
        {
            throw new ArgumentNullException(nameof(globalVariableMap));
        }
        var varDefinitions = new List<GlobalVariable>(20);
        var iters = new List<IEnumerable<GlobalVariable>> { _variables.Values, _libraryVariables!.Values };
        foreach (var iter in iters)
        {
            foreach (var variable in iter)
            {
                if (!varDefinitions.Contains(variable))
                {
                    var slot = globalVariableMap.AllocateSlotNumber(variable.VariableQName, null);
                    variable.Compile(Executable!, slot);
                    varDefinitions.Add(variable);
                }
            }
        }
        return varDefinitions;
    }

    /// <summary>The variables declared in this module.</summary>
    public IEnumerable<GlobalVariable> ModuleVariables => _variables.Values;

    /// <summary>Checks for circular definitions of global variables (XQDY0054 and the like).</summary>
    /// <param name="compiledVars">The variables.</param>
    /// <param name="globalFunctionLibrary">The query's functions.</param>
    /// <exception cref="XPathException">A circularity.</exception>
    public static void CheckForCircularities(List<GlobalVariable> compiledVars, XQueryFunctionLibrary globalFunctionLibrary)
    {
        if (compiledVars is null)
        {
            throw new ArgumentNullException(nameof(compiledVars));
        }
        List<object>? stack = null;
        foreach (var gv in compiledVars)
        {
            stack ??= [];
            gv?.LookForCycles(stack, globalFunctionLibrary);
        }
    }

    /// <summary>Type-checks the global variables, and the context value's default.</summary>
    /// <param name="compiledVars">The variables.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void TypeCheckGlobalVariables(List<GlobalVariable> compiledVars)
    {
        if (compiledVars is null)
        {
            throw new ArgumentNullException(nameof(compiledVars));
        }
        var visitor = ExpressionVisitor.Make(this);
        foreach (var compiledVar in compiledVars)
        {
            compiledVar.TypeCheck(visitor);
        }
        if (IsMainModule)
        {
            var gcr = Executable!.GlobalContextRequirement;
            if (gcr?.DefaultValue is { } defaultValue)
            {
                var info = Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
                gcr.DefaultValue = defaultValue.TypeCheck(visitor, info);
            }
        }
    }

    /// <inheritdoc/>
    public Expression BindVariable(StructuredQName qName)
    {
        if (qName is null)
        {
            throw new ArgumentNullException(nameof(qName));
        }
        if (!_variables.TryGetValue(qName, out var variable))
        {
            var uri = qName.NamespaceUri;
            if ((uri == NamespaceUri.Null && IsMainModule) || uri == ModuleNamespace || ImportsNamespace(uri))
            {
                var main = _topModule;
                if (!main._libraryVariables!.TryGetValue(qName, out variable))
                {
                    // If the namespace URI is that of this module, the variable may be declared
                    // later in the module, or in another module with the same namespace.
                    if (!_undeclaredVariables.TryGetValue(qName, out var uvar))
                    {
                        uvar = new UndeclaredVariable { PackageData = main.PackageData, VariableQName = qName };
                        _undeclaredVariables[qName] = uvar;
                    }
                    var forwardRef = new GlobalVariableReference(qName);
                    uvar.RegisterReference(forwardRef);
                    return forwardRef;
                }
                if (variable.IsPrivate)
                {
                    // Reference to a private variable in another module
                    StaticError("Variable $" + qName.DisplayName + " is private", "XPST0008");
                }
            }
            else
            {
                // If the namespace URI is not that of this module, nor an imported module, the
                // variable must be declared before use
                StaticError("Variable $" + qName.DisplayName + " has not been declared", "XPST0008");
            }
        }
        else if (variable.IsPrivate && (variable.SystemId is null || variable.SystemId != SystemId))
        {
            var message = "Variable $" + qName.DisplayName + " is private";
            if (variable.SystemId is null)
            {
                message += " (no base URI known)";
            }
            StaticError(message, "XPST0008");
        }
        var vref = new GlobalVariableReference(qName);
        variable!.RegisterReference(vref);
        return vref;
    }

    /// <inheritdoc/>
    public IFunctionLibrary FunctionLibrary => _functionLibraryList;

    /// <summary>The library of the functions declared in this module.</summary>
    public XQueryFunctionLibrary LocalFunctionLibrary =>
        (XQueryFunctionLibrary)_functionLibraryList.Get(_localFunctionLibraryNr);

    /// <summary>Declares a function in the module.</summary>
    /// <param name="function">The function.</param>
    /// <exception cref="XPathException">XQST0034: the function is declared twice.</exception>
    public void DeclareFunction(XQueryFunction function)
    {
        // The Java first checks the name against the imported schema's atomic types
        // (Saxon-EE); without a schema there are none.
        LocalFunctionLibrary.DeclareFunction(function);
        _topModule.GlobalFunctionLibrary.DeclareFunction(function);
    }

    /// <summary>Compiles a library module that another module imports.</summary>
    /// <param name="baseUri">The module's base URI, which is also its location.</param>
    /// <param name="executable">The executable the query is compiled into.</param>
    /// <param name="importer">The module that imports it.</param>
    /// <param name="query">The module's text.</param>
    /// <param name="namespaceUri">The module namespace the import asks for.</param>
    /// <returns>The module.</returns>
    /// <exception cref="XPathException">A static error; <c>XQST0059</c> if the text isn't a library
    /// module for that namespace.</exception>
    public static QueryModule MakeQueryModule(string baseUri, Executable executable, QueryModule importer,
                                              string query, NamespaceUri namespaceUri)
    {
        if (baseUri is null)
        {
            throw new ArgumentNullException(nameof(baseUri), "Base URI of XQuery module must not be null");
        }
        if (executable is null)
        {
            throw new ArgumentNullException(nameof(executable));
        }
        if (importer is null)
        {
            throw new ArgumentNullException(nameof(importer));
        }
        var config = executable.Configuration;
        var module = new QueryModule(config, importer);
        importer.AddImportedModule(module);
        if (!Uri.TryCreate(baseUri, UriKind.RelativeOrAbsolute, out var location))
        {
            throw new XPathException("Invalid location URI " + baseUri);
        }
        module.LocationUri = location;
        module.StaticBaseUri = baseUri;
        module.Executable = executable;
        module.ModuleNamespace = namespaceUri;
        module.XPathVersion = importer.XPathVersion;
        executable.AddQueryLibraryModule(module);
        var qp = new XQueryParser(module);
        if (importer.CodeInjector is not null)
        {
            qp.CodeInjector = importer.CodeInjector;
        }
        else if (config.IsCompileWithTracing)
        {
            qp.CodeInjector = new XQueryTraceCodeInjector();
        }
        // The parser sets its own QName parser, so the Java's one made here is left out.
        qp.ParseLibraryModule(query, module);

        var ns = module.ModuleNamespace;
        if (ns is null)
        {
            StaticError("Imported module must be a library module", "XQST0059");
        }
        if (!ns!.Equals(namespaceUri))
        {
            StaticError("Imported module's namespace does not match requested namespace", "XQST0059");
        }
        return module;
    }

    private static void StaticError(string message, string errorCode) =>
        throw new XPathException(message, errorCode).AsStaticError();

    private static void StaticError(string message, string errorCode, ILocation loc) =>
        throw new XPathException(message, errorCode, loc).AsStaticError();

    /// <summary>Compiles the query's functions, and type-checks the calls on them.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void FixupGlobalFunctions() => GlobalFunctionLibrary.FixupGlobalFunctions(this);

    /// <summary>Optimizes the query's functions.</summary>
    /// <exception cref="XPathException">A static error found while optimizing.</exception>
    public void OptimizeGlobalFunctions() => GlobalFunctionLibrary.OptimizeGlobalFunctions(this);

    /// <summary>The compiled function with a name and arity, or null.</summary>
    /// <param name="uri">The namespace.</param>
    /// <param name="localName">The local name.</param>
    /// <param name="arity">The arity.</param>
    public UserFunction? GetUserDefinedFunction(NamespaceUri uri, string localName, int arity) =>
        GlobalFunctionLibrary.GetUserDefinedFunction(uri, localName, arity);

    /// <summary>
    /// Binds the references made to variables before they were declared, now that every
    /// module is parsed.
    /// </summary>
    /// <exception cref="XPathException">XPST0008: a variable isn't declared, or is private to another module.</exception>
    public void BindUnboundVariables()
    {
        foreach (var uv in _undeclaredVariables.Values)
        {
            var qName = uv.VariableQName;
            if (!_variables.TryGetValue(qName, out var variable) && ImportsNamespace(qName.NamespaceUri))
            {
                _topModule._libraryVariables!.TryGetValue(qName, out variable);
            }
            IBindingReference? first = null;
            foreach (var reference in uv.IterateReferences())
            {
                first = reference;
                break;
            }
            var firstLoc = first is null ? Loc.None : ((VariableReference)first).Location;
            if (variable is null)
            {
                StaticError("Unresolved reference to variable $" + qName.DisplayName, "XPST0008", firstLoc);
            }
            else if (variable.IsPrivate && variable.SystemId != SystemId)
            {
                StaticError("Cannot reference a private variable $" + qName.DisplayName +
                            " in a different module", "XPST0008", firstLoc);
            }
            else
            {
                uv.TransferReferences(variable);
            }
        }
    }

    /// <summary>Records that this module imports another.</summary>
    /// <param name="module">The imported module.</param>
    public void AddImportedModule(QueryModule module) => _importedModules.Add(module);

    /// <summary>The modules this module imports.</summary>
    public IReadOnlyCollection<QueryModule> ImportedModules => _importedModules;

    /// <inheritdoc/>
    public IXPathContext MakeEarlyEvaluationContext() => new EarlyEvaluationContext(Configuration);

    /// <inheritdoc/>
    public string DefaultCollationName
    {
        get => _defaultCollationName ??= NamespaceConstant.CodepointCollationUri;
        set => _defaultCollationName = value;
    }

    /// <summary>Declares a namespace in the prolog.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    /// <exception cref="XPathException">XQST0070 for the xml prefix; XQST0033 for a prefix declared twice.</exception>
    public void DeclarePrologNamespace(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix), "Null prefix supplied to declarePrologNamespace()");
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri), "Null namespace URI supplied to declarePrologNamespace()");
        }
        if ((prefix == "xml") != (uri == NamespaceUri.Xml))
        {
            StaticError("Invalid declaration of the XML namespace", "XQST0070");
        }
        if (_prologNamespaces.ContainsKey(prefix))
        {
            StaticError("Duplicate declaration of namespace prefix \"" + prefix + '"', "XQST0033");
        }
        else
        {
            _prologNamespaces[prefix] = uri;
        }
    }

    /// <summary>Declares a namespace on a direct element constructor, in scope until <see cref="UndeclareNamespace"/>.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    public void DeclareConstructedNamespace(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix), "Null prefix supplied to declareConstructedNamespace()");
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri), "Null namespace URI supplied to declareConstructedNamespace()");
        }
        var nsMap = _constructedNamespaces.Count == 0 ? NamespaceMap.Empty : _constructedNamespaces.Peek();
        _constructedNamespaces.Push(nsMap.Put(prefix, uri));
    }

    /// <summary>Ends the scope of the namespaces declared on the innermost element constructor.</summary>
    public void UndeclareNamespace() => _constructedNamespaces.Pop();

    /// <summary>A namespace resolver that follows the namespaces in scope as they change during parsing.</summary>
    public INamespaceResolver LiveNamespaceResolver => new LiveResolver(this);

    private sealed class LiveResolver(QueryModule module) : INamespaceResolver
    {
        public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault) => module.CheckUriForPrefix(prefix);

        public IEnumerable<string> Prefixes() => module.NamespaceResolver.Prefixes();
    }

    /// <inheritdoc/>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy { get; set; } = UnprefixedElementMatchingPolicy.DefaultNamespace;

    /// <summary>
    /// The namespace bound to a prefix: by an element constructor, the prolog or the user's
    /// static context, in that order; null if it isn't bound.
    /// </summary>
    /// <param name="prefix">The prefix, "" for the default element namespace.</param>
    public NamespaceUri? CheckUriForPrefix(string prefix)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (_constructedNamespaces.Count > 0)
        {
            var ns = _constructedNamespaces.Peek().GetNamespaceUri(prefix);
            if (ns is not null)
            {
                if (ns.IsEmpty && prefix.Length > 0)
                {
                    return null;
                }
                return ns;
            }
        }
        if (prefix.Length == 0)
        {
            return _defaultElementNamespace;
        }
        if (_prologNamespaces.TryGetValue(prefix, out var uri))
        {
            return uri.IsEmpty ? null : uri;
        }
        return UserQueryContext?.GetNamespaceForPrefix(prefix);
    }

    /// <inheritdoc/>
    public NamespaceUri DefaultElementNamespace =>
        _fixedDefaultElementNamespace ? _defaultElementNamespace : CheckUriForPrefix("") ?? NamespaceUri.Null;

    /// <summary>Sets the default element namespace (<c>declare default element namespace</c>).</summary>
    /// <param name="uri">The namespace.</param>
    /// <param name="isFixedDefault">Whether it's fixed (XQuery 4.0).</param>
    public void SetDefaultElementNamespace(NamespaceUri uri, bool isFixedDefault)
    {
        _defaultElementNamespace = uri ?? throw new ArgumentNullException(nameof(uri));
        _fixedDefaultElementNamespace = isFixedDefault;
    }

    /// <inheritdoc/>
    public NamespaceUri DefaultFunctionNamespace
    {
        get => _defaultFunctionNamespace;
        set => _defaultFunctionNamespace = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>The revalidation mode (<c>declare revalidation</c>, XQuery Update).</summary>
    /// <exception cref="ArgumentException">Not strict, lax or skip.</exception>
    public int RevalidationMode
    {
        get => _revalidationMode;
        set => _revalidationMode = value is Validation.Strict or Validation.Lax or Validation.Skip
            ? value
            : throw new ArgumentException("Invalid mode " + value, nameof(value));
    }

    /// <summary>The namespaces declared on the element constructors in scope.</summary>
    internal NamespaceMap ActiveNamespaceBindings =>
        _constructedNamespaces.Count == 0 ? NamespaceMap.Empty : _constructedNamespaces.Peek().WithoutUndeclarations();

    /// <inheritdoc/>
    public INamespaceResolver NamespaceResolver
    {
        get
        {
            var result = NamespaceMap.Empty;
            foreach (var e in UserQueryContext!.PredeclaredNamespaces.GetNamespaceBindings())
            {
                result = result.Put(e.Prefix, e.NamespaceUri);
            }
            foreach (var e in _prologNamespaces)
            {
                result = result.Put(e.Key, e.Value);
            }
            if (!_defaultElementNamespace.IsEmpty)
            {
                result = result.Put("", _defaultElementNamespace);
            }
            if (_constructedNamespaces.Count == 0)
            {
                return result;
            }
            foreach (var binding in _constructedNamespaces.Peek().GetNamespaceBindings())
            {
                result = result.Put(binding.Prefix, binding.NamespaceUri);
            }
            return result;
        }
    }

    /// <inheritdoc/>
    public IItemType RequiredContextItemType => _requiredContextValueType.PrimaryType;

    /// <inheritdoc/>
    public SequenceType RequiredContextValueType => _requiredContextValueType;

    /// <inheritdoc/>
    public DecimalFormatManager DecimalFormatManager =>
        _decimalFormatManager ??= new DecimalFormatManager(HostLanguage.XQUERY, XPathVersion);

    /// <summary>Reports a static error to the user's error reporter, unless it has been
    /// reported already.</summary>
    /// <param name="err">The error.</param>
    /// <exception cref="XPathException">The reporter asks for compilation to stop. (The Java
    /// throws an <c>XmlProcessingAbort</c>, which the port doesn't have.)</exception>
    public void ReportStaticError(XPathException err)
    {
        if (err is null)
        {
            throw new ArgumentNullException(nameof(err));
        }
        if (!err.HasBeenReported)
        {
            var error = new XmlProcessingException(err);
            UserQueryContext?.ErrorReporter?.Report(error);
            err.HasBeenReported = true;
            if (error.TerminationMessage is not null)
            {
                throw new XPathException(error.TerminationMessage) { HasBeenReported = true };
            }
        }
    }

    /// <inheritdoc/>
    public void IssueWarning(string message, string? errorCode, ILocation? locator) =>
        UserQueryContext?.WarningHandler(message, errorCode, locator);

    /// <inheritdoc/>
    public bool IsInBackwardsCompatibleMode => false;

    /// <summary>Whether XQuery Update is enabled (never: it needs Saxon-EE).</summary>
    public static bool IsUpdating => false;

    /// <summary>The number of references made so far to a variable not declared yet.</summary>
    /// <param name="variableName">The variable's name.</param>
    public int GetForwardReferenceCount(StructuredQName variableName) =>
        _undeclaredVariables.TryGetValue(variableName, out var v) ? v.CountReferences() : 0;

    /// <inheritdoc/>
    public int XPathVersion
    {
        get => _languageLevel;
        set => _languageLevel = value;
    }

    /// <summary>Writes the query's functions to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExplainGlobalFunctions(ExpressionPresenter output) => GlobalFunctionLibrary.ExplainGlobalFunctions(output);
}
