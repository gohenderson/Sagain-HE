// New in the port: SaxonCS's Saxon.Api.Feature, over the engine's Saxon.Lib.Feature.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// A configuration feature, for <see cref="Processor.SetProperty(Feature, object)"/> and
/// <see cref="Processor.GetProperty(Feature)"/>. The fields have the names of Saxon's features;
/// the engine's typed features are in <see cref="Lib.Feature"/>.
/// </summary>
#pragma warning disable CA1716 // Named as in SaxonCS
public sealed class Feature
#pragma warning restore CA1716
{
    private Feature(int code, string name)
    {
        Code = code;
        Name = name;
    }

    /// <summary>The feature's code.</summary>
    public int Code { get; }

    /// <summary>The feature's name, a URI (see <see cref="FeatureKeys"/>).</summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;

#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The feature <see cref="Lib.Feature.AllowedProtocols"/>.</summary>
    public static readonly Feature ALLOWED_PROTOCOLS = new(124, Lib.FeatureKeys.AllowedProtocols);

    /// <summary>The feature <see cref="Lib.Feature.AllowExternalFunctions"/>.</summary>
    public static readonly Feature ALLOW_EXTERNAL_FUNCTIONS = new(1, Lib.FeatureKeys.AllowExternalFunctions);

    /// <summary>The feature <see cref="Lib.Feature.AllowImplausibleExpressions"/>.</summary>
    public static readonly Feature ALLOW_IMPLAUSIBLE_EXPRESSIONS = new(130, Lib.FeatureKeys.AllowImplausibleExpressions);

    /// <summary>The feature <see cref="Lib.Feature.AllowMultithreading"/>.</summary>
    public static readonly Feature ALLOW_MULTITHREADING = new(2, Lib.FeatureKeys.AllowMultithreading);

    /// <summary>The feature <see cref="Lib.Feature.AllowOldJavaUriFormat"/>.</summary>
    public static readonly Feature ALLOW_OLD_JAVA_URI_FORMAT = new(3, Lib.FeatureKeys.AllowOldJavaUriFormat);

    /// <summary>The feature <see cref="Lib.Feature.AllowSyntaxExtensions"/>.</summary>
    public static readonly Feature ALLOW_SYNTAX_EXTENSIONS = new(4, Lib.FeatureKeys.AllowSyntaxExtensions);

    /// <summary>The feature <see cref="Lib.Feature.AllowUnresolvedSchemaComponents"/>.</summary>
    public static readonly Feature ALLOW_UNRESOLVED_SCHEMA_COMPONENTS = new(126, Lib.FeatureKeys.AllowUnresolvedSchemaComponents);

    /// <summary>The feature <see cref="Lib.Feature.AssertionsCanSeeComments"/>.</summary>
    public static readonly Feature ASSERTIONS_CAN_SEE_COMMENTS = new(5, Lib.FeatureKeys.AssertionsCanSeeComments);

    /// <summary>The feature <see cref="Lib.Feature.CollationUriResolver"/>.</summary>
    public static readonly Feature COLLATION_URI_RESOLVER = new(6, Lib.FeatureKeys.CollationUriResolver);

    /// <summary>The feature <see cref="Lib.Feature.CollationUriResolverClass"/>.</summary>
    public static readonly Feature COLLATION_URI_RESOLVER_CLASS = new(7, Lib.FeatureKeys.CollationUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.CollectionFinder"/>.</summary>
    public static readonly Feature COLLECTION_FINDER = new(8, Lib.FeatureKeys.CollectionFinder);

    /// <summary>The feature <see cref="Lib.Feature.CollectionFinderClass"/>.</summary>
    public static readonly Feature COLLECTION_FINDER_CLASS = new(9, Lib.FeatureKeys.CollectionFinderClass);

    /// <summary>The feature <see cref="Lib.Feature.CompileWithTracing"/>.</summary>
    public static readonly Feature COMPILE_WITH_TRACING = new(12, Lib.FeatureKeys.CompileWithTracing);

    /// <summary>The feature <see cref="Lib.Feature.Configuration"/>.</summary>
    public static readonly Feature CONFIGURATION = new(13, Lib.FeatureKeys.Configuration);

    /// <summary>The feature <see cref="Lib.Feature.ConfigurationFile"/>.</summary>
    public static readonly Feature CONFIGURATION_FILE = new(14, Lib.FeatureKeys.ConfigurationFile);

    /// <summary>The feature <see cref="Lib.Feature.DebugByteCode"/>.</summary>
    public static readonly Feature DEBUG_BYTE_CODE = new(15, Lib.FeatureKeys.DebugByteCode);

    /// <summary>The feature <see cref="Lib.Feature.DebugByteCodeDir"/>.</summary>
    public static readonly Feature DEBUG_BYTE_CODE_DIR = new(16, Lib.FeatureKeys.DebugByteCodeDir);

    /// <summary>The feature <see cref="Lib.Feature.DefaultCollation"/>.</summary>
    public static readonly Feature DEFAULT_COLLATION = new(17, Lib.FeatureKeys.DefaultCollation);

    /// <summary>The feature <see cref="Lib.Feature.DefaultCollection"/>.</summary>
    public static readonly Feature DEFAULT_COLLECTION = new(18, Lib.FeatureKeys.DefaultCollection);

    /// <summary>The feature <see cref="Lib.Feature.DefaultCountry"/>.</summary>
    public static readonly Feature DEFAULT_COUNTRY = new(19, Lib.FeatureKeys.DefaultCountry);

    /// <summary>The feature <see cref="Lib.Feature.DefaultLanguage"/>.</summary>
    public static readonly Feature DEFAULT_LANGUAGE = new(20, Lib.FeatureKeys.DefaultLanguage);

    /// <summary>The feature <see cref="Lib.Feature.DefaultRegexEngine"/>.</summary>
    public static readonly Feature DEFAULT_REGEX_ENGINE = new(21, Lib.FeatureKeys.DefaultRegexEngine);

    /// <summary>The feature <see cref="Lib.Feature.DisableXslEvaluate"/>.</summary>
    public static readonly Feature DISABLE_XSL_EVALUATE = new(22, Lib.FeatureKeys.DisableXslEvaluate);

    /// <summary>The feature <see cref="Lib.Feature.DisplayByteCode"/>.</summary>
    public static readonly Feature DISPLAY_BYTE_CODE = new(23, Lib.FeatureKeys.DisplayByteCode);

    /// <summary>The feature <see cref="Lib.Feature.DtdValidation"/>.</summary>
    public static readonly Feature DTD_VALIDATION = new(24, Lib.FeatureKeys.DtdValidation);

    /// <summary>The feature <see cref="Lib.Feature.DtdValidationRecoverable"/>.</summary>
    public static readonly Feature DTD_VALIDATION_RECOVERABLE = new(25, Lib.FeatureKeys.DtdValidationRecoverable);

    /// <summary>The feature <see cref="Lib.Feature.EagerEvaluation"/>.</summary>
    public static readonly Feature EAGER_EVALUATION = new(26, Lib.FeatureKeys.EagerEvaluation);

    /// <summary>The feature <see cref="Lib.Feature.EntityResolverClass"/>.</summary>
    public static readonly Feature ENTITY_RESOLVER_CLASS = new(27, Lib.FeatureKeys.EntityResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.EnvironmentVariableResolver"/>.</summary>
    public static readonly Feature ENVIRONMENT_VARIABLE_RESOLVER = new(28, Lib.FeatureKeys.EnvironmentVariableResolver);

    /// <summary>The feature <see cref="Lib.Feature.EnvironmentVariableResolverClass"/>.</summary>
    public static readonly Feature ENVIRONMENT_VARIABLE_RESOLVER_CLASS = new(29, Lib.FeatureKeys.EnvironmentVariableResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.ErrorListenerClass"/>.</summary>
    public static readonly Feature ERROR_LISTENER_CLASS = new(30, Lib.FeatureKeys.ErrorListenerClass);

    /// <summary>The feature <see cref="Lib.Feature.ExpandAttributeDefaults"/>.</summary>
    public static readonly Feature EXPAND_ATTRIBUTE_DEFAULTS = new(31, Lib.FeatureKeys.ExpandAttributeDefaults);

    /// <summary>The feature <see cref="Lib.Feature.ExpathFileDeleteTemporaryFiles"/>.</summary>
    public static readonly Feature EXPATH_FILE_DELETE_TEMPORARY_FILES = new(32, Lib.FeatureKeys.ExpathFileDeleteTemporaryFiles);

    /// <summary>The feature <see cref="Lib.Feature.GenerateByteCode"/>.</summary>
    public static readonly Feature GENERATE_BYTE_CODE = new(33, Lib.FeatureKeys.GenerateByteCode);

    /// <summary>The feature <see cref="Lib.Feature.IgnoreSaxSourceParser"/>.</summary>
    public static readonly Feature IGNORE_SAX_SOURCE_PARSER = new(34, Lib.FeatureKeys.IgnoreSaxSourceParser);

    /// <summary>The feature <see cref="Lib.Feature.ImplicitSchemaImports"/>.</summary>
    public static readonly Feature IMPLICIT_SCHEMA_IMPORTS = new(35, Lib.FeatureKeys.ImplicitSchemaImports);

    /// <summary>The feature <see cref="Lib.Feature.LazyConstructionMode"/>.</summary>
    public static readonly Feature LAZY_CONSTRUCTION_MODE = new(36, Lib.FeatureKeys.LazyConstructionMode);

    /// <summary>The feature <see cref="Lib.Feature.LicenseFileLocation"/>.</summary>
    public static readonly Feature LICENSE_FILE_LOCATION = new(37, Lib.FeatureKeys.LicenseFileLocation);

    /// <summary>The feature <see cref="Lib.Feature.LineNumbering"/>.</summary>
    public static readonly Feature LINE_NUMBERING = new(38, Lib.FeatureKeys.LineNumbering);

    /// <summary>The feature <see cref="Lib.Feature.MarkDefaultedAttributes"/>.</summary>
    public static readonly Feature MARK_DEFAULTED_ATTRIBUTES = new(39, Lib.FeatureKeys.MarkDefaultedAttributes);

    /// <summary>The feature <see cref="Lib.Feature.MaxCompiledClasses"/>.</summary>
    public static readonly Feature MAX_COMPILED_CLASSES = new(40, Lib.FeatureKeys.MaxCompiledClasses);

    /// <summary>The feature <see cref="Lib.Feature.MessageEmitterClass"/>.</summary>
    public static readonly Feature MESSAGE_EMITTER_CLASS = new(41, Lib.FeatureKeys.MessageEmitterClass);

    /// <summary>The feature <see cref="Lib.Feature.ModuleUriResolver"/>.</summary>
    public static readonly Feature MODULE_URI_RESOLVER = new(42, Lib.FeatureKeys.ModuleUriResolver);

    /// <summary>The feature <see cref="Lib.Feature.ModuleUriResolverClass"/>.</summary>
    public static readonly Feature MODULE_URI_RESOLVER_CLASS = new(43, Lib.FeatureKeys.ModuleUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.MonitorHotSpotByteCode"/>.</summary>
    public static readonly Feature MONITOR_HOT_SPOT_BYTE_CODE = new(44, Lib.FeatureKeys.MonitorHotSpotByteCode);

    /// <summary>The feature <see cref="Lib.Feature.MultipleSchemaImports"/>.</summary>
    public static readonly Feature MULTIPLE_SCHEMA_IMPORTS = new(45, Lib.FeatureKeys.MultipleSchemaImports);

    /// <summary>The feature <see cref="Lib.Feature.NamePool"/>.</summary>
    public static readonly Feature NAME_POOL = new(46, Lib.FeatureKeys.NamePool);

    /// <summary>The feature <see cref="Lib.Feature.OccurrenceLimits"/>.</summary>
    public static readonly Feature OCCURRENCE_LIMITS = new(47, Lib.FeatureKeys.OccurrenceLimits);

    /// <summary>The feature <see cref="Lib.Feature.OptimizationLevel"/>.</summary>
    public static readonly Feature OPTIMIZATION_LEVEL = new(48, Lib.FeatureKeys.OptimizationLevel);

    /// <summary>The feature <see cref="Lib.Feature.OutputUriResolver"/>.</summary>
    public static readonly Feature OUTPUT_URI_RESOLVER = new(49, Lib.FeatureKeys.OutputUriResolver);

    /// <summary>The feature <see cref="Lib.Feature.OutputUriResolverClass"/>.</summary>
    public static readonly Feature OUTPUT_URI_RESOLVER_CLASS = new(50, Lib.FeatureKeys.OutputUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.PreEvaluateDocFunction"/>.</summary>
    public static readonly Feature PRE_EVALUATE_DOC_FUNCTION = new(51, Lib.FeatureKeys.PreEvaluateDocFunction);

    /// <summary>The feature <see cref="Lib.Feature.RecognizeUriQueryParameters"/>.</summary>
    public static readonly Feature RECOGNIZE_URI_QUERY_PARAMETERS = new(53, Lib.FeatureKeys.RecognizeUriQueryParameters);

    /// <summary>The feature <see cref="Lib.Feature.RecoveryPolicy"/>.</summary>
    public static readonly Feature RECOVERY_POLICY = new(54, Lib.FeatureKeys.RecoveryPolicy);

    /// <summary>The feature <see cref="Lib.Feature.RecoveryPolicyName"/>.</summary>
    public static readonly Feature RECOVERY_POLICY_NAME = new(55, Lib.FeatureKeys.RecoveryPolicyName);

    /// <summary>The feature <see cref="Lib.Feature.RegexBacktrackingLimit"/>.</summary>
    public static readonly Feature REGEX_BACKTRACKING_LIMIT = new(119, Lib.FeatureKeys.RegexBacktrackingLimit);

    /// <summary>The feature <see cref="Lib.Feature.ResourceResolver"/>.</summary>
    public static readonly Feature RESOURCE_RESOLVER = new(128, Lib.FeatureKeys.ResourceResolver);

    /// <summary>The feature <see cref="Lib.Feature.ResourceResolverClass"/>.</summary>
    public static readonly Feature RESOURCE_RESOLVER_CLASS = new(129, Lib.FeatureKeys.ResourceResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.ResultDocumentThreads"/>.</summary>
    public static readonly Feature RESULT_DOCUMENT_THREADS = new(56, Lib.FeatureKeys.ResultDocumentThreads);

    /// <summary>The feature <see cref="Lib.Feature.RetainDtdAttributeTypes"/>.</summary>
    public static readonly Feature RETAIN_DTD_ATTRIBUTE_TYPES = new(57, Lib.FeatureKeys.RetainDtdAttributeTypes);

    /// <summary>The feature <see cref="Lib.Feature.RetainNodeForDiagnostics"/>.</summary>
    public static readonly Feature RETAIN_NODE_FOR_DIAGNOSTICS = new(125, Lib.FeatureKeys.RetainNodeForDiagnostics);

    /// <summary>The feature <see cref="Lib.Feature.SchemaUriResolver"/>.</summary>
    public static readonly Feature SCHEMA_URI_RESOLVER = new(58, Lib.FeatureKeys.SchemaUriResolver);

    /// <summary>The feature <see cref="Lib.Feature.SchemaUriResolverClass"/>.</summary>
    public static readonly Feature SCHEMA_URI_RESOLVER_CLASS = new(59, Lib.FeatureKeys.SchemaUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.SchemaValidation"/>.</summary>
    public static readonly Feature SCHEMA_VALIDATION = new(60, Lib.FeatureKeys.SchemaValidation);

    /// <summary>The feature <see cref="Lib.Feature.SchemaValidationMode"/>.</summary>
    public static readonly Feature SCHEMA_VALIDATION_MODE = new(61, Lib.FeatureKeys.SchemaValidationMode);

    /// <summary>The feature <see cref="Lib.Feature.SerializerFactoryClass"/>.</summary>
    public static readonly Feature SERIALIZER_FACTORY_CLASS = new(62, Lib.FeatureKeys.SerializerFactoryClass);

    /// <summary>The feature <see cref="Lib.Feature.SourceParserClass"/>.</summary>
    public static readonly Feature SOURCE_PARSER_CLASS = new(63, Lib.FeatureKeys.SourceParserClass);

    /// <summary>The feature <see cref="Lib.Feature.SourceResolverClass"/>.</summary>
    public static readonly Feature SOURCE_RESOLVER_CLASS = new(64, Lib.FeatureKeys.SourceResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.StableCollectionUri"/>.</summary>
    public static readonly Feature STABLE_COLLECTION_URI = new(65, Lib.FeatureKeys.StableCollectionUri);

    /// <summary>The feature <see cref="Lib.Feature.StableUnparsedText"/>.</summary>
    public static readonly Feature STABLE_UNPARSED_TEXT = new(66, Lib.FeatureKeys.StableUnparsedText);

    /// <summary>The feature <see cref="Lib.Feature.StandardErrorOutputFile"/>.</summary>
    public static readonly Feature STANDARD_ERROR_OUTPUT_FILE = new(67, Lib.FeatureKeys.StandardErrorOutputFile);

    /// <summary>The feature <see cref="Lib.Feature.Streamability"/>.</summary>
    public static readonly Feature STREAMABILITY = new(68, Lib.FeatureKeys.Streamability);

    /// <summary>The feature <see cref="Lib.Feature.StreamingFallback"/>.</summary>
    public static readonly Feature STREAMING_FALLBACK = new(70, Lib.FeatureKeys.StreamingFallback);

    /// <summary>The feature <see cref="Lib.Feature.StrictStreamability"/>.</summary>
    public static readonly Feature STRICT_STREAMABILITY = new(69, Lib.FeatureKeys.StrictStreamability);

    /// <summary>The feature <see cref="Lib.Feature.StripWhitespace"/>.</summary>
    public static readonly Feature STRIP_WHITESPACE = new(71, Lib.FeatureKeys.StripWhitespace);

    /// <summary>The feature <see cref="Lib.Feature.StyleParserClass"/>.</summary>
    public static readonly Feature STYLE_PARSER_CLASS = new(72, Lib.FeatureKeys.StyleParserClass);

    /// <summary>The feature <see cref="Lib.Feature.SuppressEvaluationExpiryWarning"/>.</summary>
    public static readonly Feature SUPPRESS_EVALUATION_EXPIRY_WARNING = new(73, Lib.FeatureKeys.SuppressEvaluationExpiryWarning);

    /// <summary>The feature <see cref="Lib.Feature.SuppressXpathWarnings"/>.</summary>
    public static readonly Feature SUPPRESS_XPATH_WARNINGS = new(74, Lib.FeatureKeys.SuppressXpathWarnings);

    /// <summary>The feature <see cref="Lib.Feature.SuppressXsltNamespaceCheck"/>.</summary>
    public static readonly Feature SUPPRESS_XSLT_NAMESPACE_CHECK = new(75, Lib.FeatureKeys.SuppressXsltNamespaceCheck);

    /// <summary>The feature <see cref="Lib.Feature.ThresholdForCompilingTypes"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_COMPILING_TYPES = new(76, Lib.FeatureKeys.ThresholdForCompilingTypes);

    /// <summary>The feature <see cref="Lib.Feature.ThresholdForFunctionInlining"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_FUNCTION_INLINING = new(122, Lib.FeatureKeys.ThresholdForFunctionInlining);

    /// <summary>The feature <see cref="Lib.Feature.ThresholdForHotspotByteCode"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_HOTSPOT_BYTE_CODE = new(123, Lib.FeatureKeys.ThresholdForHotspotByteCode);

    /// <summary>The feature <see cref="Lib.Feature.Timing"/>.</summary>
    public static readonly Feature TIMING = new(77, Lib.FeatureKeys.Timing);

    /// <summary>The feature <see cref="Lib.Feature.TraceExternalFunctions"/>.</summary>
    public static readonly Feature TRACE_EXTERNAL_FUNCTIONS = new(78, Lib.FeatureKeys.TraceExternalFunctions);

    /// <summary>The feature <see cref="Lib.Feature.TraceListener"/>.</summary>
    public static readonly Feature TRACE_LISTENER = new(79, Lib.FeatureKeys.TraceListener);

    /// <summary>The feature <see cref="Lib.Feature.TraceListenerClass"/>.</summary>
    public static readonly Feature TRACE_LISTENER_CLASS = new(80, Lib.FeatureKeys.TraceListenerClass);

    /// <summary>The feature <see cref="Lib.Feature.TraceListenerOutputFile"/>.</summary>
    public static readonly Feature TRACE_LISTENER_OUTPUT_FILE = new(81, Lib.FeatureKeys.TraceListenerOutputFile);

    /// <summary>The feature <see cref="Lib.Feature.TraceOptimizerDecisions"/>.</summary>
    public static readonly Feature TRACE_OPTIMIZER_DECISIONS = new(82, Lib.FeatureKeys.TraceOptimizerDecisions);

    /// <summary>The feature <see cref="Lib.Feature.TreeModel"/>.</summary>
    public static readonly Feature TREE_MODEL = new(83, Lib.FeatureKeys.TreeModel);

    /// <summary>The feature <see cref="Lib.Feature.TreeModelName"/>.</summary>
    public static readonly Feature TREE_MODEL_NAME = new(84, Lib.FeatureKeys.TreeModelName);

    /// <summary>The feature <see cref="Lib.Feature.UnparsedTextUriResolver"/>.</summary>
    public static readonly Feature UNPARSED_TEXT_URI_RESOLVER = new(85, Lib.FeatureKeys.UnparsedTextUriResolver);

    /// <summary>The feature <see cref="Lib.Feature.UnparsedTextUriResolverClass"/>.</summary>
    public static readonly Feature UNPARSED_TEXT_URI_RESOLVER_CLASS = new(86, Lib.FeatureKeys.UnparsedTextUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.UriResolverClass"/>.</summary>
    public static readonly Feature URI_RESOLVER_CLASS = new(87, Lib.FeatureKeys.UriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.UsePiDisableOutputEscaping"/>.</summary>
    public static readonly Feature USE_PI_DISABLE_OUTPUT_ESCAPING = new(88, Lib.FeatureKeys.UsePiDisableOutputEscaping);

    /// <summary>The feature <see cref="Lib.Feature.UseTypedValueCache"/>.</summary>
    public static readonly Feature USE_TYPED_VALUE_CACHE = new(89, Lib.FeatureKeys.UseTypedValueCache);

    /// <summary>The feature <see cref="Lib.Feature.UseXsiSchemaLocation"/>.</summary>
    public static readonly Feature USE_XSI_SCHEMA_LOCATION = new(90, Lib.FeatureKeys.UseXsiSchemaLocation);

    /// <summary>The feature <see cref="Lib.Feature.ValidationComments"/>.</summary>
    public static readonly Feature VALIDATION_COMMENTS = new(91, Lib.FeatureKeys.ValidationComments);

    /// <summary>The feature <see cref="Lib.Feature.ValidationWarnings"/>.</summary>
    public static readonly Feature VALIDATION_WARNINGS = new(92, Lib.FeatureKeys.ValidationWarnings);

    /// <summary>The feature <see cref="Lib.Feature.VersionWarning"/>.</summary>
    public static readonly Feature VERSION_WARNING = new(93, Lib.FeatureKeys.VersionWarning);

    /// <summary>The feature <see cref="Lib.Feature.Xinclude"/>.</summary>
    public static readonly Feature XINCLUDE = new(94, Lib.FeatureKeys.Xinclude);

    /// <summary>The feature <see cref="Lib.Feature.XmlParserFeature"/>.</summary>
    public static readonly Feature XML_PARSER_FEATURE = new(96, Lib.FeatureKeys.XmlParserFeature);

    /// <summary>The feature <see cref="Lib.Feature.XmlParserProperty"/>.</summary>
    public static readonly Feature XML_PARSER_PROPERTY = new(97, Lib.FeatureKeys.XmlParserProperty);

    /// <summary>The feature <see cref="Lib.Feature.XmlVersion"/>.</summary>
    public static readonly Feature XML_VERSION = new(95, Lib.FeatureKeys.XmlVersion);

    /// <summary>The feature <see cref="Lib.Feature.XpathVersionForXsd"/>.</summary>
    public static readonly Feature XPATH_VERSION_FOR_XSD = new(120, Lib.FeatureKeys.XpathVersionForXsd);

    /// <summary>The feature <see cref="Lib.Feature.XpathVersionForXslt"/>.</summary>
    public static readonly Feature XPATH_VERSION_FOR_XSLT = new(121, Lib.FeatureKeys.XpathVersionForXslt);

    /// <summary>The feature <see cref="Lib.Feature.XqueryAllowUpdate"/>.</summary>
    public static readonly Feature XQUERY_ALLOW_UPDATE = new(98, Lib.FeatureKeys.XqueryAllowUpdate);

    /// <summary>The feature <see cref="Lib.Feature.XqueryConstructionMode"/>.</summary>
    public static readonly Feature XQUERY_CONSTRUCTION_MODE = new(99, Lib.FeatureKeys.XqueryConstructionMode);

    /// <summary>The feature <see cref="Lib.Feature.XqueryDefaultElementNamespace"/>.</summary>
    public static readonly Feature XQUERY_DEFAULT_ELEMENT_NAMESPACE = new(100, Lib.FeatureKeys.XqueryDefaultElementNamespace);

    /// <summary>The feature <see cref="Lib.Feature.XqueryDefaultFunctionNamespace"/>.</summary>
    public static readonly Feature XQUERY_DEFAULT_FUNCTION_NAMESPACE = new(101, Lib.FeatureKeys.XqueryDefaultFunctionNamespace);

    /// <summary>The feature <see cref="Lib.Feature.XqueryEmptyLeast"/>.</summary>
    public static readonly Feature XQUERY_EMPTY_LEAST = new(102, Lib.FeatureKeys.XqueryEmptyLeast);

    /// <summary>The feature <see cref="Lib.Feature.XqueryInheritNamespaces"/>.</summary>
    public static readonly Feature XQUERY_INHERIT_NAMESPACES = new(103, Lib.FeatureKeys.XqueryInheritNamespaces);

    /// <summary>The feature <see cref="Lib.Feature.XqueryMultipleModuleImports"/>.</summary>
    public static readonly Feature XQUERY_MULTIPLE_MODULE_IMPORTS = new(104, Lib.FeatureKeys.XqueryMultipleModuleImports);

    /// <summary>The feature <see cref="Lib.Feature.XqueryPreserveBoundarySpace"/>.</summary>
    public static readonly Feature XQUERY_PRESERVE_BOUNDARY_SPACE = new(105, Lib.FeatureKeys.XqueryPreserveBoundarySpace);

    /// <summary>The feature <see cref="Lib.Feature.XqueryPreserveNamespaces"/>.</summary>
    public static readonly Feature XQUERY_PRESERVE_NAMESPACES = new(106, Lib.FeatureKeys.XqueryPreserveNamespaces);

    /// <summary>The feature <see cref="Lib.Feature.XqueryRequiredContextItemType"/>.</summary>
    public static readonly Feature XQUERY_REQUIRED_CONTEXT_ITEM_TYPE = new(107, Lib.FeatureKeys.XqueryRequiredContextItemType);

    /// <summary>The feature <see cref="Lib.Feature.XquerySchemaAware"/>.</summary>
    public static readonly Feature XQUERY_SCHEMA_AWARE = new(108, Lib.FeatureKeys.XquerySchemaAware);

    /// <summary>The feature <see cref="Lib.Feature.XqueryStaticErrorListenerClass"/>.</summary>
    public static readonly Feature XQUERY_STATIC_ERROR_LISTENER_CLASS = new(109, Lib.FeatureKeys.XqueryStaticErrorListenerClass);

    /// <summary>The feature <see cref="Lib.Feature.XqueryVersion"/>.</summary>
    public static readonly Feature XQUERY_VERSION = new(110, Lib.FeatureKeys.XqueryVersion);

    /// <summary>The feature <see cref="Lib.Feature.XsdVersion"/>.</summary>
    public static readonly Feature XSD_VERSION = new(111, Lib.FeatureKeys.XsdVersion);

    /// <summary>The feature <see cref="Lib.Feature.XsltEnableAssertions"/>.</summary>
    public static readonly Feature XSLT_ENABLE_ASSERTIONS = new(112, Lib.FeatureKeys.XsltEnableAssertions);

    /// <summary>The feature <see cref="Lib.Feature.XsltInitialMode"/>.</summary>
    public static readonly Feature XSLT_INITIAL_MODE = new(113, Lib.FeatureKeys.XsltInitialMode);

    /// <summary>The feature <see cref="Lib.Feature.XsltInitialTemplate"/>.</summary>
    public static readonly Feature XSLT_INITIAL_TEMPLATE = new(114, Lib.FeatureKeys.XsltInitialTemplate);

    /// <summary>The feature <see cref="Lib.Feature.XsltSchemaAware"/>.</summary>
    public static readonly Feature XSLT_SCHEMA_AWARE = new(115, Lib.FeatureKeys.XsltSchemaAware);

    /// <summary>The feature <see cref="Lib.Feature.XsltStaticErrorListenerClass"/>.</summary>
    public static readonly Feature XSLT_STATIC_ERROR_LISTENER_CLASS = new(116, Lib.FeatureKeys.XsltStaticErrorListenerClass);

    /// <summary>The feature <see cref="Lib.Feature.XsltStaticUriResolverClass"/>.</summary>
    public static readonly Feature XSLT_STATIC_URI_RESOLVER_CLASS = new(117, Lib.FeatureKeys.XsltStaticUriResolverClass);

    /// <summary>The feature <see cref="Lib.Feature.XsltVersion"/>.</summary>
    public static readonly Feature XSLT_VERSION = new(118, Lib.FeatureKeys.XsltVersion);

    /// <summary>The feature <see cref="Lib.Feature.ZipUriPattern"/>.</summary>
    public static readonly Feature ZIP_URI_PATTERN = new(127, Lib.FeatureKeys.ZipUriPattern);
#pragma warning restore CA1707, IDE1006
}
