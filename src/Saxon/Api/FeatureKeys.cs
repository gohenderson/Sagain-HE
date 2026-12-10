// New in the port: SaxonCS's Saxon.Api.FeatureKeys, the names of Saxon.Lib.FeatureKeys.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// The names (URIs) of the configuration features, for <see cref="Processor.SetProperty(string, string)"/>
/// and <see cref="Processor.GetProperty(string)"/>, with the names of Saxon's features.
/// </summary>
public static class FeatureKeys
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The name of <see cref="Feature.ALLOWED_PROTOCOLS"/>.</summary>
    public const string ALLOWED_PROTOCOLS = Lib.FeatureKeys.AllowedProtocols;

    /// <summary>The name of <see cref="Feature.ALLOW_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string ALLOW_EXTERNAL_FUNCTIONS = Lib.FeatureKeys.AllowExternalFunctions;

    /// <summary>The name of <see cref="Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS"/>.</summary>
    public const string ALLOW_IMPLAUSIBLE_EXPRESSIONS = Lib.FeatureKeys.AllowImplausibleExpressions;

    /// <summary>The name of <see cref="Feature.ALLOW_MULTITHREADING"/>.</summary>
    public const string ALLOW_MULTITHREADING = Lib.FeatureKeys.AllowMultithreading;

    /// <summary>The name of <see cref="Feature.ALLOW_OLD_JAVA_URI_FORMAT"/>.</summary>
    public const string ALLOW_OLD_JAVA_URI_FORMAT = Lib.FeatureKeys.AllowOldJavaUriFormat;

    /// <summary>The name of <see cref="Feature.ALLOW_SYNTAX_EXTENSIONS"/>.</summary>
    public const string ALLOW_SYNTAX_EXTENSIONS = Lib.FeatureKeys.AllowSyntaxExtensions;

    /// <summary>The name of <see cref="Feature.ALLOW_UNRESOLVED_SCHEMA_COMPONENTS"/>.</summary>
    public const string ALLOW_UNRESOLVED_SCHEMA_COMPONENTS = Lib.FeatureKeys.AllowUnresolvedSchemaComponents;

    /// <summary>The name of <see cref="Feature.ASSERTIONS_CAN_SEE_COMMENTS"/>.</summary>
    public const string ASSERTIONS_CAN_SEE_COMMENTS = Lib.FeatureKeys.AssertionsCanSeeComments;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER"/>.</summary>
    public const string COLLATION_URI_RESOLVER = Lib.FeatureKeys.CollationUriResolver;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER_CLASS"/>.</summary>
    public const string COLLATION_URI_RESOLVER_CLASS = Lib.FeatureKeys.CollationUriResolverClass;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER"/>.</summary>
    public const string COLLECTION_FINDER = Lib.FeatureKeys.CollectionFinder;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER_CLASS"/>.</summary>
    public const string COLLECTION_FINDER_CLASS = Lib.FeatureKeys.CollectionFinderClass;

    /// <summary>The name of <see cref="Feature.COMPILE_WITH_TRACING"/>.</summary>
    public const string COMPILE_WITH_TRACING = Lib.FeatureKeys.CompileWithTracing;

    /// <summary>The name of <see cref="Feature.CONFIGURATION"/>.</summary>
    public const string CONFIGURATION = Lib.FeatureKeys.Configuration;

    /// <summary>The name of <see cref="Feature.CONFIGURATION_FILE"/>.</summary>
    public const string CONFIGURATION_FILE = Lib.FeatureKeys.ConfigurationFile;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE"/>.</summary>
    public const string DEBUG_BYTE_CODE = Lib.FeatureKeys.DebugByteCode;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE_DIR"/>.</summary>
    public const string DEBUG_BYTE_CODE_DIR = Lib.FeatureKeys.DebugByteCodeDir;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLATION"/>.</summary>
    public const string DEFAULT_COLLATION = Lib.FeatureKeys.DefaultCollation;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLECTION"/>.</summary>
    public const string DEFAULT_COLLECTION = Lib.FeatureKeys.DefaultCollection;

    /// <summary>The name of <see cref="Feature.DEFAULT_COUNTRY"/>.</summary>
    public const string DEFAULT_COUNTRY = Lib.FeatureKeys.DefaultCountry;

    /// <summary>The name of <see cref="Feature.DEFAULT_LANGUAGE"/>.</summary>
    public const string DEFAULT_LANGUAGE = Lib.FeatureKeys.DefaultLanguage;

    /// <summary>The name of <see cref="Feature.DEFAULT_REGEX_ENGINE"/>.</summary>
    public const string DEFAULT_REGEX_ENGINE = Lib.FeatureKeys.DefaultRegexEngine;

    /// <summary>The name of <see cref="Feature.DISABLE_XSL_EVALUATE"/>.</summary>
    public const string DISABLE_XSL_EVALUATE = Lib.FeatureKeys.DisableXslEvaluate;

    /// <summary>The name of <see cref="Feature.DISPLAY_BYTE_CODE"/>.</summary>
    public const string DISPLAY_BYTE_CODE = Lib.FeatureKeys.DisplayByteCode;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION"/>.</summary>
    public const string DTD_VALIDATION = Lib.FeatureKeys.DtdValidation;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION_RECOVERABLE"/>.</summary>
    public const string DTD_VALIDATION_RECOVERABLE = Lib.FeatureKeys.DtdValidationRecoverable;

    /// <summary>The name of <see cref="Feature.EAGER_EVALUATION"/>.</summary>
    public const string EAGER_EVALUATION = Lib.FeatureKeys.EagerEvaluation;

    /// <summary>The name of <see cref="Feature.ENTITY_RESOLVER_CLASS"/>.</summary>
    public const string ENTITY_RESOLVER_CLASS = Lib.FeatureKeys.EntityResolverClass;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER = Lib.FeatureKeys.EnvironmentVariableResolver;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER_CLASS"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER_CLASS = Lib.FeatureKeys.EnvironmentVariableResolverClass;

    /// <summary>The name of <see cref="Feature.ERROR_LISTENER_CLASS"/>.</summary>
    public const string ERROR_LISTENER_CLASS = Lib.FeatureKeys.ErrorListenerClass;

    /// <summary>The name of <see cref="Feature.EXPAND_ATTRIBUTE_DEFAULTS"/>.</summary>
    public const string EXPAND_ATTRIBUTE_DEFAULTS = Lib.FeatureKeys.ExpandAttributeDefaults;

    /// <summary>The name of <see cref="Feature.EXPATH_FILE_DELETE_TEMPORARY_FILES"/>.</summary>
    public const string EXPATH_FILE_DELETE_TEMPORARY_FILES = Lib.FeatureKeys.ExpathFileDeleteTemporaryFiles;

    /// <summary>The name of <see cref="Feature.GENERATE_BYTE_CODE"/>.</summary>
    public const string GENERATE_BYTE_CODE = Lib.FeatureKeys.GenerateByteCode;

    /// <summary>The name of <see cref="Feature.IGNORE_SAX_SOURCE_PARSER"/>.</summary>
    public const string IGNORE_SAX_SOURCE_PARSER = Lib.FeatureKeys.IgnoreSaxSourceParser;

    /// <summary>The name of <see cref="Feature.IMPLICIT_SCHEMA_IMPORTS"/>.</summary>
    public const string IMPLICIT_SCHEMA_IMPORTS = Lib.FeatureKeys.ImplicitSchemaImports;

    /// <summary>The name of <see cref="Feature.LAZY_CONSTRUCTION_MODE"/>.</summary>
    public const string LAZY_CONSTRUCTION_MODE = Lib.FeatureKeys.LazyConstructionMode;

    /// <summary>The name of <see cref="Feature.LICENSE_FILE_LOCATION"/>.</summary>
    public const string LICENSE_FILE_LOCATION = Lib.FeatureKeys.LicenseFileLocation;

    /// <summary>The name of <see cref="Feature.LINE_NUMBERING"/>.</summary>
    public const string LINE_NUMBERING = Lib.FeatureKeys.LineNumbering;

    /// <summary>The name of <see cref="Feature.MARK_DEFAULTED_ATTRIBUTES"/>.</summary>
    public const string MARK_DEFAULTED_ATTRIBUTES = Lib.FeatureKeys.MarkDefaultedAttributes;

    /// <summary>The name of <see cref="Feature.MAX_COMPILED_CLASSES"/>.</summary>
    public const string MAX_COMPILED_CLASSES = Lib.FeatureKeys.MaxCompiledClasses;

    /// <summary>The name of <see cref="Feature.MESSAGE_EMITTER_CLASS"/>.</summary>
    public const string MESSAGE_EMITTER_CLASS = Lib.FeatureKeys.MessageEmitterClass;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER"/>.</summary>
    public const string MODULE_URI_RESOLVER = Lib.FeatureKeys.ModuleUriResolver;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER_CLASS"/>.</summary>
    public const string MODULE_URI_RESOLVER_CLASS = Lib.FeatureKeys.ModuleUriResolverClass;

    /// <summary>The name of <see cref="Feature.MONITOR_HOT_SPOT_BYTE_CODE"/>.</summary>
    public const string MONITOR_HOT_SPOT_BYTE_CODE = Lib.FeatureKeys.MonitorHotSpotByteCode;

    /// <summary>The name of <see cref="Feature.MULTIPLE_SCHEMA_IMPORTS"/>.</summary>
    public const string MULTIPLE_SCHEMA_IMPORTS = Lib.FeatureKeys.MultipleSchemaImports;

    /// <summary>The name of <see cref="Feature.NAME_POOL"/>.</summary>
    public const string NAME_POOL = Lib.FeatureKeys.NamePool;

    /// <summary>The name of <see cref="Feature.OCCURRENCE_LIMITS"/>.</summary>
    public const string OCCURRENCE_LIMITS = Lib.FeatureKeys.OccurrenceLimits;

    /// <summary>The name of <see cref="Feature.OPTIMIZATION_LEVEL"/>.</summary>
    public const string OPTIMIZATION_LEVEL = Lib.FeatureKeys.OptimizationLevel;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER"/>.</summary>
    public const string OUTPUT_URI_RESOLVER = Lib.FeatureKeys.OutputUriResolver;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER_CLASS"/>.</summary>
    public const string OUTPUT_URI_RESOLVER_CLASS = Lib.FeatureKeys.OutputUriResolverClass;

    /// <summary>The name of <see cref="Feature.PRE_EVALUATE_DOC_FUNCTION"/>.</summary>
    public const string PRE_EVALUATE_DOC_FUNCTION = Lib.FeatureKeys.PreEvaluateDocFunction;

    /// <summary>The name of <see cref="Feature.RECOGNIZE_URI_QUERY_PARAMETERS"/>.</summary>
    public const string RECOGNIZE_URI_QUERY_PARAMETERS = Lib.FeatureKeys.RecognizeUriQueryParameters;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY"/>.</summary>
    public const string RECOVERY_POLICY = Lib.FeatureKeys.RecoveryPolicy;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY_NAME"/>.</summary>
    public const string RECOVERY_POLICY_NAME = Lib.FeatureKeys.RecoveryPolicyName;

    /// <summary>The name of <see cref="Feature.REGEX_BACKTRACKING_LIMIT"/>.</summary>
    public const string REGEX_BACKTRACKING_LIMIT = Lib.FeatureKeys.RegexBacktrackingLimit;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER"/>.</summary>
    public const string RESOURCE_RESOLVER = Lib.FeatureKeys.ResourceResolver;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER_CLASS"/>.</summary>
    public const string RESOURCE_RESOLVER_CLASS = Lib.FeatureKeys.ResourceResolverClass;

    /// <summary>The name of <see cref="Feature.RESULT_DOCUMENT_THREADS"/>.</summary>
    public const string RESULT_DOCUMENT_THREADS = Lib.FeatureKeys.ResultDocumentThreads;

    /// <summary>The name of <see cref="Feature.RETAIN_DTD_ATTRIBUTE_TYPES"/>.</summary>
    public const string RETAIN_DTD_ATTRIBUTE_TYPES = Lib.FeatureKeys.RetainDtdAttributeTypes;

    /// <summary>The name of <see cref="Feature.RETAIN_NODE_FOR_DIAGNOSTICS"/>.</summary>
    public const string RETAIN_NODE_FOR_DIAGNOSTICS = Lib.FeatureKeys.RetainNodeForDiagnostics;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER"/>.</summary>
    public const string SCHEMA_URI_RESOLVER = Lib.FeatureKeys.SchemaUriResolver;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER_CLASS"/>.</summary>
    public const string SCHEMA_URI_RESOLVER_CLASS = Lib.FeatureKeys.SchemaUriResolverClass;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION"/>.</summary>
    public const string SCHEMA_VALIDATION = Lib.FeatureKeys.SchemaValidation;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION_MODE"/>.</summary>
    public const string SCHEMA_VALIDATION_MODE = Lib.FeatureKeys.SchemaValidationMode;

    /// <summary>The name of <see cref="Feature.SERIALIZER_FACTORY_CLASS"/>.</summary>
    public const string SERIALIZER_FACTORY_CLASS = Lib.FeatureKeys.SerializerFactoryClass;

    /// <summary>The name of <see cref="Feature.SOURCE_PARSER_CLASS"/>.</summary>
    public const string SOURCE_PARSER_CLASS = Lib.FeatureKeys.SourceParserClass;

    /// <summary>The name of <see cref="Feature.SOURCE_RESOLVER_CLASS"/>.</summary>
    public const string SOURCE_RESOLVER_CLASS = Lib.FeatureKeys.SourceResolverClass;

    /// <summary>The name of <see cref="Feature.STABLE_COLLECTION_URI"/>.</summary>
    public const string STABLE_COLLECTION_URI = Lib.FeatureKeys.StableCollectionUri;

    /// <summary>The name of <see cref="Feature.STABLE_UNPARSED_TEXT"/>.</summary>
    public const string STABLE_UNPARSED_TEXT = Lib.FeatureKeys.StableUnparsedText;

    /// <summary>The name of <see cref="Feature.STANDARD_ERROR_OUTPUT_FILE"/>.</summary>
    public const string STANDARD_ERROR_OUTPUT_FILE = Lib.FeatureKeys.StandardErrorOutputFile;

    /// <summary>The name of <see cref="Feature.STREAMABILITY"/>.</summary>
    public const string STREAMABILITY = Lib.FeatureKeys.Streamability;

    /// <summary>The name of <see cref="Feature.STREAMING_FALLBACK"/>.</summary>
    public const string STREAMING_FALLBACK = Lib.FeatureKeys.StreamingFallback;

    /// <summary>The name of <see cref="Feature.STRICT_STREAMABILITY"/>.</summary>
    public const string STRICT_STREAMABILITY = Lib.FeatureKeys.StrictStreamability;

    /// <summary>The name of <see cref="Feature.STRIP_WHITESPACE"/>.</summary>
    public const string STRIP_WHITESPACE = Lib.FeatureKeys.StripWhitespace;

    /// <summary>The name of <see cref="Feature.STYLE_PARSER_CLASS"/>.</summary>
    public const string STYLE_PARSER_CLASS = Lib.FeatureKeys.StyleParserClass;

    /// <summary>The name of <see cref="Feature.SUPPRESS_EVALUATION_EXPIRY_WARNING"/>.</summary>
    public const string SUPPRESS_EVALUATION_EXPIRY_WARNING = Lib.FeatureKeys.SuppressEvaluationExpiryWarning;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XPATH_WARNINGS"/>.</summary>
    public const string SUPPRESS_XPATH_WARNINGS = Lib.FeatureKeys.SuppressXpathWarnings;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XSLT_NAMESPACE_CHECK"/>.</summary>
    public const string SUPPRESS_XSLT_NAMESPACE_CHECK = Lib.FeatureKeys.SuppressXsltNamespaceCheck;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_COMPILING_TYPES"/>.</summary>
    public const string THRESHOLD_FOR_COMPILING_TYPES = Lib.FeatureKeys.ThresholdForCompilingTypes;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_FUNCTION_INLINING"/>.</summary>
    public const string THRESHOLD_FOR_FUNCTION_INLINING = Lib.FeatureKeys.ThresholdForFunctionInlining;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_HOTSPOT_BYTE_CODE"/>.</summary>
    public const string THRESHOLD_FOR_HOTSPOT_BYTE_CODE = Lib.FeatureKeys.ThresholdForHotspotByteCode;

    /// <summary>The name of <see cref="Feature.TIMING"/>.</summary>
    public const string TIMING = Lib.FeatureKeys.Timing;

    /// <summary>The name of <see cref="Feature.TRACE_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string TRACE_EXTERNAL_FUNCTIONS = Lib.FeatureKeys.TraceExternalFunctions;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER"/>.</summary>
    public const string TRACE_LISTENER = Lib.FeatureKeys.TraceListener;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_CLASS"/>.</summary>
    public const string TRACE_LISTENER_CLASS = Lib.FeatureKeys.TraceListenerClass;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_OUTPUT_FILE"/>.</summary>
    public const string TRACE_LISTENER_OUTPUT_FILE = Lib.FeatureKeys.TraceListenerOutputFile;

    /// <summary>The name of <see cref="Feature.TRACE_OPTIMIZER_DECISIONS"/>.</summary>
    public const string TRACE_OPTIMIZER_DECISIONS = Lib.FeatureKeys.TraceOptimizerDecisions;

    /// <summary>The name of <see cref="Feature.TREE_MODEL"/>.</summary>
    public const string TREE_MODEL = Lib.FeatureKeys.TreeModel;

    /// <summary>The name of <see cref="Feature.TREE_MODEL_NAME"/>.</summary>
    public const string TREE_MODEL_NAME = Lib.FeatureKeys.TreeModelName;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER = Lib.FeatureKeys.UnparsedTextUriResolver;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER_CLASS"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER_CLASS = Lib.FeatureKeys.UnparsedTextUriResolverClass;

    /// <summary>The name of <see cref="Feature.URI_RESOLVER_CLASS"/>.</summary>
    public const string URI_RESOLVER_CLASS = Lib.FeatureKeys.UriResolverClass;

    /// <summary>The name of <see cref="Feature.USE_PI_DISABLE_OUTPUT_ESCAPING"/>.</summary>
    public const string USE_PI_DISABLE_OUTPUT_ESCAPING = Lib.FeatureKeys.UsePiDisableOutputEscaping;

    /// <summary>The name of <see cref="Feature.USE_TYPED_VALUE_CACHE"/>.</summary>
    public const string USE_TYPED_VALUE_CACHE = Lib.FeatureKeys.UseTypedValueCache;

    /// <summary>The name of <see cref="Feature.USE_XSI_SCHEMA_LOCATION"/>.</summary>
    public const string USE_XSI_SCHEMA_LOCATION = Lib.FeatureKeys.UseXsiSchemaLocation;

    /// <summary>The name of <see cref="Feature.VALIDATION_COMMENTS"/>.</summary>
    public const string VALIDATION_COMMENTS = Lib.FeatureKeys.ValidationComments;

    /// <summary>The name of <see cref="Feature.VALIDATION_WARNINGS"/>.</summary>
    public const string VALIDATION_WARNINGS = Lib.FeatureKeys.ValidationWarnings;

    /// <summary>The name of <see cref="Feature.VERSION_WARNING"/>.</summary>
    public const string VERSION_WARNING = Lib.FeatureKeys.VersionWarning;

    /// <summary>The name of <see cref="Feature.XINCLUDE"/>.</summary>
    public const string XINCLUDE = Lib.FeatureKeys.Xinclude;

    /// <summary>The name of <see cref="Feature.XML_PARSER_FEATURE"/>.</summary>
    public const string XML_PARSER_FEATURE = Lib.FeatureKeys.XmlParserFeature;

    /// <summary>The name of <see cref="Feature.XML_PARSER_PROPERTY"/>.</summary>
    public const string XML_PARSER_PROPERTY = Lib.FeatureKeys.XmlParserProperty;

    /// <summary>The name of <see cref="Feature.XML_VERSION"/>.</summary>
    public const string XML_VERSION = Lib.FeatureKeys.XmlVersion;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSD"/>.</summary>
    public const string XPATH_VERSION_FOR_XSD = Lib.FeatureKeys.XpathVersionForXsd;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSLT"/>.</summary>
    public const string XPATH_VERSION_FOR_XSLT = Lib.FeatureKeys.XpathVersionForXslt;

    /// <summary>The name of <see cref="Feature.XQUERY_ALLOW_UPDATE"/>.</summary>
    public const string XQUERY_ALLOW_UPDATE = Lib.FeatureKeys.XqueryAllowUpdate;

    /// <summary>The name of <see cref="Feature.XQUERY_CONSTRUCTION_MODE"/>.</summary>
    public const string XQUERY_CONSTRUCTION_MODE = Lib.FeatureKeys.XqueryConstructionMode;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_ELEMENT_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_ELEMENT_NAMESPACE = Lib.FeatureKeys.XqueryDefaultElementNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_FUNCTION_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_FUNCTION_NAMESPACE = Lib.FeatureKeys.XqueryDefaultFunctionNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_EMPTY_LEAST"/>.</summary>
    public const string XQUERY_EMPTY_LEAST = Lib.FeatureKeys.XqueryEmptyLeast;

    /// <summary>The name of <see cref="Feature.XQUERY_INHERIT_NAMESPACES"/>.</summary>
    public const string XQUERY_INHERIT_NAMESPACES = Lib.FeatureKeys.XqueryInheritNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_MULTIPLE_MODULE_IMPORTS"/>.</summary>
    public const string XQUERY_MULTIPLE_MODULE_IMPORTS = Lib.FeatureKeys.XqueryMultipleModuleImports;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_BOUNDARY_SPACE"/>.</summary>
    public const string XQUERY_PRESERVE_BOUNDARY_SPACE = Lib.FeatureKeys.XqueryPreserveBoundarySpace;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_NAMESPACES"/>.</summary>
    public const string XQUERY_PRESERVE_NAMESPACES = Lib.FeatureKeys.XqueryPreserveNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_REQUIRED_CONTEXT_ITEM_TYPE"/>.</summary>
    public const string XQUERY_REQUIRED_CONTEXT_ITEM_TYPE = Lib.FeatureKeys.XqueryRequiredContextItemType;

    /// <summary>The name of <see cref="Feature.XQUERY_SCHEMA_AWARE"/>.</summary>
    public const string XQUERY_SCHEMA_AWARE = Lib.FeatureKeys.XquerySchemaAware;

    /// <summary>The name of <see cref="Feature.XQUERY_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XQUERY_STATIC_ERROR_LISTENER_CLASS = Lib.FeatureKeys.XqueryStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XQUERY_VERSION"/>.</summary>
    public const string XQUERY_VERSION = Lib.FeatureKeys.XqueryVersion;

    /// <summary>The name of <see cref="Feature.XSD_VERSION"/>.</summary>
    public const string XSD_VERSION = Lib.FeatureKeys.XsdVersion;

    /// <summary>The name of <see cref="Feature.XSLT_ENABLE_ASSERTIONS"/>.</summary>
    public const string XSLT_ENABLE_ASSERTIONS = Lib.FeatureKeys.XsltEnableAssertions;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_MODE"/>.</summary>
    public const string XSLT_INITIAL_MODE = Lib.FeatureKeys.XsltInitialMode;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_TEMPLATE"/>.</summary>
    public const string XSLT_INITIAL_TEMPLATE = Lib.FeatureKeys.XsltInitialTemplate;

    /// <summary>The name of <see cref="Feature.XSLT_SCHEMA_AWARE"/>.</summary>
    public const string XSLT_SCHEMA_AWARE = Lib.FeatureKeys.XsltSchemaAware;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XSLT_STATIC_ERROR_LISTENER_CLASS = Lib.FeatureKeys.XsltStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_URI_RESOLVER_CLASS"/>.</summary>
    public const string XSLT_STATIC_URI_RESOLVER_CLASS = Lib.FeatureKeys.XsltStaticUriResolverClass;

    /// <summary>The name of <see cref="Feature.XSLT_VERSION"/>.</summary>
    public const string XSLT_VERSION = Lib.FeatureKeys.XsltVersion;

    /// <summary>The name of <see cref="Feature.ZIP_URI_PATTERN"/>.</summary>
    public const string ZIP_URI_PATTERN = Lib.FeatureKeys.ZipUriPattern;
#pragma warning restore CA1707, IDE1006
}
