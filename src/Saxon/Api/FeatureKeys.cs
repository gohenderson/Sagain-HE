// New in the port: SaxonCS's Saxon.Api.FeatureKeys, the names of Sagain.Lib.FeatureKeys.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// The names (URIs) of the configuration features, for <see cref="Processor.SetProperty(string, string)"/>
/// and <see cref="Processor.GetProperty(string)"/>, with the names of Saxon's features.
/// </summary>
public static class FeatureKeys
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The name of <see cref="Feature.ALLOWED_PROTOCOLS"/>.</summary>
    public const string ALLOWED_PROTOCOLS = Sagain.Lib.FeatureKeys.AllowedProtocols;

    /// <summary>The name of <see cref="Feature.ALLOW_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string ALLOW_EXTERNAL_FUNCTIONS = Sagain.Lib.FeatureKeys.AllowExternalFunctions;

    /// <summary>The name of <see cref="Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS"/>.</summary>
    public const string ALLOW_IMPLAUSIBLE_EXPRESSIONS = Sagain.Lib.FeatureKeys.AllowImplausibleExpressions;

    /// <summary>The name of <see cref="Feature.ALLOW_MULTITHREADING"/>.</summary>
    public const string ALLOW_MULTITHREADING = Sagain.Lib.FeatureKeys.AllowMultithreading;

    /// <summary>The name of <see cref="Feature.ALLOW_OLD_JAVA_URI_FORMAT"/>.</summary>
    public const string ALLOW_OLD_JAVA_URI_FORMAT = Sagain.Lib.FeatureKeys.AllowOldJavaUriFormat;

    /// <summary>The name of <see cref="Feature.ALLOW_SYNTAX_EXTENSIONS"/>.</summary>
    public const string ALLOW_SYNTAX_EXTENSIONS = Sagain.Lib.FeatureKeys.AllowSyntaxExtensions;

    /// <summary>The name of <see cref="Feature.ALLOW_UNRESOLVED_SCHEMA_COMPONENTS"/>.</summary>
    public const string ALLOW_UNRESOLVED_SCHEMA_COMPONENTS = Sagain.Lib.FeatureKeys.AllowUnresolvedSchemaComponents;

    /// <summary>The name of <see cref="Feature.ASSERTIONS_CAN_SEE_COMMENTS"/>.</summary>
    public const string ASSERTIONS_CAN_SEE_COMMENTS = Sagain.Lib.FeatureKeys.AssertionsCanSeeComments;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER"/>.</summary>
    public const string COLLATION_URI_RESOLVER = Sagain.Lib.FeatureKeys.CollationUriResolver;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER_CLASS"/>.</summary>
    public const string COLLATION_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.CollationUriResolverClass;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER"/>.</summary>
    public const string COLLECTION_FINDER = Sagain.Lib.FeatureKeys.CollectionFinder;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER_CLASS"/>.</summary>
    public const string COLLECTION_FINDER_CLASS = Sagain.Lib.FeatureKeys.CollectionFinderClass;

    /// <summary>The name of <see cref="Feature.COMPILE_WITH_TRACING"/>.</summary>
    public const string COMPILE_WITH_TRACING = Sagain.Lib.FeatureKeys.CompileWithTracing;

    /// <summary>The name of <see cref="Feature.CONFIGURATION"/>.</summary>
    public const string CONFIGURATION = Sagain.Lib.FeatureKeys.Configuration;

    /// <summary>The name of <see cref="Feature.CONFIGURATION_FILE"/>.</summary>
    public const string CONFIGURATION_FILE = Sagain.Lib.FeatureKeys.ConfigurationFile;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE"/>.</summary>
    public const string DEBUG_BYTE_CODE = Sagain.Lib.FeatureKeys.DebugByteCode;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE_DIR"/>.</summary>
    public const string DEBUG_BYTE_CODE_DIR = Sagain.Lib.FeatureKeys.DebugByteCodeDir;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLATION"/>.</summary>
    public const string DEFAULT_COLLATION = Sagain.Lib.FeatureKeys.DefaultCollation;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLECTION"/>.</summary>
    public const string DEFAULT_COLLECTION = Sagain.Lib.FeatureKeys.DefaultCollection;

    /// <summary>The name of <see cref="Feature.DEFAULT_COUNTRY"/>.</summary>
    public const string DEFAULT_COUNTRY = Sagain.Lib.FeatureKeys.DefaultCountry;

    /// <summary>The name of <see cref="Feature.DEFAULT_LANGUAGE"/>.</summary>
    public const string DEFAULT_LANGUAGE = Sagain.Lib.FeatureKeys.DefaultLanguage;

    /// <summary>The name of <see cref="Feature.DEFAULT_REGEX_ENGINE"/>.</summary>
    public const string DEFAULT_REGEX_ENGINE = Sagain.Lib.FeatureKeys.DefaultRegexEngine;

    /// <summary>The name of <see cref="Feature.DISABLE_XSL_EVALUATE"/>.</summary>
    public const string DISABLE_XSL_EVALUATE = Sagain.Lib.FeatureKeys.DisableXslEvaluate;

    /// <summary>The name of <see cref="Feature.DISPLAY_BYTE_CODE"/>.</summary>
    public const string DISPLAY_BYTE_CODE = Sagain.Lib.FeatureKeys.DisplayByteCode;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION"/>.</summary>
    public const string DTD_VALIDATION = Sagain.Lib.FeatureKeys.DtdValidation;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION_RECOVERABLE"/>.</summary>
    public const string DTD_VALIDATION_RECOVERABLE = Sagain.Lib.FeatureKeys.DtdValidationRecoverable;

    /// <summary>The name of <see cref="Feature.EAGER_EVALUATION"/>.</summary>
    public const string EAGER_EVALUATION = Sagain.Lib.FeatureKeys.EagerEvaluation;

    /// <summary>The name of <see cref="Feature.ENTITY_RESOLVER_CLASS"/>.</summary>
    public const string ENTITY_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.EntityResolverClass;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER = Sagain.Lib.FeatureKeys.EnvironmentVariableResolver;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER_CLASS"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.EnvironmentVariableResolverClass;

    /// <summary>The name of <see cref="Feature.ERROR_LISTENER_CLASS"/>.</summary>
    public const string ERROR_LISTENER_CLASS = Sagain.Lib.FeatureKeys.ErrorListenerClass;

    /// <summary>The name of <see cref="Feature.EXPAND_ATTRIBUTE_DEFAULTS"/>.</summary>
    public const string EXPAND_ATTRIBUTE_DEFAULTS = Sagain.Lib.FeatureKeys.ExpandAttributeDefaults;

    /// <summary>The name of <see cref="Feature.EXPATH_FILE_DELETE_TEMPORARY_FILES"/>.</summary>
    public const string EXPATH_FILE_DELETE_TEMPORARY_FILES = Sagain.Lib.FeatureKeys.ExpathFileDeleteTemporaryFiles;

    /// <summary>The name of <see cref="Feature.GENERATE_BYTE_CODE"/>.</summary>
    public const string GENERATE_BYTE_CODE = Sagain.Lib.FeatureKeys.GenerateByteCode;

    /// <summary>The name of <see cref="Feature.IGNORE_SAX_SOURCE_PARSER"/>.</summary>
    public const string IGNORE_SAX_SOURCE_PARSER = Sagain.Lib.FeatureKeys.IgnoreSaxSourceParser;

    /// <summary>The name of <see cref="Feature.IMPLICIT_SCHEMA_IMPORTS"/>.</summary>
    public const string IMPLICIT_SCHEMA_IMPORTS = Sagain.Lib.FeatureKeys.ImplicitSchemaImports;

    /// <summary>The name of <see cref="Feature.LAZY_CONSTRUCTION_MODE"/>.</summary>
    public const string LAZY_CONSTRUCTION_MODE = Sagain.Lib.FeatureKeys.LazyConstructionMode;

    /// <summary>The name of <see cref="Feature.LICENSE_FILE_LOCATION"/>.</summary>
    public const string LICENSE_FILE_LOCATION = Sagain.Lib.FeatureKeys.LicenseFileLocation;

    /// <summary>The name of <see cref="Feature.LINE_NUMBERING"/>.</summary>
    public const string LINE_NUMBERING = Sagain.Lib.FeatureKeys.LineNumbering;

    /// <summary>The name of <see cref="Feature.MARK_DEFAULTED_ATTRIBUTES"/>.</summary>
    public const string MARK_DEFAULTED_ATTRIBUTES = Sagain.Lib.FeatureKeys.MarkDefaultedAttributes;

    /// <summary>The name of <see cref="Feature.MAX_COMPILED_CLASSES"/>.</summary>
    public const string MAX_COMPILED_CLASSES = Sagain.Lib.FeatureKeys.MaxCompiledClasses;

    /// <summary>The name of <see cref="Feature.MESSAGE_EMITTER_CLASS"/>.</summary>
    public const string MESSAGE_EMITTER_CLASS = Sagain.Lib.FeatureKeys.MessageEmitterClass;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER"/>.</summary>
    public const string MODULE_URI_RESOLVER = Sagain.Lib.FeatureKeys.ModuleUriResolver;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER_CLASS"/>.</summary>
    public const string MODULE_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.ModuleUriResolverClass;

    /// <summary>The name of <see cref="Feature.MONITOR_HOT_SPOT_BYTE_CODE"/>.</summary>
    public const string MONITOR_HOT_SPOT_BYTE_CODE = Sagain.Lib.FeatureKeys.MonitorHotSpotByteCode;

    /// <summary>The name of <see cref="Feature.MULTIPLE_SCHEMA_IMPORTS"/>.</summary>
    public const string MULTIPLE_SCHEMA_IMPORTS = Sagain.Lib.FeatureKeys.MultipleSchemaImports;

    /// <summary>The name of <see cref="Feature.NAME_POOL"/>.</summary>
    public const string NAME_POOL = Sagain.Lib.FeatureKeys.NamePool;

    /// <summary>The name of <see cref="Feature.OCCURRENCE_LIMITS"/>.</summary>
    public const string OCCURRENCE_LIMITS = Sagain.Lib.FeatureKeys.OccurrenceLimits;

    /// <summary>The name of <see cref="Feature.OPTIMIZATION_LEVEL"/>.</summary>
    public const string OPTIMIZATION_LEVEL = Sagain.Lib.FeatureKeys.OptimizationLevel;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER"/>.</summary>
    public const string OUTPUT_URI_RESOLVER = Sagain.Lib.FeatureKeys.OutputUriResolver;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER_CLASS"/>.</summary>
    public const string OUTPUT_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.OutputUriResolverClass;

    /// <summary>The name of <see cref="Feature.PRE_EVALUATE_DOC_FUNCTION"/>.</summary>
    public const string PRE_EVALUATE_DOC_FUNCTION = Sagain.Lib.FeatureKeys.PreEvaluateDocFunction;

    /// <summary>The name of <see cref="Feature.RECOGNIZE_URI_QUERY_PARAMETERS"/>.</summary>
    public const string RECOGNIZE_URI_QUERY_PARAMETERS = Sagain.Lib.FeatureKeys.RecognizeUriQueryParameters;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY"/>.</summary>
    public const string RECOVERY_POLICY = Sagain.Lib.FeatureKeys.RecoveryPolicy;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY_NAME"/>.</summary>
    public const string RECOVERY_POLICY_NAME = Sagain.Lib.FeatureKeys.RecoveryPolicyName;

    /// <summary>The name of <see cref="Feature.REGEX_BACKTRACKING_LIMIT"/>.</summary>
    public const string REGEX_BACKTRACKING_LIMIT = Sagain.Lib.FeatureKeys.RegexBacktrackingLimit;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER"/>.</summary>
    public const string RESOURCE_RESOLVER = Sagain.Lib.FeatureKeys.ResourceResolver;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER_CLASS"/>.</summary>
    public const string RESOURCE_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.ResourceResolverClass;

    /// <summary>The name of <see cref="Feature.RESULT_DOCUMENT_THREADS"/>.</summary>
    public const string RESULT_DOCUMENT_THREADS = Sagain.Lib.FeatureKeys.ResultDocumentThreads;

    /// <summary>The name of <see cref="Feature.RETAIN_DTD_ATTRIBUTE_TYPES"/>.</summary>
    public const string RETAIN_DTD_ATTRIBUTE_TYPES = Sagain.Lib.FeatureKeys.RetainDtdAttributeTypes;

    /// <summary>The name of <see cref="Feature.RETAIN_NODE_FOR_DIAGNOSTICS"/>.</summary>
    public const string RETAIN_NODE_FOR_DIAGNOSTICS = Sagain.Lib.FeatureKeys.RetainNodeForDiagnostics;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER"/>.</summary>
    public const string SCHEMA_URI_RESOLVER = Sagain.Lib.FeatureKeys.SchemaUriResolver;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER_CLASS"/>.</summary>
    public const string SCHEMA_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.SchemaUriResolverClass;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION"/>.</summary>
    public const string SCHEMA_VALIDATION = Sagain.Lib.FeatureKeys.SchemaValidation;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION_MODE"/>.</summary>
    public const string SCHEMA_VALIDATION_MODE = Sagain.Lib.FeatureKeys.SchemaValidationMode;

    /// <summary>The name of <see cref="Feature.SERIALIZER_FACTORY_CLASS"/>.</summary>
    public const string SERIALIZER_FACTORY_CLASS = Sagain.Lib.FeatureKeys.SerializerFactoryClass;

    /// <summary>The name of <see cref="Feature.SOURCE_PARSER_CLASS"/>.</summary>
    public const string SOURCE_PARSER_CLASS = Sagain.Lib.FeatureKeys.SourceParserClass;

    /// <summary>The name of <see cref="Feature.SOURCE_RESOLVER_CLASS"/>.</summary>
    public const string SOURCE_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.SourceResolverClass;

    /// <summary>The name of <see cref="Feature.STABLE_COLLECTION_URI"/>.</summary>
    public const string STABLE_COLLECTION_URI = Sagain.Lib.FeatureKeys.StableCollectionUri;

    /// <summary>The name of <see cref="Feature.STABLE_UNPARSED_TEXT"/>.</summary>
    public const string STABLE_UNPARSED_TEXT = Sagain.Lib.FeatureKeys.StableUnparsedText;

    /// <summary>The name of <see cref="Feature.STANDARD_ERROR_OUTPUT_FILE"/>.</summary>
    public const string STANDARD_ERROR_OUTPUT_FILE = Sagain.Lib.FeatureKeys.StandardErrorOutputFile;

    /// <summary>The name of <see cref="Feature.STREAMABILITY"/>.</summary>
    public const string STREAMABILITY = Sagain.Lib.FeatureKeys.Streamability;

    /// <summary>The name of <see cref="Feature.STREAMING_FALLBACK"/>.</summary>
    public const string STREAMING_FALLBACK = Sagain.Lib.FeatureKeys.StreamingFallback;

    /// <summary>The name of <see cref="Feature.STRICT_STREAMABILITY"/>.</summary>
    public const string STRICT_STREAMABILITY = Sagain.Lib.FeatureKeys.StrictStreamability;

    /// <summary>The name of <see cref="Feature.STRIP_WHITESPACE"/>.</summary>
    public const string STRIP_WHITESPACE = Sagain.Lib.FeatureKeys.StripWhitespace;

    /// <summary>The name of <see cref="Feature.STYLE_PARSER_CLASS"/>.</summary>
    public const string STYLE_PARSER_CLASS = Sagain.Lib.FeatureKeys.StyleParserClass;

    /// <summary>The name of <see cref="Feature.SUPPRESS_EVALUATION_EXPIRY_WARNING"/>.</summary>
    public const string SUPPRESS_EVALUATION_EXPIRY_WARNING = Sagain.Lib.FeatureKeys.SuppressEvaluationExpiryWarning;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XPATH_WARNINGS"/>.</summary>
    public const string SUPPRESS_XPATH_WARNINGS = Sagain.Lib.FeatureKeys.SuppressXpathWarnings;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XSLT_NAMESPACE_CHECK"/>.</summary>
    public const string SUPPRESS_XSLT_NAMESPACE_CHECK = Sagain.Lib.FeatureKeys.SuppressXsltNamespaceCheck;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_COMPILING_TYPES"/>.</summary>
    public const string THRESHOLD_FOR_COMPILING_TYPES = Sagain.Lib.FeatureKeys.ThresholdForCompilingTypes;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_FUNCTION_INLINING"/>.</summary>
    public const string THRESHOLD_FOR_FUNCTION_INLINING = Sagain.Lib.FeatureKeys.ThresholdForFunctionInlining;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_HOTSPOT_BYTE_CODE"/>.</summary>
    public const string THRESHOLD_FOR_HOTSPOT_BYTE_CODE = Sagain.Lib.FeatureKeys.ThresholdForHotspotByteCode;

    /// <summary>The name of <see cref="Feature.TIMING"/>.</summary>
    public const string TIMING = Sagain.Lib.FeatureKeys.Timing;

    /// <summary>The name of <see cref="Feature.TRACE_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string TRACE_EXTERNAL_FUNCTIONS = Sagain.Lib.FeatureKeys.TraceExternalFunctions;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER"/>.</summary>
    public const string TRACE_LISTENER = Sagain.Lib.FeatureKeys.TraceListener;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_CLASS"/>.</summary>
    public const string TRACE_LISTENER_CLASS = Sagain.Lib.FeatureKeys.TraceListenerClass;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_OUTPUT_FILE"/>.</summary>
    public const string TRACE_LISTENER_OUTPUT_FILE = Sagain.Lib.FeatureKeys.TraceListenerOutputFile;

    /// <summary>The name of <see cref="Feature.TRACE_OPTIMIZER_DECISIONS"/>.</summary>
    public const string TRACE_OPTIMIZER_DECISIONS = Sagain.Lib.FeatureKeys.TraceOptimizerDecisions;

    /// <summary>The name of <see cref="Feature.TREE_MODEL"/>.</summary>
    public const string TREE_MODEL = Sagain.Lib.FeatureKeys.TreeModel;

    /// <summary>The name of <see cref="Feature.TREE_MODEL_NAME"/>.</summary>
    public const string TREE_MODEL_NAME = Sagain.Lib.FeatureKeys.TreeModelName;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER = Sagain.Lib.FeatureKeys.UnparsedTextUriResolver;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER_CLASS"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.UnparsedTextUriResolverClass;

    /// <summary>The name of <see cref="Feature.URI_RESOLVER_CLASS"/>.</summary>
    public const string URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.UriResolverClass;

    /// <summary>The name of <see cref="Feature.USE_PI_DISABLE_OUTPUT_ESCAPING"/>.</summary>
    public const string USE_PI_DISABLE_OUTPUT_ESCAPING = Sagain.Lib.FeatureKeys.UsePiDisableOutputEscaping;

    /// <summary>The name of <see cref="Feature.USE_TYPED_VALUE_CACHE"/>.</summary>
    public const string USE_TYPED_VALUE_CACHE = Sagain.Lib.FeatureKeys.UseTypedValueCache;

    /// <summary>The name of <see cref="Feature.USE_XSI_SCHEMA_LOCATION"/>.</summary>
    public const string USE_XSI_SCHEMA_LOCATION = Sagain.Lib.FeatureKeys.UseXsiSchemaLocation;

    /// <summary>The name of <see cref="Feature.VALIDATION_COMMENTS"/>.</summary>
    public const string VALIDATION_COMMENTS = Sagain.Lib.FeatureKeys.ValidationComments;

    /// <summary>The name of <see cref="Feature.VALIDATION_WARNINGS"/>.</summary>
    public const string VALIDATION_WARNINGS = Sagain.Lib.FeatureKeys.ValidationWarnings;

    /// <summary>The name of <see cref="Feature.VERSION_WARNING"/>.</summary>
    public const string VERSION_WARNING = Sagain.Lib.FeatureKeys.VersionWarning;

    /// <summary>The name of <see cref="Feature.XINCLUDE"/>.</summary>
    public const string XINCLUDE = Sagain.Lib.FeatureKeys.Xinclude;

    /// <summary>The name of <see cref="Feature.XML_PARSER_FEATURE"/>.</summary>
    public const string XML_PARSER_FEATURE = Sagain.Lib.FeatureKeys.XmlParserFeature;

    /// <summary>The name of <see cref="Feature.XML_PARSER_PROPERTY"/>.</summary>
    public const string XML_PARSER_PROPERTY = Sagain.Lib.FeatureKeys.XmlParserProperty;

    /// <summary>The name of <see cref="Feature.XML_VERSION"/>.</summary>
    public const string XML_VERSION = Sagain.Lib.FeatureKeys.XmlVersion;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSD"/>.</summary>
    public const string XPATH_VERSION_FOR_XSD = Sagain.Lib.FeatureKeys.XpathVersionForXsd;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSLT"/>.</summary>
    public const string XPATH_VERSION_FOR_XSLT = Sagain.Lib.FeatureKeys.XpathVersionForXslt;

    /// <summary>The name of <see cref="Feature.XQUERY_ALLOW_UPDATE"/>.</summary>
    public const string XQUERY_ALLOW_UPDATE = Sagain.Lib.FeatureKeys.XqueryAllowUpdate;

    /// <summary>The name of <see cref="Feature.XQUERY_CONSTRUCTION_MODE"/>.</summary>
    public const string XQUERY_CONSTRUCTION_MODE = Sagain.Lib.FeatureKeys.XqueryConstructionMode;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_ELEMENT_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_ELEMENT_NAMESPACE = Sagain.Lib.FeatureKeys.XqueryDefaultElementNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_FUNCTION_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_FUNCTION_NAMESPACE = Sagain.Lib.FeatureKeys.XqueryDefaultFunctionNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_EMPTY_LEAST"/>.</summary>
    public const string XQUERY_EMPTY_LEAST = Sagain.Lib.FeatureKeys.XqueryEmptyLeast;

    /// <summary>The name of <see cref="Feature.XQUERY_INHERIT_NAMESPACES"/>.</summary>
    public const string XQUERY_INHERIT_NAMESPACES = Sagain.Lib.FeatureKeys.XqueryInheritNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_MULTIPLE_MODULE_IMPORTS"/>.</summary>
    public const string XQUERY_MULTIPLE_MODULE_IMPORTS = Sagain.Lib.FeatureKeys.XqueryMultipleModuleImports;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_BOUNDARY_SPACE"/>.</summary>
    public const string XQUERY_PRESERVE_BOUNDARY_SPACE = Sagain.Lib.FeatureKeys.XqueryPreserveBoundarySpace;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_NAMESPACES"/>.</summary>
    public const string XQUERY_PRESERVE_NAMESPACES = Sagain.Lib.FeatureKeys.XqueryPreserveNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_REQUIRED_CONTEXT_ITEM_TYPE"/>.</summary>
    public const string XQUERY_REQUIRED_CONTEXT_ITEM_TYPE = Sagain.Lib.FeatureKeys.XqueryRequiredContextItemType;

    /// <summary>The name of <see cref="Feature.XQUERY_SCHEMA_AWARE"/>.</summary>
    public const string XQUERY_SCHEMA_AWARE = Sagain.Lib.FeatureKeys.XquerySchemaAware;

    /// <summary>The name of <see cref="Feature.XQUERY_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XQUERY_STATIC_ERROR_LISTENER_CLASS = Sagain.Lib.FeatureKeys.XqueryStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XQUERY_VERSION"/>.</summary>
    public const string XQUERY_VERSION = Sagain.Lib.FeatureKeys.XqueryVersion;

    /// <summary>The name of <see cref="Feature.XSD_VERSION"/>.</summary>
    public const string XSD_VERSION = Sagain.Lib.FeatureKeys.XsdVersion;

    /// <summary>The name of <see cref="Feature.XSLT_ENABLE_ASSERTIONS"/>.</summary>
    public const string XSLT_ENABLE_ASSERTIONS = Sagain.Lib.FeatureKeys.XsltEnableAssertions;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_MODE"/>.</summary>
    public const string XSLT_INITIAL_MODE = Sagain.Lib.FeatureKeys.XsltInitialMode;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_TEMPLATE"/>.</summary>
    public const string XSLT_INITIAL_TEMPLATE = Sagain.Lib.FeatureKeys.XsltInitialTemplate;

    /// <summary>The name of <see cref="Feature.XSLT_SCHEMA_AWARE"/>.</summary>
    public const string XSLT_SCHEMA_AWARE = Sagain.Lib.FeatureKeys.XsltSchemaAware;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XSLT_STATIC_ERROR_LISTENER_CLASS = Sagain.Lib.FeatureKeys.XsltStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_URI_RESOLVER_CLASS"/>.</summary>
    public const string XSLT_STATIC_URI_RESOLVER_CLASS = Sagain.Lib.FeatureKeys.XsltStaticUriResolverClass;

    /// <summary>The name of <see cref="Feature.XSLT_VERSION"/>.</summary>
    public const string XSLT_VERSION = Sagain.Lib.FeatureKeys.XsltVersion;

    /// <summary>The name of <see cref="Feature.ZIP_URI_PATTERN"/>.</summary>
    public const string ZIP_URI_PATTERN = Sagain.Lib.FeatureKeys.ZipUriPattern;
#pragma warning restore CA1707, IDE1006
}
