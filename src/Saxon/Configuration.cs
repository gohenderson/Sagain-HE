// Ported from net/sf/saxon/Configuration.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain;

/// <summary>
/// The settings and shared resources that a group of documents, queries and stylesheets use
/// together. (Java <c>Configuration</c>.)
/// </summary>
/// <remarks>
/// <para>The settings of Saxon-HE: the name pool, the default parse and serialization options,
/// resolvers, collations, function libraries, the optimizer's options, the factories the
/// compilers use, and the configuration features (in <c>ConfigurationFeatures.cs</c>). Trees are
/// built from an <see cref="XmlReader"/>, a <see cref="TextReader"/> or a <see cref="Stream"/>
/// (<see cref="BuildDocumentTree(XmlReader, string, TreeModel)"/>), where the Java takes a JAXP
/// <c>Source</c>.</para>
/// <para>Not ported: <c>instantiateConfiguration</c>, <c>makeLicensedConfiguration</c>,
/// <c>setDynamicLoader</c>, <c>getDynamicLoader</c>, <c>getClass</c>, <c>makeParser</c>,
/// <c>makeEmitter</c>, <c>isAssertionsEnabled</c>, <c>registerCleanupAction</c>,
/// <c>getCleaner</c>, <c>close</c> (Java class loading, assertions, cleaners and the timing
/// log: a class named by a feature is loaded with <c>Type.GetType</c>, ARCHITECTURE.md
/// "Configuration features").</para>
/// <para>Not ported: <c>importLicenseDetails</c>, <c>disableLicensing</c>,
/// <c>isFeatureAllowedBySecondaryLicense</c>, <c>getLicenseFeature</c>,
/// <c>getLicenseFeatures</c>, <c>displayLicenseMessage</c>, <c>registerLocalLicense</c>
/// (license files, which only Saxon-PE and Saxon-EE read).</para>
/// <para>Not ported: <c>getSourceParserClass</c>, <c>setSourceParserClass</c>,
/// <c>getStyleParserClass</c>, <c>setStyleParserClass</c>, <c>getSourceParser</c>,
/// <c>reuseSourceParser</c>, <c>getStyleParser</c>, <c>reuseStyleParser</c>, <c>loadParser</c>,
/// <c>reportParserDetails</c>, <c>setSourceResolver</c>, <c>getSourceResolver</c>,
/// <c>resolveSource</c> (SAX parsers and JAXP sources: the port parses with
/// <c>XmlReader</c>).</para>
/// <para>Not ported: <c>registerExternalObjectModel</c>, <c>deregisterExternalObjectModel</c>,
/// <c>clearExternalObjectModels</c>, <c>getExternalObjectModel</c>,
/// <c>getExternalObjectModels</c>, <c>unravel</c> (Java XML library adapters).</para>
/// <para>Not ported: <c>loadSchema</c>, <c>emptySchema</c>, <c>needEnterpriseEdition</c>,
/// <c>addSchemaSource</c>, <c>getSchemaForBuiltInNamespace</c>, <c>isSchemaAvailable</c>,
/// <c>clearSchemaCache</c>, <c>getImportedNamespaces</c>, <c>getDeclaredSchemaParameters</c>,
/// <c>checkTypeDerivationIsOK</c>, <c>prepareValidationReporting</c>,
/// <c>getAnnotationStripper</c>, <c>addValidatorToPipeline</c>,
/// <c>createValidityReporter</c>, <c>makeSchemaURIResolver</c>, <c>makeXsdCompiler</c>,
/// <c>getXsdValidatorFunction</c> (schemas and validation need Saxon-EE).</para>
/// <para>Not ported: <c>getXQueryUpdateFunctionSet</c>, <c>newPendingUpdateList</c> (XQuery
/// Update); <c>makeStreamingTransformer</c>, <c>checkStrictStreamability</c>,
/// <c>makeThreadManager</c>, <c>getMultithreadedItemMappingIterator</c>,
/// <c>isJITEnabled</c> (streaming, multithreading and bytecode, Saxon-EE);
/// <c>newExpressionExporter</c> (SEF export); <c>bindSaxonExtensionFunction</c>,
/// <c>addExtensionBinders</c>, <c>loadStubFunctionLibrary</c>, <c>makeMethodMap</c>,
/// <c>externalObjectAsMap</c>, <c>makeObjectLookupExpression</c>,
/// <c>makeDeepLookupExpression</c>, <c>getBuiltInRecordType</c>, <c>makeUserUnionType</c>
/// (Saxon-PE's extension functions and XPath 4.0 types).</para>
/// <para>Not ported: <c>makeSlotManager</c>, <c>setDebugger</c>, <c>getDebugger</c>,
/// <c>makeStyleNodeFactory</c>, <c>makeStylesheetPackage</c>, <c>newExpressionParser</c>,
/// <c>makeStreamInstruction</c>, <c>getFocusTrackerFactory</c>, <c>makeSequenceExtent</c>,
/// <c>makeStaticQueryContext</c>, <c>setStaticQueryContextFactory</c>,
/// <c>makeTypeAliasManager</c> (factory hooks that Saxon-PE and Saxon-EE override, or that
/// serve the debugger; the port's callers make the Saxon-HE objects directly, ARCHITECTURE.md
/// "Configuration").</para>
/// <para>Not ported: <c>getOutputURIResolver</c>, <c>setOutputURIResolver</c> (the port has
/// <c>IResultDocumentResolver</c>); <c>getConfiguration</c> (a static helper for Saxonica's
/// transpiler: use <c>context.Configuration</c>); <c>init</c> and
/// <c>internalSetBooleanProperty</c> (the field initializers and <c>SetFeature</c> do their
/// work).</para>
/// </remarks>
internal partial class Configuration
{
    /// <summary>
    /// A marker for the API object (in the port, <c>Sagain.Api.Processor</c>) that made a
    /// configuration. (Java <c>Configuration.ApiProvider</c>.)
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "A nested marker interface, as in the Java.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "A marker interface, as in the Java.")]
    public interface IApiProvider
    {
    }

    /// <summary>
    /// The API object that made this configuration, or null (Java <c>getProcessor</c>,
    /// <c>setProcessor</c>). Extension functions can reach the processor through it.
    /// </summary>
    public IApiProvider? Processor { get; set; }

    /// <summary>
    /// A new configuration of the class for this edition, Saxon-HE (Java
    /// <c>newConfiguration</c>). The same as <c>new Configuration()</c>.
    /// </summary>
    public static Configuration NewConfiguration() => new();

    /// <summary>
    /// A new configuration for the edition the license allows (Java
    /// <c>newLicensedConfiguration</c>). Saxon-HE has no license, so it's always a Saxon-HE
    /// configuration.
    /// </summary>
    public static Configuration NewLicensedConfiguration() => new();

    /// <summary>
    /// A label for this configuration, which an application can use to tell configurations
    /// apart; null unless set (Java <c>getLabel</c>, <c>setLabel</c>).
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// The product's name and version, as the <c>-t</c> option shows it (Java
    /// <c>getProductTitle</c>): <see cref="SaxonVersion.ProductTitle"/>.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, where each edition gives its own title.")]
    public string ProductTitle => SaxonVersion.ProductTitle;

    private Query.StaticQueryContext? _defaultStaticQueryContext;
    private Trans.CompilerInfo? _defaultXsltCompilerInfo;
    private readonly HashSet<Om.StructuredQName> _disabledFunctionNames = [];
    private Sxpath.IndependentContext? _staticContextForSystemFunctions;

    /// <summary>
    /// The default static context for queries, whose settings each new query compiler copies.
    /// </summary>
    public Query.StaticQueryContext DefaultStaticQueryContext =>
        _defaultStaticQueryContext ??= new Query.StaticQueryContext(this);

    /// <summary>A new static context for a query, copying <see cref="DefaultStaticQueryContext"/>.</summary>
    public Query.StaticQueryContext NewStaticQueryContext() => new(DefaultStaticQueryContext);

    /// <summary>
    /// The default options for compiling stylesheets, which each new XSLT compiler copies.
    /// </summary>
    public Trans.CompilerInfo DefaultXsltCompilerInfo => _defaultXsltCompilerInfo ??= new Trans.CompilerInfo(this);

    /// <summary>The integrated extension functions registered with this configuration.</summary>
    public Functions.IntegratedFunctionLibrary IntegratedFunctionLibrary { get; } = new();

