// Ported from net/sf/saxon/Configuration.java (Saxon-HE 13.1): the configuration features
// (setConfigurationProperty, getConfigurationProperty and their helpers).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Sxpath;
using Saxon.Trace;
using Saxon.Trans;

namespace Saxon;

public partial class Configuration
{
    // The boolean features the port keeps in a set, as the Java keeps all of them; those with a
    // property of their own (AllowExternalFunctions and the like) are read and set through it.
    private readonly HashSet<int> _enabledProperties = [];

    // The string features (only ZIP_URI_PATTERN in Saxon-HE).
    private readonly Dictionary<int, string> _stringProperties = [];

    private static readonly HashSet<int> BooleanFeatures =
    [
        FeatureCode.AllowExternalFunctions, FeatureCode.AllowMultithreading, FeatureCode.AllowSyntaxExtensions,
        FeatureCode.AssertionsCanSeeComments, FeatureCode.CompileWithTracing, FeatureCode.DebugByteCode,
        FeatureCode.DisableXslEvaluate, FeatureCode.DisplayByteCode, FeatureCode.DtdValidation,
        FeatureCode.EagerEvaluation, FeatureCode.ExpandAttributeDefaults, FeatureCode.ExpathFileDeleteTemporaryFiles,
        FeatureCode.GenerateByteCode, FeatureCode.IgnoreSaxSourceParser, FeatureCode.ImplicitSchemaImports,
        FeatureCode.MarkDefaultedAttributes, FeatureCode.MonitorHotSpotByteCode, FeatureCode.MultipleSchemaImports,
        FeatureCode.PreEvaluateDocFunction, FeatureCode.RecognizeUriQueryParameters,
        FeatureCode.RetainDtdAttributeTypes, FeatureCode.StableCollectionUri, FeatureCode.StableUnparsedText,
        FeatureCode.StreamingFallback, FeatureCode.StrictStreamability, FeatureCode.SuppressEvaluationExpiryWarning,
        FeatureCode.SuppressXpathWarnings, FeatureCode.SuppressXsltNamespaceCheck, FeatureCode.TraceExternalFunctions,
        FeatureCode.TraceOptimizerDecisions, FeatureCode.UsePiDisableOutputEscaping, FeatureCode.UseTypedValueCache,
        FeatureCode.XqueryMultipleModuleImports, FeatureCode.RetainNodeForDiagnostics,
        FeatureCode.AllowUnresolvedSchemaComponents, FeatureCode.AllowImplausibleExpressions,
    ];

    private static readonly HashSet<int> StringFeatures = [FeatureCode.ZipUriPattern];

