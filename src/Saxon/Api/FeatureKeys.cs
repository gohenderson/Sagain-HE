// New in the port: SaxonCS's Saxon.Api.FeatureKeys, the names of Saxon.Lib.FeatureKeys.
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
    public const string ALLOWED_PROTOCOLS = Saxon.Lib.FeatureKeys.AllowedProtocols;

    /// <summary>The name of <see cref="Feature.ALLOW_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string ALLOW_EXTERNAL_FUNCTIONS = Saxon.Lib.FeatureKeys.AllowExternalFunctions;

    /// <summary>The name of <see cref="Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS"/>.</summary>
    public const string ALLOW_IMPLAUSIBLE_EXPRESSIONS = Saxon.Lib.FeatureKeys.AllowImplausibleExpressions;

    /// <summary>The name of <see cref="Feature.ALLOW_MULTITHREADING"/>.</summary>
    public const string ALLOW_MULTITHREADING = Saxon.Lib.FeatureKeys.AllowMultithreading;

    /// <summary>The name of <see cref="Feature.ALLOW_OLD_JAVA_URI_FORMAT"/>.</summary>
    public const string ALLOW_OLD_JAVA_URI_FORMAT = Saxon.Lib.FeatureKeys.AllowOldJavaUriFormat;

    /// <summary>The name of <see cref="Feature.ALLOW_SYNTAX_EXTENSIONS"/>.</summary>
    public const string ALLOW_SYNTAX_EXTENSIONS = Saxon.Lib.FeatureKeys.AllowSyntaxExtensions;

    /// <summary>The name of <see cref="Feature.ALLOW_UNRESOLVED_SCHEMA_COMPONENTS"/>.</summary>
    public const string ALLOW_UNRESOLVED_SCHEMA_COMPONENTS = Saxon.Lib.FeatureKeys.AllowUnresolvedSchemaComponents;

    /// <summary>The name of <see cref="Feature.ASSERTIONS_CAN_SEE_COMMENTS"/>.</summary>
    public const string ASSERTIONS_CAN_SEE_COMMENTS = Saxon.Lib.FeatureKeys.AssertionsCanSeeComments;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER"/>.</summary>
    public const string COLLATION_URI_RESOLVER = Saxon.Lib.FeatureKeys.CollationUriResolver;

    /// <summary>The name of <see cref="Feature.COLLATION_URI_RESOLVER_CLASS"/>.</summary>
    public const string COLLATION_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.CollationUriResolverClass;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER"/>.</summary>
    public const string COLLECTION_FINDER = Saxon.Lib.FeatureKeys.CollectionFinder;

    /// <summary>The name of <see cref="Feature.COLLECTION_FINDER_CLASS"/>.</summary>
    public const string COLLECTION_FINDER_CLASS = Saxon.Lib.FeatureKeys.CollectionFinderClass;

    /// <summary>The name of <see cref="Feature.COMPILE_WITH_TRACING"/>.</summary>
    public const string COMPILE_WITH_TRACING = Saxon.Lib.FeatureKeys.CompileWithTracing;

    /// <summary>The name of <see cref="Feature.CONFIGURATION"/>.</summary>
    public const string CONFIGURATION = Saxon.Lib.FeatureKeys.Configuration;

    /// <summary>The name of <see cref="Feature.CONFIGURATION_FILE"/>.</summary>
    public const string CONFIGURATION_FILE = Saxon.Lib.FeatureKeys.ConfigurationFile;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE"/>.</summary>
    public const string DEBUG_BYTE_CODE = Saxon.Lib.FeatureKeys.DebugByteCode;

    /// <summary>The name of <see cref="Feature.DEBUG_BYTE_CODE_DIR"/>.</summary>
    public const string DEBUG_BYTE_CODE_DIR = Saxon.Lib.FeatureKeys.DebugByteCodeDir;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLATION"/>.</summary>
    public const string DEFAULT_COLLATION = Saxon.Lib.FeatureKeys.DefaultCollation;

    /// <summary>The name of <see cref="Feature.DEFAULT_COLLECTION"/>.</summary>
    public const string DEFAULT_COLLECTION = Saxon.Lib.FeatureKeys.DefaultCollection;

    /// <summary>The name of <see cref="Feature.DEFAULT_COUNTRY"/>.</summary>
    public const string DEFAULT_COUNTRY = Saxon.Lib.FeatureKeys.DefaultCountry;

    /// <summary>The name of <see cref="Feature.DEFAULT_LANGUAGE"/>.</summary>
    public const string DEFAULT_LANGUAGE = Saxon.Lib.FeatureKeys.DefaultLanguage;

    /// <summary>The name of <see cref="Feature.DEFAULT_REGEX_ENGINE"/>.</summary>
    public const string DEFAULT_REGEX_ENGINE = Saxon.Lib.FeatureKeys.DefaultRegexEngine;

    /// <summary>The name of <see cref="Feature.DISABLE_XSL_EVALUATE"/>.</summary>
    public const string DISABLE_XSL_EVALUATE = Saxon.Lib.FeatureKeys.DisableXslEvaluate;

    /// <summary>The name of <see cref="Feature.DISPLAY_BYTE_CODE"/>.</summary>
    public const string DISPLAY_BYTE_CODE = Saxon.Lib.FeatureKeys.DisplayByteCode;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION"/>.</summary>
    public const string DTD_VALIDATION = Saxon.Lib.FeatureKeys.DtdValidation;

    /// <summary>The name of <see cref="Feature.DTD_VALIDATION_RECOVERABLE"/>.</summary>
    public const string DTD_VALIDATION_RECOVERABLE = Saxon.Lib.FeatureKeys.DtdValidationRecoverable;

    /// <summary>The name of <see cref="Feature.EAGER_EVALUATION"/>.</summary>
    public const string EAGER_EVALUATION = Saxon.Lib.FeatureKeys.EagerEvaluation;

    /// <summary>The name of <see cref="Feature.ENTITY_RESOLVER_CLASS"/>.</summary>
    public const string ENTITY_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.EntityResolverClass;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER = Saxon.Lib.FeatureKeys.EnvironmentVariableResolver;

    /// <summary>The name of <see cref="Feature.ENVIRONMENT_VARIABLE_RESOLVER_CLASS"/>.</summary>
    public const string ENVIRONMENT_VARIABLE_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.EnvironmentVariableResolverClass;

    /// <summary>The name of <see cref="Feature.ERROR_LISTENER_CLASS"/>.</summary>
    public const string ERROR_LISTENER_CLASS = Saxon.Lib.FeatureKeys.ErrorListenerClass;

    /// <summary>The name of <see cref="Feature.EXPAND_ATTRIBUTE_DEFAULTS"/>.</summary>
    public const string EXPAND_ATTRIBUTE_DEFAULTS = Saxon.Lib.FeatureKeys.ExpandAttributeDefaults;

    /// <summary>The name of <see cref="Feature.EXPATH_FILE_DELETE_TEMPORARY_FILES"/>.</summary>
    public const string EXPATH_FILE_DELETE_TEMPORARY_FILES = Saxon.Lib.FeatureKeys.ExpathFileDeleteTemporaryFiles;

    /// <summary>The name of <see cref="Feature.GENERATE_BYTE_CODE"/>.</summary>
    public const string GENERATE_BYTE_CODE = Saxon.Lib.FeatureKeys.GenerateByteCode;

    /// <summary>The name of <see cref="Feature.IGNORE_SAX_SOURCE_PARSER"/>.</summary>
    public const string IGNORE_SAX_SOURCE_PARSER = Saxon.Lib.FeatureKeys.IgnoreSaxSourceParser;

    /// <summary>The name of <see cref="Feature.IMPLICIT_SCHEMA_IMPORTS"/>.</summary>
    public const string IMPLICIT_SCHEMA_IMPORTS = Saxon.Lib.FeatureKeys.ImplicitSchemaImports;

    /// <summary>The name of <see cref="Feature.LAZY_CONSTRUCTION_MODE"/>.</summary>
    public const string LAZY_CONSTRUCTION_MODE = Saxon.Lib.FeatureKeys.LazyConstructionMode;

    /// <summary>The name of <see cref="Feature.LICENSE_FILE_LOCATION"/>.</summary>
    public const string LICENSE_FILE_LOCATION = Saxon.Lib.FeatureKeys.LicenseFileLocation;

    /// <summary>The name of <see cref="Feature.LINE_NUMBERING"/>.</summary>
    public const string LINE_NUMBERING = Saxon.Lib.FeatureKeys.LineNumbering;

    /// <summary>The name of <see cref="Feature.MARK_DEFAULTED_ATTRIBUTES"/>.</summary>
    public const string MARK_DEFAULTED_ATTRIBUTES = Saxon.Lib.FeatureKeys.MarkDefaultedAttributes;

    /// <summary>The name of <see cref="Feature.MAX_COMPILED_CLASSES"/>.</summary>
    public const string MAX_COMPILED_CLASSES = Saxon.Lib.FeatureKeys.MaxCompiledClasses;

    /// <summary>The name of <see cref="Feature.MESSAGE_EMITTER_CLASS"/>.</summary>
    public const string MESSAGE_EMITTER_CLASS = Saxon.Lib.FeatureKeys.MessageEmitterClass;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER"/>.</summary>
    public const string MODULE_URI_RESOLVER = Saxon.Lib.FeatureKeys.ModuleUriResolver;

    /// <summary>The name of <see cref="Feature.MODULE_URI_RESOLVER_CLASS"/>.</summary>
    public const string MODULE_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.ModuleUriResolverClass;

    /// <summary>The name of <see cref="Feature.MONITOR_HOT_SPOT_BYTE_CODE"/>.</summary>
    public const string MONITOR_HOT_SPOT_BYTE_CODE = Saxon.Lib.FeatureKeys.MonitorHotSpotByteCode;

    /// <summary>The name of <see cref="Feature.MULTIPLE_SCHEMA_IMPORTS"/>.</summary>
    public const string MULTIPLE_SCHEMA_IMPORTS = Saxon.Lib.FeatureKeys.MultipleSchemaImports;

    /// <summary>The name of <see cref="Feature.NAME_POOL"/>.</summary>
    public const string NAME_POOL = Saxon.Lib.FeatureKeys.NamePool;

    /// <summary>The name of <see cref="Feature.OCCURRENCE_LIMITS"/>.</summary>
    public const string OCCURRENCE_LIMITS = Saxon.Lib.FeatureKeys.OccurrenceLimits;

    /// <summary>The name of <see cref="Feature.OPTIMIZATION_LEVEL"/>.</summary>
    public const string OPTIMIZATION_LEVEL = Saxon.Lib.FeatureKeys.OptimizationLevel;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER"/>.</summary>
    public const string OUTPUT_URI_RESOLVER = Saxon.Lib.FeatureKeys.OutputUriResolver;

    /// <summary>The name of <see cref="Feature.OUTPUT_URI_RESOLVER_CLASS"/>.</summary>
    public const string OUTPUT_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.OutputUriResolverClass;

    /// <summary>The name of <see cref="Feature.PRE_EVALUATE_DOC_FUNCTION"/>.</summary>
    public const string PRE_EVALUATE_DOC_FUNCTION = Saxon.Lib.FeatureKeys.PreEvaluateDocFunction;

    /// <summary>The name of <see cref="Feature.RECOGNIZE_URI_QUERY_PARAMETERS"/>.</summary>
    public const string RECOGNIZE_URI_QUERY_PARAMETERS = Saxon.Lib.FeatureKeys.RecognizeUriQueryParameters;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY"/>.</summary>
    public const string RECOVERY_POLICY = Saxon.Lib.FeatureKeys.RecoveryPolicy;

    /// <summary>The name of <see cref="Feature.RECOVERY_POLICY_NAME"/>.</summary>
    public const string RECOVERY_POLICY_NAME = Saxon.Lib.FeatureKeys.RecoveryPolicyName;

    /// <summary>The name of <see cref="Feature.REGEX_BACKTRACKING_LIMIT"/>.</summary>
    public const string REGEX_BACKTRACKING_LIMIT = Saxon.Lib.FeatureKeys.RegexBacktrackingLimit;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER"/>.</summary>
    public const string RESOURCE_RESOLVER = Saxon.Lib.FeatureKeys.ResourceResolver;

    /// <summary>The name of <see cref="Feature.RESOURCE_RESOLVER_CLASS"/>.</summary>
    public const string RESOURCE_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.ResourceResolverClass;

    /// <summary>The name of <see cref="Feature.RESULT_DOCUMENT_THREADS"/>.</summary>
    public const string RESULT_DOCUMENT_THREADS = Saxon.Lib.FeatureKeys.ResultDocumentThreads;

    /// <summary>The name of <see cref="Feature.RETAIN_DTD_ATTRIBUTE_TYPES"/>.</summary>
    public const string RETAIN_DTD_ATTRIBUTE_TYPES = Saxon.Lib.FeatureKeys.RetainDtdAttributeTypes;

    /// <summary>The name of <see cref="Feature.RETAIN_NODE_FOR_DIAGNOSTICS"/>.</summary>
    public const string RETAIN_NODE_FOR_DIAGNOSTICS = Saxon.Lib.FeatureKeys.RetainNodeForDiagnostics;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER"/>.</summary>
    public const string SCHEMA_URI_RESOLVER = Saxon.Lib.FeatureKeys.SchemaUriResolver;

    /// <summary>The name of <see cref="Feature.SCHEMA_URI_RESOLVER_CLASS"/>.</summary>
    public const string SCHEMA_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.SchemaUriResolverClass;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION"/>.</summary>
    public const string SCHEMA_VALIDATION = Saxon.Lib.FeatureKeys.SchemaValidation;

    /// <summary>The name of <see cref="Feature.SCHEMA_VALIDATION_MODE"/>.</summary>
    public const string SCHEMA_VALIDATION_MODE = Saxon.Lib.FeatureKeys.SchemaValidationMode;

    /// <summary>The name of <see cref="Feature.SERIALIZER_FACTORY_CLASS"/>.</summary>
    public const string SERIALIZER_FACTORY_CLASS = Saxon.Lib.FeatureKeys.SerializerFactoryClass;

    /// <summary>The name of <see cref="Feature.SOURCE_PARSER_CLASS"/>.</summary>
    public const string SOURCE_PARSER_CLASS = Saxon.Lib.FeatureKeys.SourceParserClass;

    /// <summary>The name of <see cref="Feature.SOURCE_RESOLVER_CLASS"/>.</summary>
    public const string SOURCE_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.SourceResolverClass;

    /// <summary>The name of <see cref="Feature.STABLE_COLLECTION_URI"/>.</summary>
    public const string STABLE_COLLECTION_URI = Saxon.Lib.FeatureKeys.StableCollectionUri;

    /// <summary>The name of <see cref="Feature.STABLE_UNPARSED_TEXT"/>.</summary>
    public const string STABLE_UNPARSED_TEXT = Saxon.Lib.FeatureKeys.StableUnparsedText;

    /// <summary>The name of <see cref="Feature.STANDARD_ERROR_OUTPUT_FILE"/>.</summary>
    public const string STANDARD_ERROR_OUTPUT_FILE = Saxon.Lib.FeatureKeys.StandardErrorOutputFile;

    /// <summary>The name of <see cref="Feature.STREAMABILITY"/>.</summary>
    public const string STREAMABILITY = Saxon.Lib.FeatureKeys.Streamability;

    /// <summary>The name of <see cref="Feature.STREAMING_FALLBACK"/>.</summary>
    public const string STREAMING_FALLBACK = Saxon.Lib.FeatureKeys.StreamingFallback;

    /// <summary>The name of <see cref="Feature.STRICT_STREAMABILITY"/>.</summary>
    public const string STRICT_STREAMABILITY = Saxon.Lib.FeatureKeys.StrictStreamability;

    /// <summary>The name of <see cref="Feature.STRIP_WHITESPACE"/>.</summary>
    public const string STRIP_WHITESPACE = Saxon.Lib.FeatureKeys.StripWhitespace;

    /// <summary>The name of <see cref="Feature.STYLE_PARSER_CLASS"/>.</summary>
    public const string STYLE_PARSER_CLASS = Saxon.Lib.FeatureKeys.StyleParserClass;

    /// <summary>The name of <see cref="Feature.SUPPRESS_EVALUATION_EXPIRY_WARNING"/>.</summary>
    public const string SUPPRESS_EVALUATION_EXPIRY_WARNING = Saxon.Lib.FeatureKeys.SuppressEvaluationExpiryWarning;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XPATH_WARNINGS"/>.</summary>
    public const string SUPPRESS_XPATH_WARNINGS = Saxon.Lib.FeatureKeys.SuppressXpathWarnings;

    /// <summary>The name of <see cref="Feature.SUPPRESS_XSLT_NAMESPACE_CHECK"/>.</summary>
    public const string SUPPRESS_XSLT_NAMESPACE_CHECK = Saxon.Lib.FeatureKeys.SuppressXsltNamespaceCheck;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_COMPILING_TYPES"/>.</summary>
    public const string THRESHOLD_FOR_COMPILING_TYPES = Saxon.Lib.FeatureKeys.ThresholdForCompilingTypes;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_FUNCTION_INLINING"/>.</summary>
    public const string THRESHOLD_FOR_FUNCTION_INLINING = Saxon.Lib.FeatureKeys.ThresholdForFunctionInlining;

    /// <summary>The name of <see cref="Feature.THRESHOLD_FOR_HOTSPOT_BYTE_CODE"/>.</summary>
    public const string THRESHOLD_FOR_HOTSPOT_BYTE_CODE = Saxon.Lib.FeatureKeys.ThresholdForHotspotByteCode;

    /// <summary>The name of <see cref="Feature.TIMING"/>.</summary>
    public const string TIMING = Saxon.Lib.FeatureKeys.Timing;

    /// <summary>The name of <see cref="Feature.TRACE_EXTERNAL_FUNCTIONS"/>.</summary>
    public const string TRACE_EXTERNAL_FUNCTIONS = Saxon.Lib.FeatureKeys.TraceExternalFunctions;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER"/>.</summary>
    public const string TRACE_LISTENER = Saxon.Lib.FeatureKeys.TraceListener;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_CLASS"/>.</summary>
    public const string TRACE_LISTENER_CLASS = Saxon.Lib.FeatureKeys.TraceListenerClass;

    /// <summary>The name of <see cref="Feature.TRACE_LISTENER_OUTPUT_FILE"/>.</summary>
    public const string TRACE_LISTENER_OUTPUT_FILE = Saxon.Lib.FeatureKeys.TraceListenerOutputFile;

    /// <summary>The name of <see cref="Feature.TRACE_OPTIMIZER_DECISIONS"/>.</summary>
    public const string TRACE_OPTIMIZER_DECISIONS = Saxon.Lib.FeatureKeys.TraceOptimizerDecisions;

    /// <summary>The name of <see cref="Feature.TREE_MODEL"/>.</summary>
    public const string TREE_MODEL = Saxon.Lib.FeatureKeys.TreeModel;

    /// <summary>The name of <see cref="Feature.TREE_MODEL_NAME"/>.</summary>
    public const string TREE_MODEL_NAME = Saxon.Lib.FeatureKeys.TreeModelName;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER = Saxon.Lib.FeatureKeys.UnparsedTextUriResolver;

    /// <summary>The name of <see cref="Feature.UNPARSED_TEXT_URI_RESOLVER_CLASS"/>.</summary>
    public const string UNPARSED_TEXT_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.UnparsedTextUriResolverClass;

    /// <summary>The name of <see cref="Feature.URI_RESOLVER_CLASS"/>.</summary>
    public const string URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.UriResolverClass;

    /// <summary>The name of <see cref="Feature.USE_PI_DISABLE_OUTPUT_ESCAPING"/>.</summary>
    public const string USE_PI_DISABLE_OUTPUT_ESCAPING = Saxon.Lib.FeatureKeys.UsePiDisableOutputEscaping;

    /// <summary>The name of <see cref="Feature.USE_TYPED_VALUE_CACHE"/>.</summary>
    public const string USE_TYPED_VALUE_CACHE = Saxon.Lib.FeatureKeys.UseTypedValueCache;

    /// <summary>The name of <see cref="Feature.USE_XSI_SCHEMA_LOCATION"/>.</summary>
    public const string USE_XSI_SCHEMA_LOCATION = Saxon.Lib.FeatureKeys.UseXsiSchemaLocation;

    /// <summary>The name of <see cref="Feature.VALIDATION_COMMENTS"/>.</summary>
    public const string VALIDATION_COMMENTS = Saxon.Lib.FeatureKeys.ValidationComments;

    /// <summary>The name of <see cref="Feature.VALIDATION_WARNINGS"/>.</summary>
    public const string VALIDATION_WARNINGS = Saxon.Lib.FeatureKeys.ValidationWarnings;

    /// <summary>The name of <see cref="Feature.VERSION_WARNING"/>.</summary>
    public const string VERSION_WARNING = Saxon.Lib.FeatureKeys.VersionWarning;

    /// <summary>The name of <see cref="Feature.XINCLUDE"/>.</summary>
    public const string XINCLUDE = Saxon.Lib.FeatureKeys.Xinclude;

    /// <summary>The name of <see cref="Feature.XML_PARSER_FEATURE"/>.</summary>
    public const string XML_PARSER_FEATURE = Saxon.Lib.FeatureKeys.XmlParserFeature;

    /// <summary>The name of <see cref="Feature.XML_PARSER_PROPERTY"/>.</summary>
    public const string XML_PARSER_PROPERTY = Saxon.Lib.FeatureKeys.XmlParserProperty;

    /// <summary>The name of <see cref="Feature.XML_VERSION"/>.</summary>
    public const string XML_VERSION = Saxon.Lib.FeatureKeys.XmlVersion;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSD"/>.</summary>
    public const string XPATH_VERSION_FOR_XSD = Saxon.Lib.FeatureKeys.XpathVersionForXsd;

    /// <summary>The name of <see cref="Feature.XPATH_VERSION_FOR_XSLT"/>.</summary>
    public const string XPATH_VERSION_FOR_XSLT = Saxon.Lib.FeatureKeys.XpathVersionForXslt;

    /// <summary>The name of <see cref="Feature.XQUERY_ALLOW_UPDATE"/>.</summary>
    public const string XQUERY_ALLOW_UPDATE = Saxon.Lib.FeatureKeys.XqueryAllowUpdate;

    /// <summary>The name of <see cref="Feature.XQUERY_CONSTRUCTION_MODE"/>.</summary>
    public const string XQUERY_CONSTRUCTION_MODE = Saxon.Lib.FeatureKeys.XqueryConstructionMode;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_ELEMENT_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_ELEMENT_NAMESPACE = Saxon.Lib.FeatureKeys.XqueryDefaultElementNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_DEFAULT_FUNCTION_NAMESPACE"/>.</summary>
    public const string XQUERY_DEFAULT_FUNCTION_NAMESPACE = Saxon.Lib.FeatureKeys.XqueryDefaultFunctionNamespace;

    /// <summary>The name of <see cref="Feature.XQUERY_EMPTY_LEAST"/>.</summary>
    public const string XQUERY_EMPTY_LEAST = Saxon.Lib.FeatureKeys.XqueryEmptyLeast;

    /// <summary>The name of <see cref="Feature.XQUERY_INHERIT_NAMESPACES"/>.</summary>
    public const string XQUERY_INHERIT_NAMESPACES = Saxon.Lib.FeatureKeys.XqueryInheritNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_MULTIPLE_MODULE_IMPORTS"/>.</summary>
    public const string XQUERY_MULTIPLE_MODULE_IMPORTS = Saxon.Lib.FeatureKeys.XqueryMultipleModuleImports;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_BOUNDARY_SPACE"/>.</summary>
    public const string XQUERY_PRESERVE_BOUNDARY_SPACE = Saxon.Lib.FeatureKeys.XqueryPreserveBoundarySpace;

    /// <summary>The name of <see cref="Feature.XQUERY_PRESERVE_NAMESPACES"/>.</summary>
    public const string XQUERY_PRESERVE_NAMESPACES = Saxon.Lib.FeatureKeys.XqueryPreserveNamespaces;

    /// <summary>The name of <see cref="Feature.XQUERY_REQUIRED_CONTEXT_ITEM_TYPE"/>.</summary>
    public const string XQUERY_REQUIRED_CONTEXT_ITEM_TYPE = Saxon.Lib.FeatureKeys.XqueryRequiredContextItemType;

    /// <summary>The name of <see cref="Feature.XQUERY_SCHEMA_AWARE"/>.</summary>
    public const string XQUERY_SCHEMA_AWARE = Saxon.Lib.FeatureKeys.XquerySchemaAware;

    /// <summary>The name of <see cref="Feature.XQUERY_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XQUERY_STATIC_ERROR_LISTENER_CLASS = Saxon.Lib.FeatureKeys.XqueryStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XQUERY_VERSION"/>.</summary>
    public const string XQUERY_VERSION = Saxon.Lib.FeatureKeys.XqueryVersion;

    /// <summary>The name of <see cref="Feature.XSD_VERSION"/>.</summary>
    public const string XSD_VERSION = Saxon.Lib.FeatureKeys.XsdVersion;

    /// <summary>The name of <see cref="Feature.XSLT_ENABLE_ASSERTIONS"/>.</summary>
    public const string XSLT_ENABLE_ASSERTIONS = Saxon.Lib.FeatureKeys.XsltEnableAssertions;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_MODE"/>.</summary>
    public const string XSLT_INITIAL_MODE = Saxon.Lib.FeatureKeys.XsltInitialMode;

    /// <summary>The name of <see cref="Feature.XSLT_INITIAL_TEMPLATE"/>.</summary>
    public const string XSLT_INITIAL_TEMPLATE = Saxon.Lib.FeatureKeys.XsltInitialTemplate;

    /// <summary>The name of <see cref="Feature.XSLT_SCHEMA_AWARE"/>.</summary>
    public const string XSLT_SCHEMA_AWARE = Saxon.Lib.FeatureKeys.XsltSchemaAware;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_ERROR_LISTENER_CLASS"/>.</summary>
    public const string XSLT_STATIC_ERROR_LISTENER_CLASS = Saxon.Lib.FeatureKeys.XsltStaticErrorListenerClass;

    /// <summary>The name of <see cref="Feature.XSLT_STATIC_URI_RESOLVER_CLASS"/>.</summary>
    public const string XSLT_STATIC_URI_RESOLVER_CLASS = Saxon.Lib.FeatureKeys.XsltStaticUriResolverClass;

    /// <summary>The name of <see cref="Feature.XSLT_VERSION"/>.</summary>
    public const string XSLT_VERSION = Saxon.Lib.FeatureKeys.XsltVersion;

    /// <summary>The name of <see cref="Feature.ZIP_URI_PATTERN"/>.</summary>
    public const string ZIP_URI_PATTERN = Saxon.Lib.FeatureKeys.ZipUriPattern;
#pragma warning restore CA1707, IDE1006
}