    /// <summary>Registers an integrated extension function.</summary>
    /// <param name="function">The function.</param>
    public void RegisterExtensionFunction(Lib.ExtensionFunctionDefinition function) =>
        IntegratedFunctionLibrary.RegisterFunction(function);

    /// <summary>The default serialization properties, used where a query or stylesheet sets
    /// none. (Java <c>get/setDefaultSerializationProperties</c>.)</summary>
    public OutputProperties DefaultSerializationProperties { get; set; } = new();

    /// <summary>A new set of serialization properties holding the defaults.</summary>
    public Serialize.SerializationProperties ObtainDefaultSerializationProperties() =>
        new(DefaultSerializationProperties);

    /// <summary>Disables a function, so <see cref="GetSystemFunction"/> doesn't find it.</summary>
    /// <param name="functionName">The function's name.</param>
    public void DisableFunction(Om.StructuredQName functionName) => _disabledFunctionNames.Add(functionName);

    /// <summary>Whether a function has been disabled by <see cref="DisableFunction"/>.</summary>
    /// <param name="functionName">The function's name.</param>
    public bool IsDisabledFunction(Om.StructuredQName functionName) => _disabledFunctionNames.Contains(functionName);

    /// <summary>
    /// A built-in function (in the <c>fn</c>, <c>xs</c>, <c>math</c>, <c>map</c> or
    /// <c>array</c> namespace, a Saxon extension, or an integrated extension function) as a
    /// function item, or null if there's none with that name and arity.
    /// </summary>
    /// <param name="name">The function's name.</param>
    /// <param name="arity">The arity.</param>
    public Om.IFunctionItem? GetSystemFunction(Om.StructuredQName name, int arity)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        try
        {
            if (IsDisabledFunction(name))
            {
                return null;
            }
            _staticContextForSystemFunctions ??= new Sxpath.IndependentContext(this);
            Functions.IFunctionLibrary lib;
            var ns = name.NamespaceUri;
            var version = DefaultStaticQueryContext.LanguageVersion;
            if (ns == Om.NamespaceUri.Fn)
            {
                lib = GetXPathFunctionSet(version);
            }
            else if (ns == Om.NamespaceUri.Schema)
            {
                lib = new Functions.Registry.ConstructorFunctionLibrary(this);
            }
            else if (ns == Om.NamespaceUri.Math)
            {
                lib = Functions.MathFunctionSet.GetInstance(version);
            }
            else if (ns == Om.NamespaceUri.MapFunctions)
            {
                lib = Ma.Map.MapFunctionSet.GetInstance(version);
            }
            else if (ns == Om.NamespaceUri.ArrayFunctions)
            {
                lib = Ma.Arrays.ArrayFunctionSet.GetInstance(version);
            }
            else
            {
                var fll = new Functions.FunctionLibraryList();
                fll.AddFunctionLibrary(GetBuiltInExtensionLibraryList(31));
                fll.AddFunctionLibrary(new Functions.Registry.ConstructorFunctionLibrary(this));
                fll.AddFunctionLibrary(IntegratedFunctionLibrary);
                lib = fll;
            }
            return lib.GetFunctionItem(new Trans.SymbolicName.F(name, arity), _staticContextForSystemFunctions);
        }
        catch (Trans.XPathException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads a configuration file and makes the configuration it describes (Java
    /// <c>readConfiguration</c>).
    /// </summary>
    /// <param name="source">The configuration file.</param>
    /// <returns>The new configuration.</returns>
    /// <exception cref="Trans.XPathException">The file can't be read, or isn't valid.</exception>
    public static Configuration ReadConfiguration(Source source) =>
        new Configuration().ReadConfigurationFile(source);

    /// <summary>
    /// Reads a configuration file and makes the configuration it describes, sharing the name
    /// pool and document number allocator of another, so that their documents can be used
    /// together (Java <c>readConfiguration</c>; <c>fn:transform</c> uses it).
    /// </summary>
    /// <param name="source">The configuration file.</param>
    /// <param name="baseConfiguration">The configuration to share with.</param>
    /// <returns>The new configuration.</returns>
    /// <exception cref="Trans.XPathException">The file can't be read, or isn't valid.</exception>
    public static Configuration ReadConfiguration(Source source, Configuration baseConfiguration) =>
        new Configuration().ReadConfigurationFile(source, baseConfiguration);

    /// <summary>Reads a configuration file (Java <c>readConfigurationFile</c>).</summary>
    /// <param name="source">The configuration file.</param>
    /// <returns>The new configuration.</returns>
    protected virtual Configuration ReadConfigurationFile(Source source) =>
        MakeConfigurationReader().MakeConfiguration(source);

    /// <summary>Reads a configuration file, sharing with a base configuration (Java
    /// <c>readConfigurationFile</c>).</summary>
    /// <param name="source">The configuration file.</param>
    /// <param name="baseConfiguration">The configuration to share with.</param>
    /// <returns>The new configuration.</returns>
    protected virtual Configuration ReadConfigurationFile(Source source, Configuration baseConfiguration)
    {
        var reader = MakeConfigurationReader();
        reader.BaseConfiguration = baseConfiguration;
        return reader.MakeConfiguration(source);
    }

    /// <summary>Makes the reader of configuration files (Java <c>makeConfigurationReader</c>).</summary>
    protected virtual Trans.ConfigurationReader MakeConfigurationReader() => new();

    /// <summary>The name pool this configuration's documents, queries and stylesheets share.</summary>
    public NamePool NamePool
    {
        get => _namePool;
        set => _namePool = value ?? throw new ArgumentNullException(nameof(value));
    }

    private NamePool _namePool = new();

    /// <summary>
    /// Documents that every evaluation sees, which <c>doc()</c> looks in first (in the Java, those
    /// a stylesheet loads when it's compiled).
    /// </summary>
    public DocumentPool GlobalDocumentPool { get; } = new();

    /// <summary>Finds the character set of an output encoding, for serialization.</summary>
    public Serialize.CharCode.CharacterSetFactory CharacterSetFactory { get; } = new();

    private Serialize.SerializerFactory? _serializerFactory;

    /// <summary>Builds serialization pipelines; an application can set its own subclass.</summary>
    public Serialize.SerializerFactory SerializerFactory
    {
        get => _serializerFactory ??= new Serialize.SerializerFactory(this);
        set => _serializerFactory = value ?? throw new ArgumentNullException(nameof(value));
    }

    private TypeHierarchy? _typeHierarchy;

    /// <summary>
    /// Whether Saxon's syntax extensions, and XPath 4.0, are allowed (Feature.ALLOW_SYNTAX_EXTENSIONS);
    /// false by default.
    /// </summary>
    public bool AllowSyntaxExtensions { get; set; }

    /// <summary>
    /// Whether an XQuery <c>import module</c> loads the modules at its location hints even when
    /// a module for the same namespace is loaded already
    /// (Feature.XQUERY_MULTIPLE_MODULE_IMPORTS); false by default.
    /// </summary>
    public bool XQueryMultipleModuleImports { get; set; }

    /// <summary>
    /// Whether locations in diagnostics keep the node they refer to, such as the stylesheet
    /// element of an <see cref="Tree.AttributeLocation"/> (Feature.RETAIN_NODE_FOR_DIAGNOSTICS);
    /// false by default.
    /// </summary>
    public bool RetainNodeForDiagnostics { get; set; }

    /// <summary>
    /// The XPath version for XPath expressions in XSLT stylesheets (Feature.XPATH_VERSION_FOR_XSLT):
    /// 31 by default.
    /// </summary>
    public int XPathVersionForXslt { get; set; } = 31;

    /// <summary>
    /// Whether <c>xsl:evaluate</c> is disabled (Feature.DISABLE_XSL_EVALUATE), which
    /// <c>system-property('xsl:supports-dynamic-evaluation')</c> reports; false by default.
    /// </summary>
    public bool DisableXslEvaluate { get; set; }

    /// <summary>The edition code of this software (Java <c>getEditionCode()</c>): "HE".</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance property, as in the Java, which other editions override.")]
    public string EditionCode => SaxonVersion.SoftwareEdition;

    /// <summary>
    /// The module URI resolver used for XQuery <c>import module</c> when the static query
    /// context has none, or its resolver gives null (Java <c>getStandardModuleURIResolver()</c>).
    /// </summary>
    public Lib.IModuleUriResolver StandardModuleUriResolver =>
        _standardModuleUriResolver ??= new Lib.StandardModuleUriResolver(this);

    private Lib.IModuleUriResolver? _standardModuleUriResolver;

    /// <summary>
    /// Whether an expression that can only succeed if a value is empty is allowed in XPath 4.0
    /// (with a warning) rather than a static type error (Java <c>Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS</c>);
    /// false by default.
    /// </summary>
    public bool AllowImplausibleExpressions { get; set; }

    private Expr.Parser.OptimizerOptions _optimizerOptions = Expr.Parser.OptimizerOptions.FullHeOptimization;

    /// <summary>
    /// The optimizations in use: those set, as far as Saxon-HE allows (Java
    /// <c>getOptimizerOptions</c> and the <c>OPTIMIZATION_LEVEL</c> feature).
    /// </summary>
    public Expr.Parser.OptimizerOptions OptimizerOptions
    {
        get => _optimizerOptions.Intersect(PermittedOptimizerOptions);
        set => _optimizerOptions = (value ?? throw new ArgumentNullException(nameof(value)))
            .Intersect(PermittedOptimizerOptions);
    }

    /// <summary>
    /// Whether the optimizer writes what it rewrites to <see cref="Logger"/> (Java
    /// <c>Feature.TRACE_OPTIMIZER_DECISIONS</c>); false by default.
    /// </summary>
    public bool TraceOptimizerDecisions { get; set; }


    private Expr.Parser.Optimizer? _optimizer;

    /// <summary>The optimizer, made when first asked for, with the configuration's optimizer options.</summary>
    public Expr.Parser.Optimizer ObtainOptimizer() =>
        _optimizer ??= new Expr.Parser.Optimizer(this)
        {
            OptimizerOptions = _optimizerOptions.Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization),
        };

    /// <summary>A new optimizer with given options, as far as Saxon-HE allows them.</summary>
    /// <param name="options">The optimizer options.</param>
    public Expr.Parser.Optimizer ObtainOptimizer(Expr.Parser.OptimizerOptions options) =>
        new(this)
        {
            OptimizerOptions = (options ?? throw new ArgumentNullException(nameof(options)))
                .Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization),
        };