    /// <summary>The tree model for source documents, kept in <see cref="ParseOptions"/> (Java
    /// <c>getTreeModel()</c>, <c>setTreeModel</c>, Feature.TREE_MODEL): the tiny tree unless set.</summary>
    public TreeModel DefaultTreeModel
    {
        get => ParseOptions.Model;
        set => ParseOptions = ParseOptions.WithModel(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Whether to report how long compiling and running take (Java <c>isTiming()</c>,
    /// Feature.TIMING); false by default.</summary>
    public bool IsTiming { get; set; }

    /// <summary>Whether to report schema validation errors as warnings (Feature.VALIDATION_WARNINGS).
    /// Saxon-HE has no schema validation, so it changes nothing.</summary>
    public bool IsValidationWarnings { get; set; }

    /// <summary>The name of the default regular expression engine (Feature.DEFAULT_REGEX_ENGINE):
    /// "S", Saxon's, unless set.</summary>
    public string DefaultRegexEngine { get; set; } = "S";

    /// <summary>The trace listener for every run, or null (Feature.TRACE_LISTENER); setting it
    /// also sets <see cref="IsCompileWithTracing"/>.</summary>
    public ITraceListener? TraceListener
    {
        get => _traceListener;
        set
        {
            _traceListener = value;
            SetCompileWithTracing(value is not null);
        }
    }

    private ITraceListener? _traceListener;
    private string? _traceListenerClass;

    /// <summary>
    /// The name of the class of trace listener made for each run, or null for none
    /// (Feature.TRACE_LISTENER_CLASS): a name for .NET's <see cref="System.Type.GetType(string)"/>.
    /// Setting it checks that the class can be made, and sets <see cref="IsCompileWithTracing"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The class can't be made, or isn't a trace listener.</exception>
    public string? TraceListenerClass
    {
        get => _traceListenerClass;
        set
        {
            if (value is null)
            {
                _traceListenerClass = null;
                SetCompileWithTracing(false);
            }
            else
            {
                try
                {
                    MakeTraceListener(value);
                }
                catch (XPathException err)
                {
                    throw new ArgumentException(value + ": " + err.Message, err);
                }
                _traceListenerClass = value;
                SetCompileWithTracing(true);
            }
        }
    }

    /// <summary>The file a trace listener made from <see cref="TraceListenerClass"/> writes to, or
    /// null for the standard error stream (Feature.TRACE_LISTENER_OUTPUT_FILE).</summary>
    public string? TraceListenerOutputFile { get; set; }

    /// <summary>Whether stylesheets and queries are compiled with trace code (Feature.COMPILE_WITH_TRACING).</summary>
    public bool IsCompileWithTracing => _enabledProperties.Contains(FeatureCode.CompileWithTracing);

    /// <summary>
    /// Sets whether stylesheets and queries are compiled with trace code, giving the default
    /// compiler options the code injectors for XSLT and XQuery, or taking them away.
    /// </summary>
    /// <param name="trace">Whether to.</param>
    public void SetCompileWithTracing(bool trace)
    {
        if (trace)
        {
            _enabledProperties.Add(FeatureCode.CompileWithTracing);
        }
        else
        {
            _enabledProperties.Remove(FeatureCode.CompileWithTracing);
        }
        DefaultXsltCompilerInfo.CodeInjector = trace ? new XsltTraceCodeInjector() : null;
        DefaultStaticQueryContext.CodeInjector = trace ? new XQueryTraceCodeInjector() : null;
    }

    /// <summary>
    /// The trace listener for a run: <see cref="TraceListener"/> if set, otherwise a new one of
    /// <see cref="TraceListenerClass"/>, otherwise null.
    /// </summary>
    /// <exception cref="XPathException">The class can't be made.</exception>
    public ITraceListener? MakeTraceListener()
    {
        if (_traceListener is not null)
        {
            return _traceListener;
        }
        if (_traceListenerClass is not null)
        {
            return MakeTraceListener(_traceListenerClass);
        }
        return null;
    }

    /// <summary>
    /// Makes a trace listener of a named class, writing to <see cref="TraceListenerOutputFile"/>
    /// if that is set.
    /// </summary>
    /// <param name="className">The class name, for .NET's <see cref="System.Type.GetType(string)"/>.</param>
    /// <exception cref="XPathException">The class can't be made, or isn't a trace listener, or
    /// the file can't be opened.</exception>
    public ITraceListener MakeTraceListener(string className)
    {
        object? obj;
        try
        {
            var type = System.Type.GetType(className, throwOnError: true)!;
            obj = Activator.CreateInstance(type);
        }
        catch (Exception e) when (e is TypeLoadException or FileNotFoundException or MissingMethodException
                                      or System.Reflection.TargetInvocationException or MemberAccessException)
        {
            // As the Java's DynamicLoader, which names a class that isn't there "required class".
            var id = e is TypeLoadException ? "required class" : className + ": " + e.Message;
            throw new XPathException("Failed to load " + id, e);
        }
        if (obj is ITraceListener listener)
        {
            var destination = TraceListenerOutputFile;
            if (destination is not null)
            {
                try
                {
                    listener.SetOutputDestination(new StandardLogger(new StreamWriter(destination) { AutoFlush = true }));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new XPathException(e.Message, e);
                }
            }
            return listener;
        }
        throw new XPathException("Class " + className + " is not a TraceListener");
    }

    /// <summary>Makes a compiled query from its parsed body, passing it to the main module's code
    /// injector, if any (Java <c>makeXQueryExpression</c>).</summary>
    /// <param name="exp">The query body.</param>
    /// <param name="mainModule">The main module.</param>
    /// <exception cref="XPathException">A static error.</exception>
#pragma warning disable CA1822 // An instance member, as in the Java
    public Query.XQueryExpression MakeXQueryExpression(Expr.Expression exp, Query.QueryModule mainModule)
#pragma warning restore CA1822
    {
        var xqe = new Query.XQueryExpression(exp, mainModule);
        mainModule?.CodeInjector?.Process(xqe);
        return xqe;
    }

    /// <summary>The XPath version for XSD assertions (Feature.XPATH_VERSION_FOR_XSD): 20 unless set, as in the Java.</summary>
    public int XPathVersionForXsd { get; private set; } = 20;

    /// <summary>
    /// Sets a configuration feature by its name (Java <c>setConfigurationProperty(String, Object)</c>).
    /// </summary>
    /// <param name="name">The feature's name, a URI of <see cref="FeatureKeys"/>.</param>
    /// <param name="value">Its value: of the feature's type, or a string that names a boolean or
    /// integer value.</param>
    /// <exception cref="ArgumentException">The name isn't a feature, or the value is wrong for it.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetConfigurationProperty(string name, object? value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (FeatureIndex.GetData(name) is { } data)
        {
            SetFeature(data, value);
        }
        else if (name.StartsWith(FeatureKeys.XmlParserFeature, StringComparison.Ordinal)
                 || name.StartsWith(FeatureKeys.XmlParserProperty, StringComparison.Ordinal))
        {
            // The Java passes these to the SAX parser; System.Xml has no such features.
            throw new NotSupportedException("XML parser features and properties are not available in the port: " + name);
        }
        else
        {
            throw new ArgumentException("Unrecognized configuration feature: " + name);
        }
    }

    /// <summary>Sets a configuration feature (Java <c>setConfigurationProperty(Feature, T)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="ArgumentException">The value is wrong for the feature.</exception>
    /// <exception cref="NotSupportedException">The feature needs something the port hasn't got.</exception>
    public void SetConfigurationProperty<T>(Feature<T> feature, T value)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        SetFeature(FeatureIndex.GetData(feature.Code)!, value);
    }

    /// <summary>Sets a feature (Java <c>setFeature</c>).</summary>
    /// <param name="feature">The feature's data.</param>
    /// <param name="value">Its value.</param>
    public virtual void SetFeature(FeatureData feature, object? value)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        var name = feature.Uri;
        var code = feature.Code;
        if (BooleanFeatures.Contains(code))
        {
            var b = RequireBoolean(name, value);
            switch (code)
            {
                case FeatureCode.CompileWithTracing:
                    SetCompileWithTracing(b);
                    return;
                case FeatureCode.AllowExternalFunctions:
                    AllowExternalFunctions = b;
                    return;
                case FeatureCode.AllowSyntaxExtensions:
                    // As the Java: XSLT and XQuery 4.0 come with the extensions. In Saxon-HE,
                    // XQuery 4.0 needs Saxon-PE, so asking for it fails there.
                    DefaultXsltCompilerInfo.XsltVersion = b ? 40 : 30;
                    DefaultStaticQueryContext.SetLanguageVersion(b ? 40 : 31);
                    AllowSyntaxExtensions = b;
                    return;
                case FeatureCode.DisableXslEvaluate:
                    DisableXslEvaluate = b;
                    return;
                case FeatureCode.DtdValidation:
                    if (b)
                    {
                        throw new NotSupportedException("DTD validation is not available in the port");
                    }
                    return;
                case FeatureCode.ExpandAttributeDefaults:
                    ExpandAttributeDefaults = b;
                    return;
                case FeatureCode.MarkDefaultedAttributes:
                    MarkDefaultedAttributes = b;
                    return;
                case FeatureCode.RetainNodeForDiagnostics:
                    RetainNodeForDiagnostics = b;
                    return;
                case FeatureCode.StableCollectionUri:
                    StableCollectionUri = b;
                    return;
                case FeatureCode.TraceOptimizerDecisions:
                    TraceOptimizerDecisions = b;
                    return;
                case FeatureCode.XqueryMultipleModuleImports:
                    XQueryMultipleModuleImports = b;
                    return;
                case FeatureCode.AllowImplausibleExpressions:
                    AllowImplausibleExpressions = b;
                    return;
            }
            if (b)
            {
                _enabledProperties.Add(code);
            }
            else
            {
                _enabledProperties.Remove(code);
            }
            return;
        }
        if (StringFeatures.Contains(code))
        {
            _stringProperties[code] = RequireString(name, value);
            return;
        }
        switch (code)
        {
            case FeatureCode.AllowedProtocols:
                {
                    // "#none" and the empty string allow nothing; so does null.
                    var supplied = value is null ? null : RequireString(name, value);
                    var protocols = supplied is null or "#none" ? "" : supplied;
                    ProtocolRestrictor = new ProtocolRestrictor(protocols);
                    ResourceResolver = ProtocolRestrictor.AsResourceResolver(ResourceResolver);
                    break;
                }
            case FeatureCode.EntityResolverClass:
            case FeatureCode.SchemaUriResolver:
            case FeatureCode.SchemaUriResolverClass:
            case FeatureCode.SerializerFactoryClass:
            case FeatureCode.SourceParserClass:
            case FeatureCode.SourceResolverClass:
            case FeatureCode.StyleParserClass:
            case FeatureCode.OutputUriResolver:
            case FeatureCode.OutputUriResolverClass:
            case FeatureCode.UriResolverClass:
            case FeatureCode.XqueryStaticErrorListenerClass:
            case FeatureCode.XsltStaticErrorListenerClass:
            case FeatureCode.XsltStaticUriResolverClass:
                throw new NotSupportedException("The configuration feature " + name + " is not available in the port");
            case FeatureCode.Xinclude:
                IsXIncludeAware = RequireBoolean(name, value);
                break;
            case FeatureCode.CollationUriResolver:
                CollationUriResolver = value as ICollationUriResolver ?? throw new ArgumentException(
                    "COLLATION_URI_RESOLVER value must be an instance of Saxon.Lib.ICollationUriResolver");
                break;
            case FeatureCode.CollationUriResolverClass:
                CollationUriResolver = InstantiateClassName<ICollationUriResolver>(name, value);
                break;
            case FeatureCode.CollectionFinder:
                CollectionFinder = value as CollectionFinder ?? throw new ArgumentException(
                    "COLLECTION_FINDER value must be a Saxon.Lib.CollectionFinder");
                break;
            case FeatureCode.CollectionFinderClass:
                {
                    var finder = InstantiateClassName<Resource.StandardCollectionFinder>(name, value);
                    CollectionFinder = finder.FindCollection;
                    break;
                }
            case FeatureCode.DefaultCollation:
                DefaultCollationName = value?.ToString() ?? throw new ArgumentNullException(nameof(value));
                break;
            case FeatureCode.DefaultCollection:
                DefaultCollection = value?.ToString();
                break;
            case FeatureCode.DefaultCountry:
                DefaultCountry = value?.ToString() ?? throw new ArgumentNullException(nameof(value));
                break;
            case FeatureCode.DefaultLanguage:
                DefaultLanguage = value?.ToString() ?? throw new ArgumentNullException(nameof(value));
                break;
            case FeatureCode.DefaultRegexEngine:
                DefaultRegexEngine = value?.ToString() ?? throw new ArgumentNullException(nameof(value));
                break;
            case FeatureCode.DtdValidationRecoverable:
                if (RequireBoolean(name, value))
                {
                    throw new NotSupportedException("DTD validation is not available in the port");
                }
                break;
            case FeatureCode.EnvironmentVariableResolver:
                EnvironmentVariableResolver = value as IEnvironmentVariableResolver ?? throw new ArgumentException(
                    "ENVIRONMENT_VARIABLE_RESOLVER value must be an instance of Saxon.Lib.IEnvironmentVariableResolver");
                break;
            case FeatureCode.EnvironmentVariableResolverClass:
                EnvironmentVariableResolver = InstantiateClassName<IEnvironmentVariableResolver>(name, value);
                break;
            case FeatureCode.ErrorListenerClass:
            case FeatureCode.MessageEmitterClass:
            case FeatureCode.RecoveryPolicy:
            case FeatureCode.RecoveryPolicyName:
            case FeatureCode.VersionWarning:
                // Obsolete: ignored, as in the Java.
                break;
            case FeatureCode.LineNumbering:
                LineNumbering = RequireBoolean(name, value);
                break;
            case FeatureCode.ModuleUriResolver:
                ModuleUriResolver = value as IModuleUriResolver ?? throw new ArgumentException(
                    "MODULE_URI_RESOLVER value must be an instance of Saxon.Lib.IModuleUriResolver");
                break;
            case FeatureCode.ModuleUriResolverClass:
                {
                    var resolver = InstantiateClassName<IModuleUriResolver>(name, value);
                    (resolver as StandardModuleUriResolver)?.SetConfiguration(this);
                    ModuleUriResolver = resolver;
                    break;
                }
            case FeatureCode.NamePool:
                NamePool = value as NamePool ?? throw new ArgumentException(
                    "NAME_POOL value must be an instance of Saxon.Om.NamePool");
                break;
            case FeatureCode.OptimizationLevel:
                if (value is int v)
                {
                    OptimizerOptions = v == 0 ? new OptimizerOptions(0) : OptimizerOptions.FullEeOptimization.Intersect(PermittedOptimizerOptions);
                }
                else
                {
                    var s = RequireString(name, value);
                    if (IsAsciiDigits(s, 0))
                    {
                        OptimizerOptions = s == "0" ? new OptimizerOptions(0) : OptimizerOptions.FullEeOptimization.Intersect(PermittedOptimizerOptions);
                    }
                    else
                    {
                        OptimizerOptions = new OptimizerOptions(s).Intersect(PermittedOptimizerOptions);
                    }
                }
                DefaultXsltCompilerInfo.OptimizerOptions = OptimizerOptions;
                break;
            case FeatureCode.RegexBacktrackingLimit:
                RegexBacktrackingLimit = RequireInteger(name, value);
                break;
            case FeatureCode.SchemaValidation:
                SchemaValidationMode = RequireInteger(name, value);
                break;
            case FeatureCode.SchemaValidationMode:
                SchemaValidationMode = Validation.GetCode(RequireString(name, value));
                break;
            case FeatureCode.StandardErrorOutputFile:
                try
                {
                    Logger = new StandardLogger(new StreamWriter(RequireString(name, value), append: true) { AutoFlush = true }, true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new ArgumentException(e.Message, e);
                }
                break;
            case FeatureCode.StripWhitespace:
                {
                    var s = RequireString(name, value);
                    ISpaceStrippingRule rule = s switch
                    {
                        "all" => AllElementsSpaceStrippingRule.Instance,
                        "none" => NoElementsSpaceStrippingRule.Instance,
                        "ignorable" => IgnorableSpaceStrippingRule.Instance,
                        _ => throw new ArgumentException("Unrecognized value STRIP_WHITESPACE = '" + value +
                                                         "': must be 'all', 'none', or 'ignorable'"),
                    };
                    ParseOptions = ParseOptions.WithSpaceStrippingRule(rule);
                    break;
                }
            case FeatureCode.Timing:
                IsTiming = RequireBoolean(name, value);
                break;
            case FeatureCode.TraceListener:
                TraceListener = value as ITraceListener ?? throw new ArgumentException("TRACE_LISTENER is of wrong class");
                break;
            case FeatureCode.TraceListenerClass:
                TraceListenerClass = RequireString(name, value);
                break;
            case FeatureCode.TraceListenerOutputFile:
                TraceListenerOutputFile = RequireString(name, value);
                break;
            case FeatureCode.TreeModel:
                DefaultTreeModel = Om.TreeModel.GetTreeModel(RequireInteger(name, value));
                break;
            case FeatureCode.TreeModelName:
                DefaultTreeModel = RequireString(name, value) switch
                {
                    "tinyTree" => Om.TreeModel.TinyTree,
                    "tinyTreeCondensed" => Om.TreeModel.TinyTreeCondensed,
                    "linkedTree" => Om.TreeModel.LinkedTree,
                    "jdom" or "jdom2" => throw new NotSupportedException("JDOM trees are not available in the port"),
                    _ => throw new ArgumentException("Unrecognized value TREE_MODEL_NAME = '" + value +
                                                     "': must be linkedTree|tinyTree|tinyTreeCondensed"),
                };
                break;
            case FeatureCode.UnparsedTextUriResolver:
                UnparsedTextUriResolver = value as IUnparsedTextUriResolver ?? throw new ArgumentException(
                    "UNPARSED_TEXT_URI_RESOLVER value must be an instance of Saxon.Lib.IUnparsedTextUriResolver");
                break;
            case FeatureCode.UnparsedTextUriResolverClass:
                UnparsedTextUriResolver = InstantiateClassName<IUnparsedTextUriResolver>(name, value);
                break;
            case FeatureCode.UseXsiSchemaLocation:
            case FeatureCode.ValidationComments:
                // Saxon-HE has no schema validation: kept, as the Java keeps it in its parse options.
                RequireBoolean(name, value);
                break;
            case FeatureCode.ValidationWarnings:
                IsValidationWarnings = RequireBoolean(name, value);
                break;
            case FeatureCode.XpathVersionForXsd:
                {
                    var val = RequireInteger(name, value);
                    if (val is not (20 or 30 or 31 or 40))
                    {
                        throw new ArgumentException("XPath version for XSD must be 20, 30, 31, or 40 (for XPath 2.0, 3.0, 3.1, 4.0)");
                    }
                    XPathVersionForXsd = val;
                    break;
                }
            case FeatureCode.XpathVersionForXslt:
                {
                    var val = RequireInteger(name, value);
                    if (val is not (20 or 30 or 305 or 31 or 40))
                    {
                        throw new ArgumentException("XPath version for XSLT must be  must be 20, 30, 31, or 40 (for XPath 2.0, 3.0, 3.1, 4.0), or 305 (XPath 3.0 with XSLT-defined extensions)");
                    }
                    XPathVersionForXslt = val;
                    break;
                }
            case FeatureCode.XqueryAllowUpdate:
                // The Java keeps the setting, and fails when an updating query is compiled; the
                // port's StaticQueryContext has no XQuery Update at all.
                if (RequireBoolean(name, value))
                {
                    throw new NotSupportedException("XQuery Update is not available in Saxon-HE");
                }
                break;
            case FeatureCode.XqueryConstructionMode:
                DefaultStaticQueryContext.ConstructionMode = Validation.GetCode(value?.ToString() ?? "");
                break;
            case FeatureCode.XqueryDefaultElementNamespace:
                DefaultStaticQueryContext.SetDefaultElementNamespace(NamespaceUri.Of(value?.ToString() ?? ""));
                break;
            case FeatureCode.XqueryDefaultFunctionNamespace:
                DefaultStaticQueryContext.DefaultFunctionNamespace = NamespaceUri.Of(value?.ToString() ?? "");
                break;
            case FeatureCode.XqueryEmptyLeast:
                DefaultStaticQueryContext.IsEmptyLeast = RequireBoolean(name, value);
                break;
            case FeatureCode.XqueryInheritNamespaces:
                DefaultStaticQueryContext.IsInheritNamespaces = RequireBoolean(name, value);
                break;
            case FeatureCode.XqueryPreserveBoundarySpace:
                DefaultStaticQueryContext.IsPreserveBoundarySpace = RequireBoolean(name, value);
                break;
            case FeatureCode.XqueryPreserveNamespaces:
                DefaultStaticQueryContext.IsPreserveNamespaces = RequireBoolean(name, value);
                break;
            case FeatureCode.XqueryRequiredContextItemType:
                {
                    var env = new IndependentContext(this);
                    env.SetXPathLanguageLevel(31);
                    try
                    {
                        var type = new XPathParser(env).ParseSequenceType(value?.ToString() ?? "", env);
                        if (type.Cardinality != StaticProperty.ExactlyOne)
                        {
                            throw new ArgumentException("Context item type must have no occurrence indicator");
                        }
                        DefaultStaticQueryContext.SetRequiredContextItemType(type.PrimaryType);
                    }
                    catch (XPathException err)
                    {
                        throw new ArgumentException(err.Message, err);
                    }
                    break;
                }
            case FeatureCode.XquerySchemaAware:
                if (RequireBoolean(name, value))
                {
                    throw new NotSupportedException("Schema-awareness requires Saxon-EE");
                }
                break;
            case FeatureCode.XsltSchemaAware:
                // As in the Java, compiling a stylesheet then fails.
                DefaultXsltCompilerInfo.IsSchemaAware = RequireBoolean(name, value);
                break;
            case FeatureCode.XqueryVersion:
                {
                    int qvn;
                    switch (value?.ToString())
                    {
                        case "3.1":
                            qvn = 31;
                            break;
                        case "4.0":
                            qvn = 40;
                            break;
                        default:
                            MakeErrorReporter().Report(new XmlProcessingIncident(
                                "XQuery version ignored: only \"3.1\" and \"4.0\" are recognized", "SXWN9049").AsWarning());
                            qvn = 40;
                            break;
                    }
                    DefaultStaticQueryContext.SetLanguageVersion(qvn);
                    break;
                }
            case FeatureCode.XmlVersion:
                {
                    var xv = RequireString(name, value);
                    if (xv is not ("1.0" or "1.1"))
                    {
                        throw new ArgumentException("XML_VERSION value must be \"1.0\" or \"1.1\" as a String");
                    }
                    XmlVersion = xv == "1.0" ? Xml10 : Xml11;
                    break;
                }
            case FeatureCode.XsdVersion:
                {
                    var xsdVn = RequireString(name, value);
                    if (xsdVn is not ("1.0" or "1.1"))
                    {
                        throw new ArgumentException("XSD_VERSION value must be \"1.0\" or \"1.1\" as a String");
                    }
                    XsdVersion = xsdVn == "1.0" ? Xsd10 : Xsd11;
                    break;
                }
            case FeatureCode.XsltEnableAssertions:
                DefaultXsltCompilerInfo.IsAssertionsEnabled = RequireBoolean(name, value);
                break;
            case FeatureCode.XsltInitialMode:
                DefaultXsltCompilerInfo.DefaultInitialMode = StructuredQName.FromClarkName(RequireString(name, value));
                break;
            case FeatureCode.XsltInitialTemplate:
                DefaultXsltCompilerInfo.DefaultInitialTemplate = StructuredQName.FromClarkName(RequireString(name, value));
                break;
            case FeatureCode.XsltVersion:
                {
                    int xsltVersion;
                    switch (value?.ToString())
                    {
                        case "3.0":
                            xsltVersion = 30;
                            break;
                        case "4.0":
                            xsltVersion = 40;
                            break;
                        default:
                            MakeErrorReporter().Report(new XmlProcessingIncident(
                                "XSLT version ignored: only \"3.0\" and \"4.0\" are recognized", "SXWN9020").AsWarning());
                            xsltVersion = 30;
                            break;
                    }
                    DefaultXsltCompilerInfo.XsltVersion = xsltVersion;
                    break;
                }
            case FeatureCode.ResourceResolver:
                ResourceResolver = value as IResourceResolver ?? throw new ArgumentException(
                    "RESOURCE_RESOLVER value must be an instance of Saxon.Lib.IResourceResolver");
                break;
            case FeatureCode.ResourceResolverClass:
                ResourceResolver = InstantiateClassName<IResourceResolver>(name, value);
                break;
            default:
                // CONFIGURATION, and the features of Saxon-PE and Saxon-EE.
                throw new ArgumentException("Unknown configuration property " + name);
        }
    }

    /// <summary>The value of a configuration feature by its name (Java
    /// <c>getConfigurationProperty(String)</c>).</summary>
    /// <param name="name">The feature's name.</param>
    /// <exception cref="ArgumentException">The name isn't a feature.</exception>
    public object? GetConfigurationProperty(string name)
    {
        var data = FeatureIndex.GetData(name ?? throw new ArgumentNullException(nameof(name)))
                   ?? throw new ArgumentException("Unknown configuration property " + name);
        return GetFeature(data);
    }

    /// <summary>The value of a configuration feature (Java <c>getConfigurationProperty(Feature)</c>).</summary>
    /// <typeparam name="T">The type of the feature's value.</typeparam>
    /// <param name="feature">The feature.</param>
    public T GetConfigurationProperty<T>(Feature<T> feature) =>
        (T)GetFeature(FeatureIndex.GetData((feature ?? throw new ArgumentNullException(nameof(feature))).Code)!)!;

    /// <summary>Whether a boolean feature is on (Java <c>getBooleanProperty</c>).</summary>
    /// <param name="feature">The feature.</param>
    public bool GetBooleanProperty(Feature<bool> feature) => GetConfigurationProperty(feature);

    /// <summary>Sets a boolean feature by its name (Java <c>setBooleanProperty(String, boolean)</c>).</summary>
    /// <param name="propertyName">The feature's name.</param>
    /// <param name="value">Its value.</param>
    /// <exception cref="ArgumentException">The name isn't a feature, or it isn't a boolean one.</exception>
    public void SetBooleanProperty(string propertyName, bool value) => SetConfigurationProperty(propertyName, value);

    /// <summary>Sets a boolean feature (Java <c>setBooleanProperty(Feature, boolean)</c>).</summary>
    /// <param name="feature">The feature.</param>
    /// <param name="value">Its value.</param>
    public void SetBooleanProperty(Feature<bool> feature, bool value) => SetConfigurationProperty(feature, value);

    /// <summary>
    /// Lets URIs given to <c>doc()</c> and <c>collection()</c> carry query parameters (Java
    /// <c>setParameterizedURIResolver</c>): the same as setting
    /// Feature.RECOGNIZE_URI_QUERY_PARAMETERS to true.
    /// </summary>
    [Obsolete("Set Feature.RecognizeUriQueryParameters to true instead")]
    public void SetParameterizedUriResolver() => SetBooleanProperty(Feature.RecognizeUriQueryParameters, true);

    /// <summary>
    /// The resolver for XQuery module URIs in <c>import module</c>, that of
    /// <see cref="DefaultStaticQueryContext"/>, which each new query compiler copies (Java
    /// <c>getModuleURIResolver</c>, <c>setModuleURIResolver(ModuleURIResolver)</c>,
    /// Feature.MODULE_URI_RESOLVER); null, for <see cref="StandardModuleUriResolver"/>, unless set.
    /// </summary>
    public IModuleUriResolver? ModuleUriResolver
    {
        get => DefaultStaticQueryContext.ModuleUriResolver;
        set => DefaultStaticQueryContext.ModuleUriResolver = value;
    }

    /// <summary>
    /// Sets <see cref="ModuleUriResolver"/> to a new instance of a class, by its
    /// assembly-qualified .NET name (Java <c>setModuleURIResolver(String)</c>, which takes a
    /// Java class name). A <see cref="StandardModuleUriResolver"/> is given this configuration.
    /// </summary>
    /// <param name="className">The class's name.</param>
    /// <exception cref="ArgumentException">The class can't be loaded, or isn't an <see cref="IModuleUriResolver"/>.</exception>
    public void SetModuleUriResolver(string className)
    {
        var resolver = InstantiateClassName<IModuleUriResolver>(FeatureKeys.ModuleUriResolverClass, className);
        (resolver as StandardModuleUriResolver)?.SetConfiguration(this);
        ModuleUriResolver = resolver;
    }

    /// <summary>
    /// A new instance of a resource resolver class, by its assembly-qualified .NET name, as the
    /// command line's <c>-r</c> option names one (Java <c>makeResourceResolver</c>, which takes
    /// a Java class name, and also accepts a JAXP <c>URIResolver</c>). It isn't registered with
    /// this configuration.
    /// </summary>
    /// <param name="className">The class's name.</param>
    /// <exception cref="ArgumentException">The class can't be loaded, or isn't an <see cref="IResourceResolver"/>.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, which loads with the configuration's loader.")]
    public IResourceResolver MakeResourceResolver(string className) =>
        InstantiateClassName<IResourceResolver>(FeatureKeys.ResourceResolverClass, className);

    /// <summary>The value of a feature (Java <c>getFeature</c>).</summary>
    /// <param name="feature">The feature's data.</param>
    protected virtual object? GetFeature(FeatureData feature)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        var code = feature.Code;
        if (BooleanFeatures.Contains(code))
        {
            return code switch
            {
                FeatureCode.AllowExternalFunctions => AllowExternalFunctions,
                FeatureCode.AllowSyntaxExtensions => AllowSyntaxExtensions,
                FeatureCode.DisableXslEvaluate => DisableXslEvaluate,
                FeatureCode.DtdValidation => false,
                // Java bug 104: the Java reads this from its set of enabled features, where it
                // never is, so it says false while attribute defaults are expanded.
                FeatureCode.ExpandAttributeDefaults => ExpandAttributeDefaults,
                FeatureCode.MarkDefaultedAttributes => MarkDefaultedAttributes,
                FeatureCode.RetainNodeForDiagnostics => RetainNodeForDiagnostics,
                FeatureCode.StableCollectionUri => StableCollectionUri,
                FeatureCode.TraceOptimizerDecisions => TraceOptimizerDecisions,
                FeatureCode.XqueryMultipleModuleImports => XQueryMultipleModuleImports,
                FeatureCode.AllowImplausibleExpressions => AllowImplausibleExpressions,
                _ => _enabledProperties.Contains(code),
            };
        }
        if (StringFeatures.Contains(code))
        {
            return _stringProperties.TryGetValue(code, out var value) ? value : feature.DefaultValue;
        }
        var sqc = DefaultStaticQueryContext;
        var info = DefaultXsltCompilerInfo;
        return code switch
        {
            FeatureCode.AllowedProtocols => ProtocolRestrictor.ToString(),
            FeatureCode.CollationUriResolver => CollationUriResolver,
            FeatureCode.CollationUriResolverClass => CollationUriResolver.GetType().FullName,
            FeatureCode.Configuration => this,
            FeatureCode.DefaultCollation => DefaultCollationName,
            FeatureCode.DefaultCollection => DefaultCollection,
            FeatureCode.DefaultCountry => DefaultCountry,
            FeatureCode.DefaultLanguage => DefaultLanguage,
            FeatureCode.DefaultRegexEngine => DefaultRegexEngine,
            FeatureCode.DtdValidationRecoverable => false,
            FeatureCode.ErrorListenerClass or FeatureCode.MessageEmitterClass => null,
            FeatureCode.EntityResolverClass => "",
            FeatureCode.EnvironmentVariableResolver => EnvironmentVariableResolver,
            FeatureCode.EnvironmentVariableResolverClass => EnvironmentVariableResolver.GetType().FullName,
            FeatureCode.LineNumbering => LineNumbering,
            FeatureCode.ModuleUriResolver => sqc.ModuleUriResolver,
            FeatureCode.ModuleUriResolverClass => sqc.ModuleUriResolver?.GetType().FullName,
            FeatureCode.NamePool => NamePool,
            FeatureCode.OptimizationLevel => OptimizerOptions.ToString(),
            FeatureCode.RecoveryPolicy => 0,
            FeatureCode.RecoveryPolicyName => "recoverWithWarnings",
            FeatureCode.RegexBacktrackingLimit => RegexBacktrackingLimit,
            FeatureCode.SchemaValidation => SchemaValidationMode,
            FeatureCode.SchemaValidationMode => Validation.Describe(SchemaValidationMode),
            FeatureCode.StripWhitespace => ParseOptions.SpaceStrippingRule switch
            {
                AllElementsSpaceStrippingRule => "all",
                null or IgnorableSpaceStrippingRule => "ignorable",
                _ => "none",
            },
            FeatureCode.Timing => IsTiming,
            FeatureCode.TraceListener => TraceListener,
            FeatureCode.TraceListenerClass => TraceListenerClass,
            FeatureCode.TraceListenerOutputFile => TraceListenerOutputFile,
            FeatureCode.TreeModel => DefaultTreeModel.SymbolicValue,
            FeatureCode.TreeModelName => DefaultTreeModel.SymbolicValue switch
            {
                Event.Builder.TinyTreeCondensedModel => "tinyTreeCondensed",
                Event.Builder.LinkedTreeModel => "linkedTree",
                _ => "tinyTree",
            },
            FeatureCode.UnparsedTextUriResolver => UnparsedTextUriResolver,
            FeatureCode.UnparsedTextUriResolverClass => UnparsedTextUriResolver.GetType().FullName,
            FeatureCode.UriResolverClass => null,
            // The port has no OutputURIResolver: xsl:result-document uses an IResultDocumentResolver.
            FeatureCode.OutputUriResolver or FeatureCode.OutputUriResolverClass => null,
            FeatureCode.UseXsiSchemaLocation => true,
            FeatureCode.ValidationComments => false,
            FeatureCode.ValidationWarnings => IsValidationWarnings,
            FeatureCode.VersionWarning => false,
            FeatureCode.Xinclude => IsXIncludeAware,
            FeatureCode.XmlVersion => XmlVersion == Xml10 ? "1.0" : "1.1",
            FeatureCode.XqueryAllowUpdate => false,
            FeatureCode.XqueryConstructionMode => sqc.ConstructionMode,
            FeatureCode.XqueryDefaultElementNamespace => sqc.DefaultElementNamespace,
            FeatureCode.XqueryDefaultFunctionNamespace => sqc.DefaultFunctionNamespace,
            FeatureCode.XqueryEmptyLeast => sqc.IsEmptyLeast,
            FeatureCode.XqueryInheritNamespaces => sqc.IsInheritNamespaces,
            FeatureCode.XqueryPreserveBoundarySpace => sqc.IsPreserveBoundarySpace,
            FeatureCode.XqueryPreserveNamespaces => sqc.IsPreserveNamespaces,
            FeatureCode.XqueryRequiredContextItemType => sqc.RequiredContextItemType,
            FeatureCode.XquerySchemaAware => false,
            FeatureCode.XqueryVersion => sqc.LanguageVersion == 40 ? "4.0" : "3.1",
            FeatureCode.XpathVersionForXsd => XPathVersionForXsd,
            FeatureCode.XpathVersionForXslt => XPathVersionForXslt,
            FeatureCode.XsdVersion => XsdVersion == Xsd10 ? "1.0" : "1.1",
            FeatureCode.XsltEnableAssertions => info.IsAssertionsEnabled,
            FeatureCode.XsltInitialMode => info.DefaultInitialMode?.ClarkName,
            FeatureCode.XsltInitialTemplate => info.DefaultInitialTemplate?.ClarkName,
            FeatureCode.XsltSchemaAware => info.IsSchemaAware,
            FeatureCode.XsltVersion => info.XsltVersion == 40 ? "4.0" : "3.0",
            FeatureCode.ResourceResolver => ResourceResolver,
            FeatureCode.ResourceResolverClass => ResourceResolver?.GetType().FullName,
            _ => throw new ArgumentException("Unknown configuration property " + feature.Uri),
        };
    }

