// New in the port: SaxonCS's Saxon.Api.Feature, over the engine's Saxon.Lib.Feature.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// A configuration feature, for <see cref="Processor.SetProperty(Feature, object)"/> and
/// <see cref="Processor.GetProperty(Feature)"/>. The fields have the names of Saxon's features;
/// the engine's typed features are in <see cref="Saxon.Lib.Feature"/>.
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

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowedProtocols"/>.</summary>
    public static readonly Feature ALLOWED_PROTOCOLS = new(124, Saxon.Lib.FeatureKeys.AllowedProtocols);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowExternalFunctions"/>.</summary>
    public static readonly Feature ALLOW_EXTERNAL_FUNCTIONS = new(1, Saxon.Lib.FeatureKeys.AllowExternalFunctions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowImplausibleExpressions"/>.</summary>
    public static readonly Feature ALLOW_IMPLAUSIBLE_EXPRESSIONS = new(130, Saxon.Lib.FeatureKeys.AllowImplausibleExpressions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowMultithreading"/>.</summary>
    public static readonly Feature ALLOW_MULTITHREADING = new(2, Saxon.Lib.FeatureKeys.AllowMultithreading);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowOldJavaUriFormat"/>.</summary>
    public static readonly Feature ALLOW_OLD_JAVA_URI_FORMAT = new(3, Saxon.Lib.FeatureKeys.AllowOldJavaUriFormat);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowSyntaxExtensions"/>.</summary>
    public static readonly Feature ALLOW_SYNTAX_EXTENSIONS = new(4, Saxon.Lib.FeatureKeys.AllowSyntaxExtensions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AllowUnresolvedSchemaComponents"/>.</summary>
    public static readonly Feature ALLOW_UNRESOLVED_SCHEMA_COMPONENTS = new(126, Saxon.Lib.FeatureKeys.AllowUnresolvedSchemaComponents);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.AssertionsCanSeeComments"/>.</summary>
    public static readonly Feature ASSERTIONS_CAN_SEE_COMMENTS = new(5, Saxon.Lib.FeatureKeys.AssertionsCanSeeComments);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.CollationUriResolver"/>.</summary>
    public static readonly Feature COLLATION_URI_RESOLVER = new(6, Saxon.Lib.FeatureKeys.CollationUriResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.CollationUriResolverClass"/>.</summary>
    public static readonly Feature COLLATION_URI_RESOLVER_CLASS = new(7, Saxon.Lib.FeatureKeys.CollationUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.CollectionFinder"/>.</summary>
    public static readonly Feature COLLECTION_FINDER = new(8, Saxon.Lib.FeatureKeys.CollectionFinder);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.CollectionFinderClass"/>.</summary>
    public static readonly Feature COLLECTION_FINDER_CLASS = new(9, Saxon.Lib.FeatureKeys.CollectionFinderClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.CompileWithTracing"/>.</summary>
    public static readonly Feature COMPILE_WITH_TRACING = new(12, Saxon.Lib.FeatureKeys.CompileWithTracing);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.Configuration"/>.</summary>
    public static readonly Feature CONFIGURATION = new(13, Saxon.Lib.FeatureKeys.Configuration);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ConfigurationFile"/>.</summary>
    public static readonly Feature CONFIGURATION_FILE = new(14, Saxon.Lib.FeatureKeys.ConfigurationFile);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DebugByteCode"/>.</summary>
    public static readonly Feature DEBUG_BYTE_CODE = new(15, Saxon.Lib.FeatureKeys.DebugByteCode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DebugByteCodeDir"/>.</summary>
    public static readonly Feature DEBUG_BYTE_CODE_DIR = new(16, Saxon.Lib.FeatureKeys.DebugByteCodeDir);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DefaultCollation"/>.</summary>
    public static readonly Feature DEFAULT_COLLATION = new(17, Saxon.Lib.FeatureKeys.DefaultCollation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DefaultCollection"/>.</summary>
    public static readonly Feature DEFAULT_COLLECTION = new(18, Saxon.Lib.FeatureKeys.DefaultCollection);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DefaultCountry"/>.</summary>
    public static readonly Feature DEFAULT_COUNTRY = new(19, Saxon.Lib.FeatureKeys.DefaultCountry);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DefaultLanguage"/>.</summary>
    public static readonly Feature DEFAULT_LANGUAGE = new(20, Saxon.Lib.FeatureKeys.DefaultLanguage);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DefaultRegexEngine"/>.</summary>
    public static readonly Feature DEFAULT_REGEX_ENGINE = new(21, Saxon.Lib.FeatureKeys.DefaultRegexEngine);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DisableXslEvaluate"/>.</summary>
    public static readonly Feature DISABLE_XSL_EVALUATE = new(22, Saxon.Lib.FeatureKeys.DisableXslEvaluate);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DisplayByteCode"/>.</summary>
    public static readonly Feature DISPLAY_BYTE_CODE = new(23, Saxon.Lib.FeatureKeys.DisplayByteCode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DtdValidation"/>.</summary>
    public static readonly Feature DTD_VALIDATION = new(24, Saxon.Lib.FeatureKeys.DtdValidation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.DtdValidationRecoverable"/>.</summary>
    public static readonly Feature DTD_VALIDATION_RECOVERABLE = new(25, Saxon.Lib.FeatureKeys.DtdValidationRecoverable);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.EagerEvaluation"/>.</summary>
    public static readonly Feature EAGER_EVALUATION = new(26, Saxon.Lib.FeatureKeys.EagerEvaluation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.EntityResolverClass"/>.</summary>
    public static readonly Feature ENTITY_RESOLVER_CLASS = new(27, Saxon.Lib.FeatureKeys.EntityResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.EnvironmentVariableResolver"/>.</summary>
    public static readonly Feature ENVIRONMENT_VARIABLE_RESOLVER = new(28, Saxon.Lib.FeatureKeys.EnvironmentVariableResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.EnvironmentVariableResolverClass"/>.</summary>
    public static readonly Feature ENVIRONMENT_VARIABLE_RESOLVER_CLASS = new(29, Saxon.Lib.FeatureKeys.EnvironmentVariableResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ErrorListenerClass"/>.</summary>
    public static readonly Feature ERROR_LISTENER_CLASS = new(30, Saxon.Lib.FeatureKeys.ErrorListenerClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ExpandAttributeDefaults"/>.</summary>
    public static readonly Feature EXPAND_ATTRIBUTE_DEFAULTS = new(31, Saxon.Lib.FeatureKeys.ExpandAttributeDefaults);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ExpathFileDeleteTemporaryFiles"/>.</summary>
    public static readonly Feature EXPATH_FILE_DELETE_TEMPORARY_FILES = new(32, Saxon.Lib.FeatureKeys.ExpathFileDeleteTemporaryFiles);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.GenerateByteCode"/>.</summary>
    public static readonly Feature GENERATE_BYTE_CODE = new(33, Saxon.Lib.FeatureKeys.GenerateByteCode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.IgnoreSaxSourceParser"/>.</summary>
    public static readonly Feature IGNORE_SAX_SOURCE_PARSER = new(34, Saxon.Lib.FeatureKeys.IgnoreSaxSourceParser);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ImplicitSchemaImports"/>.</summary>
    public static readonly Feature IMPLICIT_SCHEMA_IMPORTS = new(35, Saxon.Lib.FeatureKeys.ImplicitSchemaImports);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.LazyConstructionMode"/>.</summary>
    public static readonly Feature LAZY_CONSTRUCTION_MODE = new(36, Saxon.Lib.FeatureKeys.LazyConstructionMode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.LicenseFileLocation"/>.</summary>
    public static readonly Feature LICENSE_FILE_LOCATION = new(37, Saxon.Lib.FeatureKeys.LicenseFileLocation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.LineNumbering"/>.</summary>
    public static readonly Feature LINE_NUMBERING = new(38, Saxon.Lib.FeatureKeys.LineNumbering);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.MarkDefaultedAttributes"/>.</summary>
    public static readonly Feature MARK_DEFAULTED_ATTRIBUTES = new(39, Saxon.Lib.FeatureKeys.MarkDefaultedAttributes);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.MaxCompiledClasses"/>.</summary>
    public static readonly Feature MAX_COMPILED_CLASSES = new(40, Saxon.Lib.FeatureKeys.MaxCompiledClasses);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.MessageEmitterClass"/>.</summary>
    public static readonly Feature MESSAGE_EMITTER_CLASS = new(41, Saxon.Lib.FeatureKeys.MessageEmitterClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ModuleUriResolver"/>.</summary>
    public static readonly Feature MODULE_URI_RESOLVER = new(42, Saxon.Lib.FeatureKeys.ModuleUriResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ModuleUriResolverClass"/>.</summary>
    public static readonly Feature MODULE_URI_RESOLVER_CLASS = new(43, Saxon.Lib.FeatureKeys.ModuleUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.MonitorHotSpotByteCode"/>.</summary>
    public static readonly Feature MONITOR_HOT_SPOT_BYTE_CODE = new(44, Saxon.Lib.FeatureKeys.MonitorHotSpotByteCode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.MultipleSchemaImports"/>.</summary>
    public static readonly Feature MULTIPLE_SCHEMA_IMPORTS = new(45, Saxon.Lib.FeatureKeys.MultipleSchemaImports);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.NamePool"/>.</summary>
    public static readonly Feature NAME_POOL = new(46, Saxon.Lib.FeatureKeys.NamePool);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.OccurrenceLimits"/>.</summary>
    public static readonly Feature OCCURRENCE_LIMITS = new(47, Saxon.Lib.FeatureKeys.OccurrenceLimits);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.OptimizationLevel"/>.</summary>
    public static readonly Feature OPTIMIZATION_LEVEL = new(48, Saxon.Lib.FeatureKeys.OptimizationLevel);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.OutputUriResolver"/>.</summary>
    public static readonly Feature OUTPUT_URI_RESOLVER = new(49, Saxon.Lib.FeatureKeys.OutputUriResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.OutputUriResolverClass"/>.</summary>
    public static readonly Feature OUTPUT_URI_RESOLVER_CLASS = new(50, Saxon.Lib.FeatureKeys.OutputUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.PreEvaluateDocFunction"/>.</summary>
    public static readonly Feature PRE_EVALUATE_DOC_FUNCTION = new(51, Saxon.Lib.FeatureKeys.PreEvaluateDocFunction);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RecognizeUriQueryParameters"/>.</summary>
    public static readonly Feature RECOGNIZE_URI_QUERY_PARAMETERS = new(53, Saxon.Lib.FeatureKeys.RecognizeUriQueryParameters);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RecoveryPolicy"/>.</summary>
    public static readonly Feature RECOVERY_POLICY = new(54, Saxon.Lib.FeatureKeys.RecoveryPolicy);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RecoveryPolicyName"/>.</summary>
    public static readonly Feature RECOVERY_POLICY_NAME = new(55, Saxon.Lib.FeatureKeys.RecoveryPolicyName);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RegexBacktrackingLimit"/>.</summary>
    public static readonly Feature REGEX_BACKTRACKING_LIMIT = new(119, Saxon.Lib.FeatureKeys.RegexBacktrackingLimit);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ResourceResolver"/>.</summary>
    public static readonly Feature RESOURCE_RESOLVER = new(128, Saxon.Lib.FeatureKeys.ResourceResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ResourceResolverClass"/>.</summary>
    public static readonly Feature RESOURCE_RESOLVER_CLASS = new(129, Saxon.Lib.FeatureKeys.ResourceResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ResultDocumentThreads"/>.</summary>
    public static readonly Feature RESULT_DOCUMENT_THREADS = new(56, Saxon.Lib.FeatureKeys.ResultDocumentThreads);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RetainDtdAttributeTypes"/>.</summary>
    public static readonly Feature RETAIN_DTD_ATTRIBUTE_TYPES = new(57, Saxon.Lib.FeatureKeys.RetainDtdAttributeTypes);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.RetainNodeForDiagnostics"/>.</summary>
    public static readonly Feature RETAIN_NODE_FOR_DIAGNOSTICS = new(125, Saxon.Lib.FeatureKeys.RetainNodeForDiagnostics);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SchemaUriResolver"/>.</summary>
    public static readonly Feature SCHEMA_URI_RESOLVER = new(58, Saxon.Lib.FeatureKeys.SchemaUriResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SchemaUriResolverClass"/>.</summary>
    public static readonly Feature SCHEMA_URI_RESOLVER_CLASS = new(59, Saxon.Lib.FeatureKeys.SchemaUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SchemaValidation"/>.</summary>
    public static readonly Feature SCHEMA_VALIDATION = new(60, Saxon.Lib.FeatureKeys.SchemaValidation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SchemaValidationMode"/>.</summary>
    public static readonly Feature SCHEMA_VALIDATION_MODE = new(61, Saxon.Lib.FeatureKeys.SchemaValidationMode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SerializerFactoryClass"/>.</summary>
    public static readonly Feature SERIALIZER_FACTORY_CLASS = new(62, Saxon.Lib.FeatureKeys.SerializerFactoryClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SourceParserClass"/>.</summary>
    public static readonly Feature SOURCE_PARSER_CLASS = new(63, Saxon.Lib.FeatureKeys.SourceParserClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SourceResolverClass"/>.</summary>
    public static readonly Feature SOURCE_RESOLVER_CLASS = new(64, Saxon.Lib.FeatureKeys.SourceResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StableCollectionUri"/>.</summary>
    public static readonly Feature STABLE_COLLECTION_URI = new(65, Saxon.Lib.FeatureKeys.StableCollectionUri);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StableUnparsedText"/>.</summary>
    public static readonly Feature STABLE_UNPARSED_TEXT = new(66, Saxon.Lib.FeatureKeys.StableUnparsedText);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StandardErrorOutputFile"/>.</summary>
    public static readonly Feature STANDARD_ERROR_OUTPUT_FILE = new(67, Saxon.Lib.FeatureKeys.StandardErrorOutputFile);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.Streamability"/>.</summary>
    public static readonly Feature STREAMABILITY = new(68, Saxon.Lib.FeatureKeys.Streamability);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StreamingFallback"/>.</summary>
    public static readonly Feature STREAMING_FALLBACK = new(70, Saxon.Lib.FeatureKeys.StreamingFallback);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StrictStreamability"/>.</summary>
    public static readonly Feature STRICT_STREAMABILITY = new(69, Saxon.Lib.FeatureKeys.StrictStreamability);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StripWhitespace"/>.</summary>
    public static readonly Feature STRIP_WHITESPACE = new(71, Saxon.Lib.FeatureKeys.StripWhitespace);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.StyleParserClass"/>.</summary>
    public static readonly Feature STYLE_PARSER_CLASS = new(72, Saxon.Lib.FeatureKeys.StyleParserClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SuppressEvaluationExpiryWarning"/>.</summary>
    public static readonly Feature SUPPRESS_EVALUATION_EXPIRY_WARNING = new(73, Saxon.Lib.FeatureKeys.SuppressEvaluationExpiryWarning);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SuppressXpathWarnings"/>.</summary>
    public static readonly Feature SUPPRESS_XPATH_WARNINGS = new(74, Saxon.Lib.FeatureKeys.SuppressXpathWarnings);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.SuppressXsltNamespaceCheck"/>.</summary>
    public static readonly Feature SUPPRESS_XSLT_NAMESPACE_CHECK = new(75, Saxon.Lib.FeatureKeys.SuppressXsltNamespaceCheck);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ThresholdForCompilingTypes"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_COMPILING_TYPES = new(76, Saxon.Lib.FeatureKeys.ThresholdForCompilingTypes);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ThresholdForFunctionInlining"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_FUNCTION_INLINING = new(122, Saxon.Lib.FeatureKeys.ThresholdForFunctionInlining);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ThresholdForHotspotByteCode"/>.</summary>
    public static readonly Feature THRESHOLD_FOR_HOTSPOT_BYTE_CODE = new(123, Saxon.Lib.FeatureKeys.ThresholdForHotspotByteCode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.Timing"/>.</summary>
    public static readonly Feature TIMING = new(77, Saxon.Lib.FeatureKeys.Timing);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TraceExternalFunctions"/>.</summary>
    public static readonly Feature TRACE_EXTERNAL_FUNCTIONS = new(78, Saxon.Lib.FeatureKeys.TraceExternalFunctions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TraceListener"/>.</summary>
    public static readonly Feature TRACE_LISTENER = new(79, Saxon.Lib.FeatureKeys.TraceListener);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TraceListenerClass"/>.</summary>
    public static readonly Feature TRACE_LISTENER_CLASS = new(80, Saxon.Lib.FeatureKeys.TraceListenerClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TraceListenerOutputFile"/>.</summary>
    public static readonly Feature TRACE_LISTENER_OUTPUT_FILE = new(81, Saxon.Lib.FeatureKeys.TraceListenerOutputFile);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TraceOptimizerDecisions"/>.</summary>
    public static readonly Feature TRACE_OPTIMIZER_DECISIONS = new(82, Saxon.Lib.FeatureKeys.TraceOptimizerDecisions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TreeModel"/>.</summary>
    public static readonly Feature TREE_MODEL = new(83, Saxon.Lib.FeatureKeys.TreeModel);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.TreeModelName"/>.</summary>
    public static readonly Feature TREE_MODEL_NAME = new(84, Saxon.Lib.FeatureKeys.TreeModelName);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UnparsedTextUriResolver"/>.</summary>
    public static readonly Feature UNPARSED_TEXT_URI_RESOLVER = new(85, Saxon.Lib.FeatureKeys.UnparsedTextUriResolver);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UnparsedTextUriResolverClass"/>.</summary>
    public static readonly Feature UNPARSED_TEXT_URI_RESOLVER_CLASS = new(86, Saxon.Lib.FeatureKeys.UnparsedTextUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UriResolverClass"/>.</summary>
    public static readonly Feature URI_RESOLVER_CLASS = new(87, Saxon.Lib.FeatureKeys.UriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UsePiDisableOutputEscaping"/>.</summary>
    public static readonly Feature USE_PI_DISABLE_OUTPUT_ESCAPING = new(88, Saxon.Lib.FeatureKeys.UsePiDisableOutputEscaping);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UseTypedValueCache"/>.</summary>
    public static readonly Feature USE_TYPED_VALUE_CACHE = new(89, Saxon.Lib.FeatureKeys.UseTypedValueCache);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.UseXsiSchemaLocation"/>.</summary>
    public static readonly Feature USE_XSI_SCHEMA_LOCATION = new(90, Saxon.Lib.FeatureKeys.UseXsiSchemaLocation);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ValidationComments"/>.</summary>
    public static readonly Feature VALIDATION_COMMENTS = new(91, Saxon.Lib.FeatureKeys.ValidationComments);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ValidationWarnings"/>.</summary>
    public static readonly Feature VALIDATION_WARNINGS = new(92, Saxon.Lib.FeatureKeys.ValidationWarnings);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.VersionWarning"/>.</summary>
    public static readonly Feature VERSION_WARNING = new(93, Saxon.Lib.FeatureKeys.VersionWarning);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.Xinclude"/>.</summary>
    public static readonly Feature XINCLUDE = new(94, Saxon.Lib.FeatureKeys.Xinclude);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XmlParserFeature"/>.</summary>
    public static readonly Feature XML_PARSER_FEATURE = new(96, Saxon.Lib.FeatureKeys.XmlParserFeature);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XmlParserProperty"/>.</summary>
    public static readonly Feature XML_PARSER_PROPERTY = new(97, Saxon.Lib.FeatureKeys.XmlParserProperty);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XmlVersion"/>.</summary>
    public static readonly Feature XML_VERSION = new(95, Saxon.Lib.FeatureKeys.XmlVersion);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XpathVersionForXsd"/>.</summary>
    public static readonly Feature XPATH_VERSION_FOR_XSD = new(120, Saxon.Lib.FeatureKeys.XpathVersionForXsd);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XpathVersionForXslt"/>.</summary>
    public static readonly Feature XPATH_VERSION_FOR_XSLT = new(121, Saxon.Lib.FeatureKeys.XpathVersionForXslt);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryAllowUpdate"/>.</summary>
    public static readonly Feature XQUERY_ALLOW_UPDATE = new(98, Saxon.Lib.FeatureKeys.XqueryAllowUpdate);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryConstructionMode"/>.</summary>
    public static readonly Feature XQUERY_CONSTRUCTION_MODE = new(99, Saxon.Lib.FeatureKeys.XqueryConstructionMode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryDefaultElementNamespace"/>.</summary>
    public static readonly Feature XQUERY_DEFAULT_ELEMENT_NAMESPACE = new(100, Saxon.Lib.FeatureKeys.XqueryDefaultElementNamespace);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryDefaultFunctionNamespace"/>.</summary>
    public static readonly Feature XQUERY_DEFAULT_FUNCTION_NAMESPACE = new(101, Saxon.Lib.FeatureKeys.XqueryDefaultFunctionNamespace);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryEmptyLeast"/>.</summary>
    public static readonly Feature XQUERY_EMPTY_LEAST = new(102, Saxon.Lib.FeatureKeys.XqueryEmptyLeast);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryInheritNamespaces"/>.</summary>
    public static readonly Feature XQUERY_INHERIT_NAMESPACES = new(103, Saxon.Lib.FeatureKeys.XqueryInheritNamespaces);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryMultipleModuleImports"/>.</summary>
    public static readonly Feature XQUERY_MULTIPLE_MODULE_IMPORTS = new(104, Saxon.Lib.FeatureKeys.XqueryMultipleModuleImports);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryPreserveBoundarySpace"/>.</summary>
    public static readonly Feature XQUERY_PRESERVE_BOUNDARY_SPACE = new(105, Saxon.Lib.FeatureKeys.XqueryPreserveBoundarySpace);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryPreserveNamespaces"/>.</summary>
    public static readonly Feature XQUERY_PRESERVE_NAMESPACES = new(106, Saxon.Lib.FeatureKeys.XqueryPreserveNamespaces);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryRequiredContextItemType"/>.</summary>
    public static readonly Feature XQUERY_REQUIRED_CONTEXT_ITEM_TYPE = new(107, Saxon.Lib.FeatureKeys.XqueryRequiredContextItemType);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XquerySchemaAware"/>.</summary>
    public static readonly Feature XQUERY_SCHEMA_AWARE = new(108, Saxon.Lib.FeatureKeys.XquerySchemaAware);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryStaticErrorListenerClass"/>.</summary>
    public static readonly Feature XQUERY_STATIC_ERROR_LISTENER_CLASS = new(109, Saxon.Lib.FeatureKeys.XqueryStaticErrorListenerClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XqueryVersion"/>.</summary>
    public static readonly Feature XQUERY_VERSION = new(110, Saxon.Lib.FeatureKeys.XqueryVersion);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsdVersion"/>.</summary>
    public static readonly Feature XSD_VERSION = new(111, Saxon.Lib.FeatureKeys.XsdVersion);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltEnableAssertions"/>.</summary>
    public static readonly Feature XSLT_ENABLE_ASSERTIONS = new(112, Saxon.Lib.FeatureKeys.XsltEnableAssertions);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltInitialMode"/>.</summary>
    public static readonly Feature XSLT_INITIAL_MODE = new(113, Saxon.Lib.FeatureKeys.XsltInitialMode);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltInitialTemplate"/>.</summary>
    public static readonly Feature XSLT_INITIAL_TEMPLATE = new(114, Saxon.Lib.FeatureKeys.XsltInitialTemplate);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltSchemaAware"/>.</summary>
    public static readonly Feature XSLT_SCHEMA_AWARE = new(115, Saxon.Lib.FeatureKeys.XsltSchemaAware);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltStaticErrorListenerClass"/>.</summary>
    public static readonly Feature XSLT_STATIC_ERROR_LISTENER_CLASS = new(116, Saxon.Lib.FeatureKeys.XsltStaticErrorListenerClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltStaticUriResolverClass"/>.</summary>
    public static readonly Feature XSLT_STATIC_URI_RESOLVER_CLASS = new(117, Saxon.Lib.FeatureKeys.XsltStaticUriResolverClass);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.XsltVersion"/>.</summary>
    public static readonly Feature XSLT_VERSION = new(118, Saxon.Lib.FeatureKeys.XsltVersion);

    /// <summary>The feature <see cref="Saxon.Lib.Feature.ZipUriPattern"/>.</summary>
    public static readonly Feature ZIP_URI_PATTERN = new(127, Saxon.Lib.FeatureKeys.ZipUriPattern);
#pragma warning restore CA1707, IDE1006
}