    /// <summary>Feature codes for <see cref="CheckLicensedFeature"/> (Java <c>Configuration.LicenseFeature</c>).</summary>
    public static class LicenseFeature
    {
        /// <summary>Schema validation (Saxon-EE).</summary>
        public const int SchemaValidation = 1;

        /// <summary>Enterprise XSLT (Saxon-EE).</summary>
        public const int EnterpriseXslt = 2;

        /// <summary>Enterprise XQuery (Saxon-EE).</summary>
        public const int EnterpriseXQuery = 4;

        /// <summary>A Saxon-PE feature.</summary>
        public const int ProfessionalEdition = 8;
    }

    /// <summary>
    /// Checks that a feature is licensed. In Saxon-HE no PE or EE feature is, so this always throws.
    /// </summary>
    /// <param name="feature">The feature, a <see cref="LicenseFeature"/> constant.</param>
    /// <param name="name">The feature's name, for the message.</param>
    /// <param name="localLicenseId">An embedded licence, or -1.</param>
    /// <exception cref="Trans.LicenseException">Always, in Saxon-HE.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where Saxon-PE and EE configurations allow more.")]
    public void CheckLicensedFeature(int feature, string name, int localLicenseId)
    {
        _ = localLicenseId;
        var require = feature == LicenseFeature.ProfessionalEdition ? "PE" : "EE";
        throw new Trans.LicenseException("Requested feature (" + name + ") requires Saxon-" + require,
                                         Trans.LicenseException.WrongConfiguration);
    }

    /// <summary>
    /// Whether a feature is licensed: never, in Saxon-HE. (Saying yes would do no good: Saxon
    /// would try to use the feature rather than do without it.)
    /// </summary>
    /// <param name="feature">The feature, a <see cref="LicenseFeature"/> constant.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where Saxon-PE and EE configurations allow more.")]
    public bool IsLicensedFeature(int feature)
    {
        _ = feature;
        return false;
    }

    /// <summary>Fails unless a Saxon-PE license is available, which in Saxon-HE it never is.</summary>
    /// <param name="featureName">What needs the license, for the message (any name, such as "XQuery Update").</param>
    /// <exception cref="Trans.LicenseException">Always, in Saxon-HE (<see cref="Trans.LicenseException.NotFound"/>).</exception>
    public void RequireProfessionalLicense(string featureName)
    {
        if (!IsLicensedFeature(LicenseFeature.ProfessionalEdition))
        {
            throw new Trans.LicenseException("Use of " + featureName + " requires a license key for Saxon-PE or Saxon-EE",
                                             Trans.LicenseException.NotFound);
        }
    }

    private readonly Expr.Parser.TypeChecker _typeChecker = new();
    private readonly Expr.Compat.TypeChecker10 _typeChecker10 = new();

    private readonly Dictionary<Om.NamespaceUri, Lib.IFunctionAnnotationHandler> _functionAnnotationHandlers =
        new() { [Om.NamespaceUri.Xquery] = new Lib.XQueryFunctionAnnotationHandler() };

    /// <summary>Registers the handler for XQuery function annotations in its namespace.</summary>
    /// <param name="handler">The handler.</param>
    public void RegisterFunctionAnnotationHandler(Lib.IFunctionAnnotationHandler handler)
    {
        if (handler is null)
        {
            throw new ArgumentNullException(nameof(handler));
        }
        _functionAnnotationHandlers[handler.AssertionNamespace] = handler;
    }

    /// <summary>The handler for function annotations in a namespace, or null if there's none.</summary>
    /// <param name="ns">The namespace.</param>
    public Lib.IFunctionAnnotationHandler? GetFunctionAnnotationHandler(Om.NamespaceUri ns) =>
        _functionAnnotationHandlers.TryGetValue(ns, out var h) ? h : null;

    /// <summary>Makes a lookup expression, <c>lhs?rhs</c>.</summary>
    /// <param name="lhs">The maps or arrays.</param>
    /// <param name="rhs">The keys.</param>
    /// <param name="allow40">Whether XPath 4.0 is allowed (not used by Saxon-HE).</param>
    public virtual Expr.Expression MakeLookupExpression(Expr.Expression lhs, Expr.Expression rhs, bool allow40) =>
        new Expr.LookupExpression(lhs, rhs);

    /// <summary>Makes the registry of a package's accumulators (a factory method, which Saxon-EE overrides).</summary>
    public virtual Expr.Accum.AccumulatorRegistry MakeAccumulatorRegistry() => new();

    /// <summary>Makes a mode (a factory method, which Saxon-EE overrides).</summary>
    /// <param name="modeName">The mode's name.</param>
    /// <returns>The mode.</returns>
    public virtual Trans.SimpleMode MakeMode(Om.StructuredQName modeName) => new(modeName);

    /// <summary>Makes a template rule (a factory method, which Saxon-EE overrides).</summary>
    /// <returns>The template rule.</returns>
    public virtual Expr.Instruct.TemplateRule MakeTemplateRule() => new();

    /// <summary>Makes a package loader, for loading exported (SEF) packages, for this edition.
    /// (Java <c>makePackageLoader</c>.)</summary>
    /// <returns>The loader.</returns>
    public virtual Trans.Packages.IPackageLoader MakePackageLoader() => new Trans.PackageLoaderHE(this);

    /// <summary>
    /// Makes a user-defined function: a <see cref="Expr.Instruct.MemoFunction"/> if it is to
    /// remember its results. (The Java also takes the declared streamability, which Saxon-HE
    /// doesn't use.)
    /// </summary>
    /// <param name="memoFunction">Whether the function is to be a memo function.</param>
    /// <returns>The function.</returns>
    public virtual Expr.Instruct.UserFunction NewUserFunction(bool memoFunction) =>
        memoFunction ? new Expr.Instruct.MemoFunction() : new Expr.Instruct.UserFunction();

    /// <summary>The type checker.</summary>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    public Expr.Parser.TypeChecker GetTypeChecker(bool backwardsCompatible) =>
        backwardsCompatible ? _typeChecker10 : _typeChecker;

    /// <summary>Static information about a context item of a known type, which must be present.</summary>
    /// <param name="itemType">The type.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where a schema-aware configuration gives more.")]
    public Expr.Parser.ContextItemStaticInfo MakeContextItemStaticInfo(IItemType itemType) => new(itemType);