    /// <summary>
    /// A boolean feature's value: a boolean, or a string "true", "on", "yes" or "1" (true) or
    /// "false", "off", "no" or "0" (false), with spaces around it allowed (Java <c>requireBoolean</c>).
    /// </summary>
    /// <param name="propertyName">The feature's name, for the message.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentException">It isn't one of those.</exception>
    public static bool RequireBoolean(string propertyName, object? value)
    {
        switch (value)
        {
            case bool b:
                return b;
            case string s:
                switch (s.Trim())
                {
                    case "true" or "on" or "yes" or "1":
                        return true;
                    case "false" or "off" or "no" or "0":
                        return false;
                    default:
                        throw new ArgumentException(propertyName + " must be 'true' or 'false' (or on|off, yes|no, 1|0)");
                }
            default:
                throw new ArgumentException(propertyName + " must be a boolean (or a string representing a boolean)");
        }
    }

    // Whether s holds one or more ASCII digits from start to its end (the Java's s.matches("[0-9]+")).
    private static bool IsAsciiDigits(string s, int start)
    {
        if (start >= s.Length)
        {
            return false;
        }
        for (var i = start; i < s.Length; i++)
        {
            if (s[i] is < '0' or > '9')
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>An integer feature's value: an integer, or a string that is one (Java <c>requireInteger</c>).</summary>
    /// <param name="propertyName">The feature's name, for the message.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentException">It isn't.</exception>
    protected static int RequireInteger(string propertyName, object? value)
    {
        switch (value)
        {
            case int i:
                return i;
            case string s:
                // As Java's Integer.parseInt: an optional sign and ASCII digits.
                if (int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
                    && s.Length > 0 && IsAsciiDigits(s, s[0] is '+' or '-' ? 1 : 0))
                {
                    return n;
                }
                throw new ArgumentException(propertyName + " must be an integer");
            default:
                throw new ArgumentException(propertyName + " must be an integer (or a string representing an integer)");
        }
    }

    /// <summary>A string feature's value (Java <c>requireString</c>).</summary>
    /// <param name="propertyName">The feature's name, for the message.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentException">It isn't a string.</exception>
    protected static string RequireString(string propertyName, object? value) =>
        value as string ?? throw new ArgumentException("The value of " + propertyName + " must be a string");

    /// <summary>
    /// Makes an object of a named class, for a feature whose value is a class name (Java
    /// <c>instantiateClassName</c>): the class is found by .NET's <see cref="System.Type.GetType(string)"/>,
    /// so it is an assembly-qualified name, or a name in this assembly, and needs a public
    /// constructor with no arguments.
    /// </summary>
    /// <typeparam name="T">The type the object must have.</typeparam>
    /// <param name="propertyName">The feature's name, for the message.</param>
    /// <param name="value">The class name.</param>
    /// <exception cref="ArgumentException">The class can't be found or made, or isn't a <typeparamref name="T"/>.</exception>
    protected static T InstantiateClassName<T>(string propertyName, object? value)
    {
        if (value is not string className)
        {
            throw new ArgumentException(propertyName + " must be a String");
        }
        try
        {
            var type = System.Type.GetType(className, throwOnError: true)!;
            var obj = Activator.CreateInstance(type);
            if (obj is T t)
            {
                return t;
            }
            throw new ArgumentException("Error in " + propertyName + ": Class " + className + " is not a " + typeof(T).Name);
        }
        catch (Exception e) when (e is TypeLoadException or FileNotFoundException or MissingMethodException
                                      or System.Reflection.TargetInvocationException or MemberAccessException)
        {
            throw new ArgumentException("Cannot use " + className + " as the value of " + propertyName + ": " + e.Message, e);
        }
    }
}