    /// <summary>Static information about a context item of a known type.</summary>
    /// <param name="itemType">The type.</param>
    /// <param name="status">Whether it must be present.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where a schema-aware configuration gives more.")]
    public Expr.Parser.ContextItemStaticInfo MakeContextItemStaticInfo(IItemType itemType, Expr.Parser.Optionality status) =>
        new(itemType, status);

    /// <summary>Static information about a context item of unknown type, which may be absent.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where a schema-aware configuration gives more.")]
    public Expr.Parser.ContextItemStaticInfo DefaultContextItemStaticInfo => Expr.Parser.ContextItemStaticInfo.Default;

    private readonly Dictionary<string, IStringCollator> _collationMap = new(StringComparer.Ordinal);

    /// <summary>
    /// The resolver for collation URIs that aren't built in or registered (by default
    /// <see cref="StandardCollationUriResolver"/>).
    /// </summary>
    public ICollationUriResolver CollationUriResolver { get; set; } = StandardCollationUriResolver.Instance;

    /// <summary>Registers a collation under a URI, ahead of <see cref="CollationUriResolver"/>.</summary>
    /// <param name="collationUri">The absolute collation URI.</param>
    /// <param name="collator">The collation.</param>
    public void RegisterCollation(string collationUri, IStringCollator collator)
    {
        if (collationUri is null)
        {
            throw new ArgumentNullException(nameof(collationUri));
        }
        _collationMap[collationUri] = collator ?? throw new ArgumentNullException(nameof(collator));
    }

    /// <summary>
    /// The collation with a URI that may be relative, which must be known (Java
    /// <c>getCollation(String, String, String)</c>).
    /// </summary>
    /// <param name="collationUri">The collation URI.</param>
    /// <param name="baseUri">The base URI to resolve it against, or null.</param>
    /// <param name="errorCode">The error code if the collation isn't known.</param>
    /// <exception cref="XPathException">The URI isn't valid, or the collation isn't known.</exception>
    public IStringCollator GetCollation(string collationUri, string? baseUri, string errorCode)
    {
        if (collationUri is null)
        {
            throw new ArgumentNullException(nameof(collationUri));
        }
        if (collationUri == NamespaceConstant.CodepointCollationUri)
        {
            return Expr.Sort.CodepointCollator.Instance;
        }
        string absoluteUri;
        try
        {
            absoluteUri = baseUri is null ? collationUri : Functions.ResolveUri.MakeAbsolute(collationUri, baseUri).ToString();
        }
        catch (Exception e) when (e is UriFormatException or ArgumentException or XPathException)
        {
            throw new XPathException("Collation name is not a valid URI: " + collationUri + " (base = " + baseUri + ")", errorCode);
        }
        return GetCollation(absoluteUri) ?? throw new XPathException("Unknown collation " + absoluteUri, errorCode);
    }

    /// <summary>
    /// The collation with a given URI, or null if it isn't known: the built-in collations, then
    /// those registered with <see cref="RegisterCollation"/>, then <see cref="CollationUriResolver"/>'s.
    /// </summary>
    /// <param name="collationName">The absolute collation URI (null means the code point collation).</param>
    /// <exception cref="XPathException">The URI is recognized but its parameters are wrong.</exception>
    public IStringCollator? GetCollation(string? collationName)
    {
        if (collationName is null || collationName == NamespaceConstant.CodepointCollationUri)
        {
            return Expr.Sort.CodepointCollator.Instance;
        }
        if (collationName == NamespaceConstant.Html5CaseBlindCollationUri)
        {
            return Expr.Sort.Html5CaseBlindCollator.Instance;
        }
        if (collationName == NamespaceConstant.UnicodeCaseBlindCollationUri)
        {
            return Expr.Sort.UnicodeCaseBlindCollator.Instance;
        }
        if (collationName.StartsWith(Expr.Sort.AlphanumericCollator.Prefix, StringComparison.Ordinal))
        {
            // SAXON-BUGS.md 46: the Java makes a collation over null when the base is unknown.
            var baseCollator = GetCollation(collationName.Substring(Expr.Sort.AlphanumericCollator.Prefix.Length));
            return baseCollator is null ? null : new Expr.Sort.AlphanumericCollator(baseCollator);
        }
        return _collationMap.TryGetValue(collationName, out var collator)
            ? collator
            : CollationUriResolver.Resolve(collationName, this);
    }

    /// <summary>XSD 1.0 (for <see cref="XsdVersion"/>).</summary>
    public const int Xsd10 = 10;

    /// <summary>XSD 1.1 (for <see cref="XsdVersion"/>).</summary>
    public const int Xsd11 = 11;

    /// <summary>
    /// The version of XML Schema whose rules apply, <see cref="Xsd10"/> or <see cref="Xsd11"/>
    /// (Java <c>getXsdVersion()</c>, Feature.XSD_VERSION); XSD 1.1 by default. Regular
    /// expressions follow XSD 1.1's syntax when it is 1.1.
    /// </summary>
    public int XsdVersion { get; set; } = Xsd11;

    /// <summary>
    /// How many times a regular expression may backtrack before matching fails with an error,
    /// or -1 for no limit (Feature.REGEX_BACKTRACKING_LIMIT); 10,000,000 by default.
    /// </summary>
    public int RegexBacktrackingLimit { get; set; } = 10000000;

    /// <summary>
    /// Compiles a regular expression with its flags, for a language such as <c>"XP31"</c> or
    /// <c>"XP31/XSD11"</c>, adding any warnings to a list if one is given. (The Java asks the
    /// platform, <c>JavaPlatform.compileRegularExpression</c>, which is ported here.)
    /// </summary>
    /// <exception cref="Trans.XPathException">The flags (FORX0001) or the regular expression (FORX0002) are invalid.</exception>
    /// <exception cref="NotSupportedException">
    /// The flags ask for the platform's own regular expressions (<c>!</c>, or <c>j</c> after a
    /// semicolon), which the Java gives with <c>java.util.regex</c>: not ported.
    /// </exception>
    public Regex.IRegularExpression CompileRegularExpression(Str.UnicodeString regex, string flags, string hostLanguage, IList<string>? warnings)
    {
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        // "!" is a flag (undocumented) asking for the platform's own regex syntax
        if (flags.IndexOf('!') >= 0)
        {
            throw new NotSupportedException("The platform's own regular expressions (flag '!') aren't ported");
        }
        // implementation-defined flags follow a semicolon in the flags string
        var semi = flags.IndexOf(';');
        if (semi >= 0 && flags.IndexOf('j', semi) >= 0)
        {
            throw new NotSupportedException("The platform's own regular expressions (flag ';j') aren't ported");
        }
        return new Regex.ARegularExpression(regex, flags, hostLanguage, warnings, this);
    }

    /// <summary>
    /// The functions in the <c>fn:</c> namespace for XSLT: 20 gives XPath 2.0's, 30, 31 or
    /// 305 XSLT 3.0's (XPath 3.1's with XSLT's own).
    /// </summary>
    /// <param name="version">The version times ten.</param>
    /// <exception cref="ArgumentException">40 (XSLT 4.0 needs Saxon-PE) or an unknown version.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, which Saxon-PE overrides.")]
    public Functions.Registry.BuiltInFunctionSet GetXsltFunctionSet(int version) => version switch
    {
        20 => Functions.Registry.XPath20FunctionSet.Instance,
        30 or 31 or 305 => Functions.Registry.Xslt30FunctionSet.Instance,
        40 => throw new ArgumentException("XSLT 4.0 requires Saxon-PE or higher", nameof(version)),
        _ => throw new ArgumentException("Unsupported function library version " + version + " (must be 20|30|31|40)", nameof(version)),
    };

    /// <summary>The functions available in XSLT static expressions (<c>use-when</c>).</summary>
    /// <param name="version">The XSLT version times ten.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, which Saxon-PE overrides.")]
    public Functions.Registry.BuiltInFunctionSet GetUseWhenFunctionLibrary(int version) =>
        Functions.Registry.UseWhen30FunctionSet.GetInstance(version);

    /// <summary>The functions in the <c>fn:</c> namespace defined in the F&amp;O specification for an XPath version.</summary>
    /// <param name="version">The XPath version times ten (20, 30, 31).</param>
    /// <exception cref="ArgumentException">40, which needs Saxon-PE.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, which Saxon-PE overrides.")]
    public Functions.Registry.BuiltInFunctionSet GetXPathFunctionSet(int version) => version switch
    {
        20 => Functions.Registry.XPath20FunctionSet.Instance,
        30 or 305 => Functions.Registry.XPath30FunctionSet.Instance,
        31 => Functions.Registry.XPath31FunctionSet.Instance,
        40 => throw new ArgumentException("Version 4.0 requires Saxon-PE or higher", nameof(version)),
        _ => Functions.Registry.XPath31FunctionSet.Instance,
    };

    /// <summary>Makes a function in the <c>fn:</c> namespace, or returns null if there's none with that name and arity.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="languageVersion">The XPath version times ten.</param>
    /// <exception cref="ArgumentException">Version 40, which needs Saxon-PE.</exception>
    public Functions.SystemFunction? MakeSystemFunction(string localName, int arity, int languageVersion)
    {
        try
        {
            return GetXsltFunctionSet(languageVersion <= 31 ? 30 : 40).MakeFunction(localName, arity);
        }
        catch (Trans.XPathException)
        {
            return null;
        }
    }

    /// <summary>Makes a function in the XPath 4.0 <c>fn:</c> namespace.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <exception cref="ArgumentException">Always: XPath 4.0 needs Saxon-PE.</exception>
    public Functions.SystemFunction? MakeSystemFunction40(string localName, int arity) =>
        MakeSystemFunction(localName, arity, 40);

    private readonly Dictionary<int, Functions.FunctionLibraryList> _builtInExtensionLibraryList = new(4);

    /// <summary>
    /// The built-in function libraries outside the <c>fn:</c> namespace: the <c>saxon:</c>,
    /// <c>math:</c>, <c>map:</c> and <c>array:</c> functions, and EXSLT's <c>exsl:</c> functions.
    /// </summary>
    /// <param name="version">The XPath version times ten.</param>
    public Functions.FunctionLibraryList GetBuiltInExtensionLibraryList(int version)
    {
        if (version != 40)
        {
            version = 31;
        }
        lock (_builtInExtensionLibraryList)
        {
            if (!_builtInExtensionLibraryList.TryGetValue(version, out var result))
            {
                result = MakeBuiltInExtensionLibraryList(version);
                _builtInExtensionLibraryList[version] = result;
            }
            return result;
        }
    }

    /// <summary>
    /// Makes the list <see cref="GetBuiltInExtensionLibraryList"/> keeps: in Saxon-HE, the
    /// <c>saxon:</c> functions of <see cref="VendorFunctionSet"/>, then <c>math:</c>,
    /// <c>map:</c>, <c>array:</c> and EXSLT's <c>exsl:</c>.
    /// </summary>
    /// <param name="version">The XPath version times ten (31 or 40).</param>
    protected virtual Functions.FunctionLibraryList MakeBuiltInExtensionLibraryList(int version)
    {
        var result = new Functions.FunctionLibraryList();
        result.AddFunctionLibrary(VendorFunctionSet);
        result.AddFunctionLibrary(Functions.MathFunctionSet.GetInstance(version));
        result.AddFunctionLibrary(Ma.Map.MapFunctionSet.GetInstance(version));
        result.AddFunctionLibrary(Ma.Arrays.ArrayFunctionSet.GetInstance(version));
        result.AddFunctionLibrary(Functions.Registry.ExsltCommonFunctionSet.Instance);
        return result;
    }

    /// <summary>
    /// The Saxon extension functions (namespace <c>saxon:</c>) this edition has (Java
    /// <c>getVendorFunctionSet</c>): in Saxon-HE, <see cref="Functions.Registry.VendorFunctionSetHE"/>.
    /// </summary>
    public virtual Functions.Registry.BuiltInFunctionSet VendorFunctionSet => Functions.Registry.VendorFunctionSetHE.Instance;

    /// <summary>
    /// The optimizations this edition allows (Java <c>getPermittedOptimizerOptions</c>): in
    /// Saxon-HE, <see cref="Expr.Parser.OptimizerOptions.FullHeOptimization"/>.
    /// </summary>
    public virtual Expr.Parser.OptimizerOptions PermittedOptimizerOptions => Expr.Parser.OptimizerOptions.FullHeOptimization;

    /// <summary>
    /// Whether streamability rules are applied (Java <c>isStreamabilityEnabled</c>): never in
    /// Saxon-HE, where streamable constructs are evaluated as unstreamed ones.
    /// </summary>
    public virtual bool IsStreamabilityEnabled => false;

    /// <summary>
    /// Whether an extension instruction is available (Java <c>isExtensionElementAvailable</c>):
    /// Saxon-HE has none, so never.
    /// </summary>
    /// <param name="qName">The instruction's name.</param>
    public virtual bool IsExtensionElementAvailable(Om.StructuredQName qName)
    {
        _ = qName;
        return false;
    }

    private Expr.IXPathContext? _conversionContext;

    /// <summary>
    /// A dynamic context for conversions that need one (such as for the implicit timezone) when
    /// no other is available (Java <c>getConversionContext()</c>).
    /// </summary>
    public Expr.IXPathContext ConversionContext => _conversionContext ??= new Expr.EarlyEvaluationContext(this);

    /// <summary>The type hierarchy, which answers how item types relate (Java <c>getTypeHierarchy()</c>).</summary>
    public TypeHierarchy TypeHierarchy => _typeHierarchy ??= new TypeHierarchy(this);

    /// <summary>The allocator of document numbers, so each tree gets a different one.</summary>
    public DocumentNumberAllocator DocumentNumberAllocator
    {
        get => _documentNumberAllocator;
        set => _documentNumberAllocator = value ?? throw new ArgumentNullException(nameof(value));
    }

    private DocumentNumberAllocator _documentNumberAllocator = new();

    /// <summary>The default collation's URI: the Unicode code point collation unless changed.</summary>
    public string DefaultCollationName { get; set; } = NamespaceConstant.CodepointCollationUri;

    /// <summary>XML 1.0 (for <see cref="XmlVersion"/>).</summary>
    public const int Xml10 = 10;

    /// <summary>XML 1.1 (for <see cref="XmlVersion"/>), which the port's parser doesn't read.</summary>
    public const int Xml11 = 11;

    /// <summary>
    /// The XML version whose rules check characters and names, <see cref="Xml10"/> (Java
    /// <c>getXMLVersion</c>, <c>setXMLVersion</c>, Feature.XML_VERSION). The port reads and
    /// writes XML 1.0 only, so it's always <see cref="Xml10"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">Set to <see cref="Xml11"/>.</exception>
    /// <exception cref="ArgumentException">Set to another value.</exception>
    public int XmlVersion
    {
        get => Xml10;
        set
        {
            switch (value)
            {
                case Xml10:
                    return;
                case Xml11:
                    throw new NotSupportedException("The port supports XML 1.0 only");
                default:
                    throw new ArgumentException("XML version must be Xml10 or Xml11", nameof(value));
            }
        }
    }

    /// <summary>
    /// The version of the map specification in use (Java <c>getMapSpecVersion</c>): 31, XPath
    /// 3.1's maps.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java.")]
    public int MapSpecVersion => 31;

    /// <summary>
    /// Tests whether a code point is a valid XML character: by XML 1.0's rules, as
    /// <see cref="XmlVersion"/> is always 1.0.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, which depends on the configuration's XML version.")]
    public Func<int, bool> ValidCharacterChecker => Serialize.CharCode.XmlCharacterData.IsValid10;

    /// <summary>
    /// The factory for numberers in languages other than English, or null (the default) to use
    /// only English.
    /// </summary>
    public LocalizerFactory? LocalizerFactory { get; set; }

    /// <summary>
    /// A numberer for a language and country: the localizer factory's, or the English one if
    /// there's no factory or it has none for the language.
    /// </summary>
    /// <param name="language">The language, or null.</param>
    /// <param name="country">The country, or null.</param>
    public INumberer MakeNumberer(string? language, string? country)
    {
        if (LocalizerFactory is null)
        {
            var numberer = new Expr.Number.NumbererEn();
            if (language is not null)
            {
                numberer.Language = language;
            }
            if (country is not null)
            {
                numberer.Country = country;
            }
            return numberer;
        }
        return LocalizerFactory.GetNumberer(language, country) ?? new Expr.Number.NumbererEn();
    }

    private string _defaultLanguage = PlatformDefaultLanguage();

    /// <summary>
    /// The default language for number and date formatting: unless set, the language of the
    /// current culture (Java: of the JVM's default locale).
    /// </summary>
    /// <exception cref="ArgumentException">The value set isn't a valid <c>xs:language</c>.</exception>
    public string DefaultLanguage
    {
        get => _defaultLanguage;
        set
        {
            if (value is null || StringConverter.StringToLanguage.Instance.Validate(Str.StringView.Of(value).Tidy()) is not null)
            {
                throw new ArgumentException("The default language must be a valid language code", nameof(value));
            }
            _defaultLanguage = value;
        }
    }

    /// <summary>
    /// The default country for date formatting: unless set, the country of the current culture
    /// (Java: of the JVM's default locale), or "US" for the invariant culture, as the JVM
    /// takes en-US where the platform names no locale.
    /// </summary>
    public string DefaultCountry { get; set; } = PlatformDefaultCountry();

    // Java's JavaPlatform.getDefaultCountry(): Locale.getDefault().getCountry().
    private static string PlatformDefaultCountry()
    {
        var name = System.Globalization.CultureInfo.CurrentCulture.Name;
        if (name.Length == 0)
        {
            return "US";
        }
        try
        {
            return new System.Globalization.RegionInfo(name).TwoLetterISORegionName;
        }
        catch (ArgumentException)
        {
            // A neutral culture, such as "fr", names no country.
            return "";
        }
    }

    // Java's JavaPlatform.getDefaultLanguage(): Locale.getDefault().getLanguage(). The invariant
    // culture's "iv" isn't a language, so it gives "en".
    private static string PlatformDefaultLanguage()
    {
        var lang = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
        return lang == "iv" ? "en" : lang;
    }

    /// <summary>
    /// Whether nodes built with another configuration can be used with this one: they must
    /// share the name pool and the document number allocator.
    /// </summary>
    /// <param name="other">The other configuration.</param>
    public bool IsCompatible(Configuration other) =>
        other is not null && NamePool == other.NamePool && DocumentNumberAllocator == other.DocumentNumberAllocator;

    /// <summary>
    /// Whether a node is a streamed node. Always false: streaming needs Saxon-EE, as the Java
    /// says.
    /// </summary>
    /// <param name="node">The node.</param>
    public virtual bool IsStreamedNode(INodeInfo node) => false;

    /// <summary>
    /// Whether trees built from source documents keep line and column numbers (Java
    /// <c>isLineNumbering()</c>, Feature.LINE_NUMBERING); false by default.
    /// </summary>
    public bool LineNumbering { get; set; }

    /// <summary>
    /// Makes the error reporters this configuration hands out (Java
    /// <c>setErrorReporterFactory</c>); null, the default, for a
    /// <see cref="StandardErrorReporter"/> writing to <see cref="Logger"/>.
    /// </summary>
    public Func<Configuration, IErrorReporter>? ErrorReporterFactory { get; set; }

    /// <summary>
    /// A new error reporter, from <see cref="ErrorReporterFactory"/> if it's set, otherwise a
    /// <see cref="StandardErrorReporter"/> writing to <see cref="Logger"/>.
    /// (Java <c>makeErrorReporter()</c>.)
    /// </summary>
    public virtual IErrorReporter MakeErrorReporter() =>
        ErrorReporterFactory is { } factory ? factory(this) : new StandardErrorReporter(Logger);

    /// <summary>
    /// Reports a fatal error to a new error reporter (<see cref="MakeErrorReporter"/>), unless
    /// it has been reported already, and marks it reported.
    /// </summary>
    /// <param name="err">The error.</param>
    public void ReportFatalError(Trans.XPathException err)
    {
        if (err is null)
        {
            throw new ArgumentNullException(nameof(err));
        }
        if (!err.HasBeenReported)
        {
            MakeErrorReporter().Report(new Trans.XmlProcessingException(err));
            err.HasBeenReported = true;
        }
    }

    /// <summary>
    /// Writes a result document of <c>xsl:result-document</c>; Saxon-EE overrides this to
    /// write it on another thread.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <param name="content">Evaluates the content.</param>
    /// <param name="context">The dynamic context.</param>
    public virtual void ProcessResultDocument(Expr.Instruct.ResultDocument instruction, Expr.Elab.PushEvaluator content,
        Expr.IXPathContext context) =>
        (instruction ?? throw new ArgumentNullException(nameof(instruction))).ProcessInstruction(content, context);

    /// <summary>
    /// Where this configuration's messages go, such as the optimizer's trace, and by default
    /// the output of <c>fn:trace</c> (Java <c>getLogger()</c>/<c>setLogger()</c>); a
    /// <see cref="StandardLogger"/> writing to standard error unless set.
    /// </summary>
    public Logger Logger
    {
        get => _logger;
        set => _logger = value ?? throw new ArgumentNullException(nameof(value));
    }

    private Logger _logger = new StandardLogger();

    /// <summary>
    /// What <c>fn:environment-variable</c> and <c>fn:available-environment-variables</c> read (Java
    /// <c>Feature.ENVIRONMENT_VARIABLE_RESOLVER</c>); the process's environment unless set.
    /// </summary>
    public IEnvironmentVariableResolver EnvironmentVariableResolver { get; set; } = new StandardEnvironmentVariableResolver();

    /// <summary>
    /// The resolver asked first for resources (documents, text files, …), or null. When it's
    /// null, or gives null, the <see cref="DirectResourceResolver"/> reads the resource. A
    /// <see cref="CatalogResourceResolver"/> resolves URIs with XML catalogs (the command line's
    /// <c>-catalog</c> option sets one). In the Java the default is a
    /// <c>CatalogResourceResolver</c> with no catalogs; here it's null.
    /// </summary>
    public IResourceResolver? ResourceResolver { get; set; }

    /// <summary>
    /// The URI schemes from which resources may be read (Java <c>getProtocolRestrictor</c>):
    /// <c>all</c> unless <see cref="Feature.AllowedProtocols"/> is set. Setting that feature also
    /// wraps <see cref="ResourceResolver"/> in the rule; the <see cref="DirectResourceResolver"/>
    /// and the <see cref="Resource.StandardCollectionFinder"/> check it too.
    /// </summary>
    public ProtocolRestrictor ProtocolRestrictor { get; private set; } = new("all");

    /// <summary>
    /// Decides whether the <c>media</c> pseudo-attribute of an <c>xml-stylesheet</c> processing
    /// instruction matches the media asked for (<see cref="Sagain.Api.XsltCompiler.GetAssociatedStylesheet"/>):
    /// <c>Compare(piMedia, requestedMedia)</c> gives 0 for a match. Saxon doesn't implement CSS 3
    /// media queries; the default gives 0 for everything, so the media is ignored. Comparing the
    /// strings for equality is what earlier Saxon releases did.
    /// </summary>
    public IComparer<string> MediaQueryEvaluator { get; set; } = Comparer<string>.Create((_, _) => 0);

    private readonly Dictionary<string, IResourceCollection> _registeredCollections = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _fileExtensions = new(StringComparer.Ordinal)
    {
        ["xml"] = "application/xml",
        ["html"] = "application/html",
        ["atom"] = "application/atom",
        ["xsl"] = "application/xml+xslt",
        ["xslt"] = "application/xml+xslt",
        ["xsd"] = "application/xml+xsd",
        ["txt"] = "text/plain",
        ["MF"] = "text/plain",
        ["class"] = "application/java",
        ["json"] = "application/json",
        [""] = "application/unknown",
    };
    private readonly Dictionary<string, ResourceFactory> _resourceFactoryMapping = new(StringComparer.Ordinal)
    {
        ["application/xml"] = Resource.XmlResource.Factory,
        ["text/xml"] = Resource.XmlResource.Factory,
        ["application/html"] = Resource.XmlResource.Factory,
        ["text/html"] = Resource.XmlResource.Factory,
        ["application/atom"] = Resource.XmlResource.Factory,
        ["application/xml+xslt"] = Resource.XmlResource.Factory,
        ["application/xml+xsd"] = Resource.XmlResource.Factory,
        ["application/rdf+xml"] = Resource.XmlResource.Factory,
        ["text/plain"] = Resource.UnparsedTextResource.Factory,
        ["application/java"] = Resource.BinaryResource.Factory,
        ["application/binary"] = Resource.BinaryResource.Factory,
        ["application/json"] = Resource.JSONResource.Factory,
        ["application/unknown"] = Resource.UnknownResource.Factory,
    };

    /// <summary>
    /// The URI of the default collection, for <c>fn:collection()</c> with no argument (or an
    /// empty one), or null if there is none.
    /// </summary>
    public string? DefaultCollection { get; set; }

    /// <summary>
    /// What finds the collection for a collection URI; a <see cref="Resource.StandardCollectionFinder"/>
    /// unless set (the Java's platform sets it). Registered collections
    /// (<see cref="RegisterCollection"/>) are found first.
    /// </summary>
    public CollectionFinder? CollectionFinder { get; set; } = new Resource.StandardCollectionFinder().FindCollection;

    /// <summary>
    /// Whether every collection is stable, so that two calls of <c>fn:collection</c> with the same
    /// URI give the same nodes (Java <c>Feature.STABLE_COLLECTION_URI</c>). False by default.
    /// </summary>
    public bool StableCollectionUri { get; set; }

    /// <summary>
    /// Registers a collection, to be found by its URI before the <see cref="CollectionFinder"/> is asked.
    /// </summary>
    /// <param name="collectionUri">The collection's URI.</param>
    /// <param name="collection">The collection, or null to remove the registration.</param>
    public void RegisterCollection(string collectionUri, IResourceCollection? collection)
    {
        if (collectionUri is null)
        {
            throw new ArgumentNullException(nameof(collectionUri));
        }
        lock (_registeredCollections)
        {
            if (collection is null)
            {
                // The Java puts null in its map, which makes the URI unregistered.
                _registeredCollections.Remove(collectionUri);
            }
            else
            {
                _registeredCollections[collectionUri] = collection;
            }
        }
    }

    /// <summary>The collection registered for a URI, or null.</summary>
    /// <param name="uri">The collection URI, or null (which has none).</param>
    public IResourceCollection? GetRegisteredCollection(string? uri)
    {
        if (uri is null)
        {
            return null;
        }
        lock (_registeredCollections)
        {
            return _registeredCollections.TryGetValue(uri, out var c) ? c : null;
        }
    }

    /// <summary>Says which media type a file extension (without its dot) means, for collections.</summary>
    /// <param name="extension">The extension, such as "xml"; "" for files whose type isn't known.</param>
    /// <param name="mediaType">The media type.</param>
    public void RegisterFileExtension(string extension, string mediaType)
    {
        if (extension is null)
        {
            throw new ArgumentNullException(nameof(extension));
        }
        lock (_fileExtensions)
        {
            _fileExtensions[extension] = mediaType;
        }
    }

    /// <summary>Says how to make a resource of a media type, for collections.</summary>
    /// <param name="contentType">The media type.</param>
    /// <param name="factory">What makes the resources.</param>
    public void RegisterMediaType(string contentType, ResourceFactory factory)
    {
        if (contentType is null)
        {
            throw new ArgumentNullException(nameof(contentType));
        }
        lock (_resourceFactoryMapping)
        {
            _resourceFactoryMapping[contentType] = factory;
        }
    }

    /// <summary>
    /// The media type of a file extension, or, if it isn't registered, the media type registered
    /// for "" (application/unknown, unless changed).
    /// </summary>
    /// <param name="extension">The extension, without its dot.</param>
    public string? GetMediaTypeForFileExtension(string extension)
    {
        lock (_fileExtensions)
        {
            if (_fileExtensions.TryGetValue(extension, out var mediaType))
            {
                return mediaType;
            }
            return _fileExtensions.TryGetValue("", out mediaType) ? mediaType : null;
        }
    }

    /// <summary>What makes resources of a media type, or null if none is registered.</summary>
    /// <param name="mediaType">The media type.</param>
    public ResourceFactory? GetResourceFactoryForMediaType(string? mediaType)
    {
        if (mediaType is null)
        {
            return null;
        }
        lock (_resourceFactoryMapping)
        {
            return _resourceFactoryMapping.TryGetValue(mediaType, out var f) ? f : null;
        }
    }

    /// <summary>
    /// The default options for parsing source documents (Java <c>getParseOptions</c>): none
    /// set, unless changed.
    /// </summary>
    public ParseOptions ParseOptions
    {
        get => _parseOptions;
        set => _parseOptions = value ?? throw new ArgumentNullException(nameof(value));
    }

    private ParseOptions _parseOptions = new();

    /// <summary>
    /// The schema validation mode for source documents, a <see cref="Validation"/> code, kept in
    /// <see cref="ParseOptions"/> (Java <c>getSchemaValidationMode</c>,
    /// <c>setSchemaValidationMode</c>, Feature.SCHEMA_VALIDATION). Saxon-HE has no schemas, so,
    /// as in the Java, it changes nothing when parsing.
    /// </summary>
    public int SchemaValidationMode
    {
        get => ParseOptions.SchemaValidationMode;
        set => ParseOptions = ParseOptions.WithSchemaValidationMode(value);
    }

    /// <summary>
    /// Whether source documents are validated against their DTD (Java <c>isValidation</c>,
    /// <c>setValidation</c>): whether <see cref="ParseOptions"/>' DTD validation mode is strict
    /// or lax. The port's parser can't validate against a DTD, so it can only be set false.
    /// </summary>
    /// <exception cref="NotSupportedException">Set true.</exception>
    public bool IsValidation
    {
        get => ParseOptions.DtdValidationMode is Validation.Strict or Validation.Lax;
        set
        {
            if (value)
            {
                throw new NotSupportedException("DTD validation is not available in the port");
            }
            ParseOptions = ParseOptions.WithDtdValidationMode(Validation.Strip);
        }
    }

    /// <summary>
    /// Whether XInclude is applied to source documents, stylesheets and schemas (Java
    /// <c>isXIncludeAware</c>, <c>setXIncludeAware</c>, Feature.XINCLUDE), kept in
    /// <see cref="ParseOptions"/>; false by default. The port's parser has no XInclude, so it
    /// can only be set false.
    /// </summary>
    /// <exception cref="NotSupportedException">Set true.</exception>
    public bool IsXIncludeAware
    {
        get => ParseOptions.IsXIncludeAware;
        set
        {
            if (value)
            {
                throw new NotSupportedException("The configuration feature " + Lib.FeatureKeys.Xinclude + " is not available in the port");
            }
            ParseOptions = ParseOptions.WithXIncludeAware(false);
        }
    }

    /// <summary>
    /// Whether all whitespace text nodes are stripped from source documents (Java
    /// <c>isStripsAllWhiteSpace</c>): whether <see cref="ParseOptions"/>' space-stripping rule
    /// is <see cref="AllElementsSpaceStrippingRule"/>, as Feature.STRIP_WHITESPACE "all" sets.
    /// </summary>
    public bool IsStripsAllWhiteSpace => ParseOptions.SpaceStrippingRule == AllElementsSpaceStrippingRule.Instance;

    /// <summary>
    /// What reads the text of <c>unparsed-text()</c> and its relatives, unless a controller
    /// is given another; a <see cref="StandardUnparsedTextResolver"/> unless set.
    /// </summary>
    public IUnparsedTextUriResolver UnparsedTextUriResolver
    {
        get => _unparsedTextUriResolver;
        set => _unparsedTextUriResolver = value ?? throw new ArgumentNullException(nameof(value));
    }

    private IUnparsedTextUriResolver _unparsedTextUriResolver = new StandardUnparsedTextResolver();

    /// <summary>
    /// Whether calls out of XPath are allowed (Java <c>Feature.ALLOW_EXTERNAL_FUNCTIONS</c>): when
    /// false, no environment variables are visible. True by default.
    /// </summary>
    public bool AllowExternalFunctions { get; set; } = true;

    /// <summary>The sizes of recent tiny trees, used to size new ones (Java <c>getTreeStatistics()</c>).</summary>
    public TreeStatistics TreeStatistics { get; } = new();

    /// <summary>
    /// Whether attributes that got their values from defaults in a DTD or schema are marked
    /// as such in trees (Feature.MARK_DEFAULTED_ATTRIBUTES); false by default.
    /// </summary>
    public bool MarkDefaultedAttributes { get; set; }

    /// <summary>
    /// Whether attribute defaults from a DTD or schema are expanded when parsing (Java
    /// <c>isExpandAttributeDefaults()</c>); true by default.
    /// </summary>
    public bool ExpandAttributeDefaults { get; set; } = true;

    /// <summary>The rules for converting between atomic types (Java <c>getConversionRules()</c>).</summary>
    public ConversionRules ConversionRules { get; } = ConversionRules.Default;

    /// <summary>Makes a pipeline configuration for this configuration, with its default parse
    /// options and a new error reporter.</summary>
    public PipelineConfiguration MakePipelineConfiguration() =>
        new(this, ParseOptions) { ErrorReporter = MakeErrorReporter() };

    /// <summary>
    /// Builds a tiny tree from a whole document read by <paramref name="reader"/>, and returns
    /// the tree (Java <c>buildDocumentTree(Source)</c> with the default tree model).
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(XmlReader reader, string? systemId) =>
        BuildDocumentTree(reader, systemId, TreeModel.TinyTree);

    /// <summary>
    /// Builds a tree of a given kind from a whole document read by <paramref name="reader"/>,
    /// and returns the tree (Java <c>buildDocumentTree(Source, ParseOptions)</c> with a tree
    /// model in the options).
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="model">The kind of tree to build.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(XmlReader reader, string? systemId, TreeModel model) =>
        BuildDocumentTree(reader, systemId, model, null);

    /// <summary>
    /// Builds a tree of a given kind from a whole document read by <paramref name="reader"/>,
    /// removing whitespace text nodes as a space-stripping rule says (Java
    /// <c>buildDocumentTree(Source, ParseOptions)</c> with a tree model and space-stripping
    /// rule in the options).
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="model">The kind of tree to build.</param>
    /// <param name="spaceStrippingRule">Which whitespace text nodes to remove, or null to keep them all.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(XmlReader reader, string? systemId, TreeModel model, ISpaceStrippingRule? spaceStrippingRule)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        var pipe = MakePipelineConfiguration();
        var builder = model.MakeBuilder(pipe);
        builder.IsTiming = IsTiming;
        builder.LineNumbering = LineNumbering;
        builder.SystemId = systemId;
        IReceiver receiver = builder;
        if (spaceStrippingRule is not null && spaceStrippingRule != NoElementsSpaceStrippingRule.Instance)
        {
            receiver = spaceStrippingRule.MakeStripper(builder) ?? receiver;
        }
        XmlReaderSender.Send(reader, receiver, systemId);
        var newDoc = builder.CurrentRoot!;
        if (newDoc.NodeKind != Type.SaxonType.Document)
        {
            throw new Trans.XPathException("Source object represents a node other than a document node");
        }

        builder.Reset();
        return newDoc.TreeInfo;
    }

    /// <summary>
    /// Parses a document from text and builds a tiny tree. The DTD, with any external DTD and
    /// external entities, is read through the resource resolvers (only <c>file:</c> URIs
    /// unless <see cref="ResourceResolver"/> reads others), for entities, attribute defaults
    /// and ID attributes.
    /// </summary>
    /// <param name="input">The document's text.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(TextReader input, string? systemId) =>
        BuildDocumentTree(input, systemId, TreeModel.TinyTree);

    /// <summary>
    /// Parses a document from text and builds a tree of a given kind. The DTD and its
    /// external parts are read as <see cref="BuildDocumentTree(TextReader, string)"/> reads them.
    /// </summary>
    /// <param name="input">The document's text.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="model">The kind of tree to build.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(TextReader input, string? systemId, TreeModel model)
    {
        using var reader = XmlReaderSender.CreateReader(this, input, systemId);
        return BuildDocumentTree(reader, systemId, model);
    }

    /// <summary>
    /// Parses a document from text or bytes and builds a tiny tree, removing whitespace text
    /// nodes as a space-stripping rule says.
    /// </summary>
    /// <param name="text">The document's text, or null to read <paramref name="bytes"/>.</param>
    /// <param name="bytes">The document's bytes, read when <paramref name="text"/> is null.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="spaceStrippingRule">Which whitespace text nodes to remove, or null to keep them all.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(TextReader? text, Stream? bytes, string? systemId, ISpaceStrippingRule? spaceStrippingRule) =>
        BuildDocumentTree(text, bytes, systemId, spaceStrippingRule, TreeModel.TinyTree);

    /// <summary>
    /// Parses a document from text or bytes as
    /// <see cref="BuildDocumentTree(TextReader?, Stream?, string?, ISpaceStrippingRule?)"/> does,
    /// building a tree of the given model.
    /// </summary>
    /// <param name="text">The document's text, or null to read <paramref name="bytes"/>.</param>
    /// <param name="bytes">The document's bytes, read when <paramref name="text"/> is null.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="spaceStrippingRule">Which whitespace text nodes to remove, or null to keep them all.</param>
    /// <param name="model">The kind of tree to build.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(TextReader? text, Stream? bytes, string? systemId, ISpaceStrippingRule? spaceStrippingRule, TreeModel model)
    {
        using var reader = text is not null
            ? XmlReaderSender.CreateReader(this, text, systemId)
            : XmlReaderSender.CreateReader(this, bytes ?? throw new ArgumentNullException(nameof(bytes)), systemId);
        return BuildDocumentTree(reader, systemId, model, spaceStrippingRule);
    }

    /// <summary>
    /// Parses a document from bytes, detecting the encoding as XML does, and builds a tiny tree.
    /// The DTD and its external parts are read as <see cref="BuildDocumentTree(TextReader, string)"/>
    /// reads them.
    /// </summary>
    /// <param name="input">The document's bytes.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(Stream input, string? systemId)
    {
        using var reader = XmlReaderSender.CreateReader(this, input, systemId);
        return BuildDocumentTree(reader, systemId);
    }

    /// <summary>
    /// Builds a new tree from a source, with parsing options (Java
    /// <c>buildDocumentTree(Source, ParseOptions)</c>). Options not set in
    /// <paramref name="options"/> come from this configuration
    /// (<see cref="ParseOptions.ApplyDefaults"/>); the tree is of the options' model, with line
    /// numbers if <see cref="LineNumbering"/> or the options ask for them, and the events pass
    /// through the options' space stripper and filters (<see cref="Sender.Send(Source, IReceiver, ParseOptions)"/>).
    /// </summary>
    /// <param name="source">A <see cref="StreamSource"/> (read from its stream, its reader or its
    /// system ID), an <see cref="AugmentedSource"/>, or a <see cref="NodeSource"/> (whose
    /// document is copied: as in the Java, this always builds a new tree).</param>
    /// <param name="options">The options.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="Trans.XPathException">The document can't be read or isn't well-formed
    /// (SXXP0003), the source is a node other than a document node, or the options ask for DTD
    /// validation or XInclude, which the port's parser can't do.</exception>
    /// <remarks>The Java closes a stream it was given only if the options say
    /// <c>pleaseCloseAfterUse</c>, but its XML parser closes what it has read; the port's
    /// <see cref="XmlReader"/> doesn't, so a <see cref="StreamSource"/>'s stream and reader are
    /// always closed afterwards.</remarks>
    public ITreeInfo BuildDocumentTree(Source source, ParseOptions options)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (options.DtdValidationMode == Validation.Strict)
        {
            throw new Trans.XPathException("DTD validation isn't supported by this port's XML parser", "SXXP0003");
        }
        // A schema validation mode makes no difference: Saxon-HE has no schema validator, and
        // its getDocumentValidator passes the events on as they are.
        if (options.IsXIncludeAware)
        {
            throw new Trans.XPathException("XInclude is not supported by this port's XML parser", "SXXP0003");
        }
        try
        {
            options = options.ApplyDefaults(this);
            var pipe = MakePipelineConfiguration();
            var builder = options.Model.MakeBuilder(pipe);
            builder.IsTiming = IsTiming;
            builder.LineNumbering = LineNumbering || options.IsLineNumbering;
            builder.SystemId = source.SystemId;
            Sender.Send(source, builder, options);
            var newDoc = builder.CurrentRoot;
            if (newDoc is null || newDoc.NodeKind != Type.SaxonType.Document)
            {
                throw new Trans.XPathException("Source object represents a node other than a document node");
            }
            builder.Reset();
            return newDoc.TreeInfo;
        }
        finally
        {
            var contained = source is AugmentedSource a ? a.ContainedSource : source;
            if (contained is StreamSource)
            {
                ParseOptions.Close(contained);
            }
        }
    }
}
