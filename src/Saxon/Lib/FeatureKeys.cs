// Ported from net/sf/saxon/lib/FeatureKeys.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>
/// The names (URIs) of the configuration features, as strings. (Java <c>FeatureKeys</c>.)
/// </summary>
public static class FeatureKeys
{
    /// <summary>FeatureKeys defines a set of constants, representing the names of Saxon configuration options which can be supplied to the Saxon implementations of the JAXP interfaces TransformerFactory, SchemaFactory, Validator, and ValidationHandler, and to other interfaces such as the s9api {@link net.sf.saxon.s9api.Processor} / public abstract class FeatureKeys { /** ALLOW_EXTERNAL_FUNCTIONS has rather wider effect than the name might suggest.</summary>
    public const string AllowExternalFunctions = "http://saxon.sf.net/feature/allow-external-functions";

    /// <summary>ALLOW_MULTITHREADING determines whether multi-threading is allowed.</summary>
    public const string AllowMultithreading = "http://saxon.sf.net/feature/allow-multithreading";

    /// <summary>ALLOW_OLD_JAVA_URI_FORMAT determines whether extension function calls to dynamically-loaded Java extension functions may use the URI format supported in older Saxon releases.</summary>
    public const string AllowOldJavaUriFormat = "http://saxon.sf.net/feature/allow-old-java-uri-format";

    /// <summary>This flag must be set to enable use of extensions to XPath, XQuery and XSLT syntax that go beyond what is allowed by the extensibility mechanisms in the spec.</summary>
    public const string AllowSyntaxExtensions = "http://saxon.sf.net/feature/allowSyntaxExtensions";

    /// <summary>ASSERTIONS_CAN_SEE_COMMENTS determines whether comment and processing instructions in a document being validated are visible to assertions in an XSD 1.1 schema.</summary>
    public const string AssertionsCanSeeComments = "http://saxon.sf.net/feature/assertionsCanSeeComments";

    /// <summary>The supplied CollationURIResolver is used to process any collation URIs found in the query or stylesheet, returning an object of class {@link net.sf.saxon.lib.StringCollator} that implements the requested collation.</summary>
    public const string CollationUriResolver = "http://saxon.sf.net/feature/collation-uri-resolver";

    /// <summary>The supplied class is instantiated and the resulting instance is used as the value of the {@link net.sf.saxon.lib.FeatureKeys#COLLATION_URI_RESOLVER} property.</summary>
    public const string CollationUriResolverClass = "http://saxon.sf.net/feature/collation-uri-resolver-class";

    /// <summary>The supplied CollectionFinder is used to retrieve a {@link net.sf.saxon.lib.ResourceCollection} object given by any URI defined in calls to the collection() or the uri-collection() function.</summary>
    public const string CollectionFinder = "http://saxon.sf.net/feature/collection-finder";

    /// <summary>The supplied class is instantiated and the resulting instance is used as the value of the {@link net.sf.saxon.lib.FeatureKeys#COLLECTION_FINDER} property.</summary>
    public const string CollectionFinderClass = "http://saxon.sf.net/feature/collection-finder-class";

    /// <summary>If run-time tracing of stylesheet or query execution is required, then the code must be compiled with tracing enabled.</summary>
    public const string CompileWithTracing = "http://saxon.sf.net/feature/compile-with-tracing";

    /// <summary>This attribute cannot be set on the {@link net.sf.saxon.Configuration} itself, but it can be set on various JAXP factory objects such as a TransformerFactory or DocumentBuilderFactory, to ensure that several such factories use the same Configuration.</summary>
    public const string Configuration = "http://saxon.sf.net/feature/configuration";

    /// <summary>Defines a configuration file to be applied to the configuration.</summary>
    public const string ConfigurationFile = "http://saxon.sf.net/feature/configuration-file";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string DebugByteCode = "http://saxon.sf.net/feature/debugByteCode";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string DebugByteCodeDir = "http://saxon.sf.net/feature/debugByteCodeDir";

    /// <summary>This option determines the collation that is used for comparing strings when no explicit collation is requested.</summary>
    public const string DefaultCollation = "http://saxon.sf.net/feature/defaultCollation";

    /// <summary>This determines the collection that is used when the fn:collection() function is called with no arguments; the effect is the same as if it were called passing the URI that is the value of this configuration property.</summary>
    public const string DefaultCollection = "http://saxon.sf.net/feature/defaultCollection";

    /// <summary>This determines the country that is used by format-date() and similar functions if no country code is supplied explicitly.</summary>
    public const string DefaultCountry = "http://saxon.sf.net/feature/defaultCountry";

    /// <summary>This option determines the language that is used by format-date(), xsl:number and similar constructs if no language code is supplied explicitly.</summary>
    public const string DefaultLanguage = "http://saxon.sf.net/feature/defaultLanguage";

    /// <summary>Determines which regular expression engine should be used for evaluating regular expressions occuring in constructs such as fn:matches(), fn:replace, and xsl:analyze-string, and also in the pattern facet of a schema.</summary>
    public const string DefaultRegexEngine = "http://saxon.sf.net/feature/defaultRegexEngine";

    /// <summary>This option disables the xsl:evaluate instruction.</summary>
    public const string DisableXslEvaluate = "http://saxon.sf.net/feature/disableXslEvaluate";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string DisplayByteCode = "http://saxon.sf.net/feature/displayByteCode";

    /// <summary>If true, the XML parser is requested to perform validation of source documents against their DTD. Default is false.</summary>
    public const string DtdValidation = "http://saxon.sf.net/feature/validation";

    /// <summary>This option determines whether DTD validation failures should be treated as recoverable.</summary>
    public const string DtdValidationRecoverable = "http://saxon.sf.net/feature/dtd-validation-recoverable";

    /// <summary>Forces Saxon to do eager evaluation of expressions in contexts where normally it would do lazy evaluation, for example when evaluating variables and function results.</summary>
    public const string EagerEvaluation = "http://saxon.sf.net/feature/eagerEvaluation";

    /// <summary>The supplied class is instantiated and the resulting EntityResolver is used whenever Saxon itself creates an XMLReader for parsing source documents.</summary>
    public const string EntityResolverClass = "http://saxon.sf.net/feature/entityResolverClass";

    /// <summary>Setting the ENVIRONMENT_VARIABLE_RESOLVER causes the supplied object to be registered as the environment variable resolver for the Configuration.</summary>
    public const string EnvironmentVariableResolver = "http://saxon.sf.net/feature/environmentVariableResolver";

    /// <summary>Setting ENVIRONMENT_VARIABLE_RESOLVER_CLASS causes an instance of the supplied class to be created, and registered as the environment variable resolver for the Configuration.</summary>
    public const string EnvironmentVariableResolverClass = "http://saxon.sf.net/feature/environmentVariableResolverClass";

    /// <summary>ERROR_LISTENER_CLASS is the name of the class used to implement the JAXP ErrorListener.</summary>
    public const string ErrorListenerClass = "http://saxon.sf.net/feature/errorListenerClass";

    /// <summary>EXPAND_ATTRIBUTE_DEFAULTS determines whether fixed and default values defined in a schema or DTD will be expanded (both on input and on output documents, if validation is requested).</summary>
    public const string ExpandAttributeDefaults = "http://saxon.sf.net/feature/expandAttributeDefaults";

    /// <summary>EXPATH_FILE_DELETE_TEMPORARY_FILES determines whether temporary files and directories created in the EXPath File module should be automatically deleted on closure of the JVM. The default value is false, to align with the standard.</summary>
    public const string ExpathFileDeleteTemporaryFiles = "http://saxon.sf.net/feature/expathFileDeleteTemporaryFiles";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string GenerateByteCode = "http://saxon.sf.net/feature/generateByteCode";

    /// <summary>If this option is set to true, then when a SAXSource is supplied as the input to an XSLT transformation, Saxon will ignore the XMLReader supplied in the SAXSource (in fact, it will modify the supplied SAXSource setting the XMLReader to null) and use an XMLReader created using the value of the SOURCE_PARSER_CLASS option in preference.</summary>
    public const string IgnoreSaxSourceParser = "http://saxon.sf.net/feature/ignoreSAXSourceParser";

    /// <summary>IMPLICIT_SCHEMA_IMPORTS allows reference to schema components without an xs:import for the relevant namespace being present in the containing schema document.</summary>
    public const string ImplicitSchemaImports = "http://saxon.sf.net/feature/implicitSchemaImports";

    /// <summary>Obsolete and ignored from Saxon 9.8.</summary>
    public const string LazyConstructionMode = "http://saxon.sf.net/feature/lazyConstructionMode";

    /// <summary>LICENSE_FILE_LOCATION holds the filename in which the Saxon license file is held.</summary>
    public const string LicenseFileLocation = "http://saxon.sf.net/feature/licenseFileLocation";

    /// <summary>Default is false.</summary>
    public const string LineNumbering = "http://saxon.sf.net/feature/linenumbering";

    /// <summary>Setting the MARK_DEFAULTED_ATTRIBUTES option causes Saxon to retain details of attributes that were notified by the XML parser as being defaulted (that is, the attribute was not present in the instance document but was defined by a default value in a DTD or schema).</summary>
    public const string MarkDefaultedAttributes = "http://saxon.sf.net/feature/markDefaultedAttributes";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string MaxCompiledClasses = "http://saxon.sf.net/feature/maxCompiledClasses";

    /// <summary>From Saxon 11.1, this option has no effect.</summary>
    public const string MessageEmitterClass = "http://saxon.sf.net/feature/messageEmitterClass";

    /// <summary>Affects XQuery only.</summary>
    public const string ModuleUriResolver = "http://saxon.sf.net/feature/moduleURIResolver";

    /// <summary>Affects XQuery only.</summary>
    public const string ModuleUriResolverClass = "http://saxon.sf.net/feature/moduleURIResolverClass";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string MonitorHotSpotByteCode = "http://saxon.sf.net/feature/monitorHotSpotByteCode";

    /// <summary>Affects schema construction (whether for standalone validation, or in the context of XSLT or XQuery).</summary>
    public const string MultipleSchemaImports = "http://saxon.sf.net/feature/multipleSchemaImports";

    /// <summary>Indicates that the supplied NamePool should be used as the target (run-time) NamePool by all stylesheets compiled (using newTemplates()) after this call on setAttribute.</summary>
    public const string NamePool = "http://saxon.sf.net/feature/namePool";

    /// <summary>OCCURRENCE_LIMITS determines the largest values of minOccurs and maxOccurs that can be accommodated when compiling an "expanded" finite state machine to represent an XSD content model grammar.</summary>
    public const string OccurrenceLimits = "http://saxon.sf.net/feature/occurrenceLimits";

    /// <summary>Allows individual optimizations to be enabled or disabled selectively.</summary>
    public const string OptimizationLevel = "http://saxon.sf.net/feature/optimizationLevel";

    /// <summary>The supplied OutputURIResolver will be used to resolve URIs of secondary result documents selected in the href attribute of the XSLT xsl:result-document instruction.</summary>
    public const string OutputUriResolver = "http://saxon.sf.net/feature/outputURIResolver";

    /// <summary>The supplied class will be instantiated, and the resulting OutputURIResolver will be used to resolve URIs of secondary result documents selected in the href attribute of the XSLT xsl:result-document instruction.</summary>
    public const string OutputUriResolverClass = "http://saxon.sf.net/feature/outputURIResolverClass";

    /// <summary>If true, calls on the doc() and document() functions, if their arguments are known at compile time, will be evaluated at compile time, and the resulting document will be stored as part of the Saxon {@link net.sf.saxon.Configuration} and shared by all queries and transformations running within that Configuration.</summary>
    public const string PreEvaluateDocFunction = "http://saxon.sf.net/feature/preEvaluateDocFunction";

    /// <summary>True if the doc() or document() are to recognize query parameters included in the URI (for example, ?validation=strict).</summary>
    public const string RecognizeUriQueryParameters = "http://saxon.sf.net/feature/recognize-uri-query-parameters";

    /// <summary>At one time this property controlled how recoverable errors were handled (fatal error, warning, or ignored).</summary>
    public const string RecoveryPolicy = "http://saxon.sf.net/feature/recoveryPolicy";

    /// <summary>At one time this property controlled how recoverable errors were handled (fatal error, warning, or ignored).</summary>
    public const string RecoveryPolicyName = "http://saxon.sf.net/feature/recoveryPolicyName";

    /// <summary>Indicates the maximum number of threads to be used for processing xsl:result-document instructions in parallel.</summary>
    public const string ResultDocumentThreads = "http://saxon.sf.net/feature/resultDocumentThreads";

    /// <summary>If set to true, indicates that when input is obtained from a SAX parser, the DTD-based attribute type notified by the XML parser should be used to set the type annotation of the resulting node: for example a DTD type of NMTOKENS results in a type annotation of xs:NMTOKENS. This option is retained for backwards compatibility (at some time in the past, it was the default), but is deprecated.</summary>
    public const string RetainDtdAttributeTypes = "http://saxon.sf.net/feature/retain-dtd-attribute-types";

    /// <summary>The supplied SchemaURIResolver will be used to resolve URIs of schema documents referenced in xsl:import-schema declarations in XSLT, import schema in XQuery, references from one schema document to another using xs:include or xs:import, and references from an instance document to a schema using xsi:schemaLocation.</summary>
    public const string SchemaUriResolver = "http://saxon.sf.net/feature/schemaURIResolver";

    /// <summary>The name of a class that implements the interface SchemaURIResolver; this class will be instantiated and the resulting instance will be used as the value of the {@link net.sf.saxon.lib.FeatureKeys#SCHEMA_URI_RESOLVER} property.</summary>
    public const string SchemaUriResolverClass = "http://saxon.sf.net/feature/schemaURIResolverClass";

    /// <summary>Indicates whether and how schema validation should be applied to source documents.</summary>
    public const string SchemaValidation = "http://saxon.sf.net/feature/schema-validation";

    /// <summary>Indicates whether and how schema validation should be applied to source documents.</summary>
    public const string SchemaValidationMode = "http://saxon.sf.net/feature/schema-validation-mode";

    /// <summary>The class will be instantiated and the resulting SerializerFactory will be used to create the serialization pipeline for XSLT and XQuery results.</summary>
    public const string SerializerFactoryClass = "http://saxon.sf.net/feature/serializerFactoryClass";

    /// <summary>XML parser used for source documents.</summary>
    public const string SourceParserClass = "http://saxon.sf.net/feature/sourceParserClass";

    /// <summary>On interfaces that allow an org.xml.sax.Source to be supplied, if a kind of Source is provided that Saxon does not recognize, it will be passed to the user-supplied SourceResolver, which has the opportunity to convert it to a kind of Source that Saxon does recognize.</summary>
    public const string SourceResolverClass = "http://saxon.sf.net/feature/sourceResolverClass";

    /// <summary>STABLE_COLLECTION_URI, if set, indicates that collections returned by the fn:collection() and fn:uri-collection() functions should be stable, that is, repeated calls on these functions with the same collection URI (within the scope of a single query or transformation) should return identical results.</summary>
    public const string StableCollectionUri = "http://saxon.sf.net/feature/stableCollectionUri";

    /// <summary>STABLE_UNPARSED_TEXT, if set, indicates that the results returned by repeated calls of unparsed-text(), unparsed-text-lines(), and unparsed-text-available() are consistent: calling these functions twice during the evaluation of a stylesheet or query will return the same results.</summary>
    public const string StableUnparsedText = "http://saxon.sf.net/feature/stableUnparsedText";

    /// <summary>STANDARD_ERROR_OUTPUT_FILE is the name of a file to which Saxon will redirect output that would otherwise go to the operating system standard error stream (System.err).</summary>
    public const string StandardErrorOutputFile = "http://saxon.sf.net/feature/standardErrorOutputFile";

    /// <summary>The STREAMABILITY option can be used to disable streaming.</summary>
    public const string Streamability = "http://saxon.sf.net/feature/streamability";

    /// <summary>Causes the XSLT processor to verify that constructs that are declared streamable are in fact "guaranteed streamable" according to the W3C rules.</summary>
    public const string StrictStreamability = "http://saxon.sf.net/feature/strictStreamability";

    /// <summary>If the STREAMING_FALLBACK option is set, then constructs for which streaming is requested (such as templates in a streaming mode, the xsl:source-document instruction with attribute streamable="yes", and streamable accumulators) will be executed in non-streaming mode if the code is not actually streamable.</summary>
    public const string StreamingFallback = "http://saxon.sf.net/feature/streamingFallback";

    /// <summary>Indicates whether all whitespace, no whitespace, or whitespace in elements defined in a DTD or schema as having element-only content should be stripped from source documents.</summary>
    public const string StripWhitespace = "http://saxon.sf.net/feature/strip-whitespace";

    /// <summary>XML parser used for stylesheets and schema documents.</summary>
    public const string StyleParserClass = "http://saxon.sf.net/feature/styleParserClass";

    /// <summary>This is set to true to suppress the warning otherwise issued by command-line interfaces indicating that an evaluation license is in use and is due to expire in a set number of days.</summary>
    public const string SuppressEvaluationExpiryWarning = "http://saxon.sf.net/feature/suppressEvaluationExpiryWarning";

    /// <summary>Suppresses all warnings issued by the XPath and XQuery parsers.</summary>
    public const string SuppressXpathWarnings = "http://saxon.sf.net/feature/suppressXPathWarnings";

    /// <summary>This is set to true to suppress the warning when there is no commonality between the namespaces used in stylesheet match patterns and the namespaces used in the source document.</summary>
    public const string SuppressXsltNamespaceCheck = "http://saxon.sf.net/feature/suppressXsltNamespaceCheck";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string ThresholdForCompilingTypes = "http://saxon.sf.net/feature/thresholdForCompilingTypes";

    /// <summary>This is set to true to cause basic timing and tracing information to be output to the registered {@link net.sf.saxon.lib.Logger}, which by default writes to the standard error output stream.</summary>
    public const string Timing = "http://saxon.sf.net/feature/timing";

    /// <summary>If this option is set, Saxon will output progress information about its attempts to locate and disambiguate references to functions.</summary>
    public const string TraceExternalFunctions = "http://saxon.sf.net/feature/trace-external-functions";

    /// <summary>The TraceListener will be notified of significant events occurring during a query or transformation, for tracing or debugging purposes.</summary>
    public const string TraceListener = "http://saxon.sf.net/feature/traceListener";

    /// <summary>The class will be instantiated once for each query or transformation, and the resulting TraceListener will be notified of significant events occurring during that query or transformation, for tracing or debugging purposes.</summary>
    public const string TraceListenerClass = "http://saxon.sf.net/feature/traceListenerClass";

    /// <summary>When trace listening is switched on (for example by using -T on the command line), this file will be supplied to the trace listener to use as the output destination.</summary>
    public const string TraceListenerOutputFile = "http://saxon.sf.net/feature/traceListenerOutputFile";

    /// <summary>If this option is set, Saxon will output (to the standard error output) detailed information about the rewrites to the expression tree made by the optimizer.</summary>
    public const string TraceOptimizerDecisions = "http://saxon.sf.net/feature/trace-optimizer-decisions";

    /// <summary>Selects an implementation of the Saxon tree model.</summary>
    public const string TreeModel = "http://saxon.sf.net/feature/treeModel";

    /// <summary>Selects an implementation of the Saxon tree model.</summary>
    public const string TreeModelName = "http://saxon.sf.net/feature/treeModelName";

    /// <summary>The supplied UnparsedTextURIResolver will be used to resolve (dereference) all URIs specified in calls to the unparsed-text(), unparsed-text-lines(), and unparsed-text-available() functions.</summary>
    public const string UnparsedTextUriResolver = "http://saxon.sf.net/feature/unparsedTextURIResolver";

    /// <summary>An instance of the specified UnparsedTextURIResolver class will be created, and used to resolve (dereference) all URIs specified in calls to the unparsed-text(), unparsed-text-lines(), and unparsed-text-available() functions.</summary>
    public const string UnparsedTextUriResolverClass = "http://saxon.sf.net/feature/unparsedTextURIResolverClass";

    /// <summary>An instance of the specified URIResolver class will be created, and used to resolve (dereference) all URIs specified in calls to the doc() and document() functions, as well as URIs used in xsl:include and xsl:import and location hints for XQuery modules and XSD schema documents.</summary>
    public const string UriResolverClass = "http://saxon.sf.net/feature/uriResolverClass";

    /// <summary>This option determines whether a TransformerHandler created with this TransformerFactory or Configuration recognizes the JAXP-defined processing instructions Result.PI_DISABLE_OUTPUT_ESCAPING and Result.PI_ENABLE_OUTPUT_ESCAPING in the input stream as instructions to disable or to re-enable output escaping.</summary>
    public const string UsePiDisableOutputEscaping = "http://saxon.sf.net/feature/use-pi-disable-output-escaping";

    /// <summary>This option is relevant only when the TinyTree is used; it determines whether (for a validated document) a cache will be maintained containing the typed values of nodes.</summary>
    public const string UseTypedValueCache = "http://saxon.sf.net/feature/use-typed-value-cache";

    /// <summary>This option determines whether or not to use the xsi:schemaLocation and xsi:noNamespaceSchemaLocation attributes in an instance document to locate a schema for validation.</summary>
    public const string UseXsiSchemaLocation = "http://saxon.sf.net/feature/useXsiSchemaLocation";

    /// <summary>This option determines whether non-fatal validation errors in XQuery or XSLT result documents should result in comments being inserted into the result tree.</summary>
    public const string ValidationComments = "http://saxon.sf.net/feature/validation-comments";

    /// <summary>This option indicates (if true) that errors occuring while validating a final result tree are not to be treated as fatal.</summary>
    public const string ValidationWarnings = "http://saxon.sf.net/feature/validation-warnings";

    /// <summary>Indicates whether a warning message should be notified (to the ErrorListener) if running Saxon against an XSLT stylesheet that specifies version="1.0". From Saxon 9.8, the warning is no longer output (since XSLT 3.0 does not require it), so this option is ignored.</summary>
    public const string VersionWarning = "http://saxon.sf.net/feature/version-warning";

    /// <summary>Indicates whether XML documents should have any XInclude directives expanded.</summary>
    public const string Xinclude = "http://saxon.sf.net/feature/xinclude-aware";

    /// <summary>This determines the XML version used by the Configuration.</summary>
    public const string XmlVersion = "http://saxon.sf.net/feature/xml-version";

    /// <summary>Sets the value of a parser feature flag.</summary>
    public const string XmlParserFeature = "http://saxon.sf.net/feature/parserFeature?uri=";

    /// <summary>Sets the value of a parser property flag.</summary>
    public const string XmlParserProperty = "http://saxon.sf.net/feature/parserProperty?uri=";

    /// <summary>Determines whether XQuery Update syntax is accepted.</summary>
    public const string XqueryAllowUpdate = "http://saxon.sf.net/feature/xqueryAllowUpdate";

    /// <summary>This option defines the default value of the construction mode in the XQuery static context (overridable in the query prolog).</summary>
    public const string XqueryConstructionMode = "http://saxon.sf.net/feature/xqueryConstructionMode";

    /// <summary>This property defines the default namespace for elements and types that are not qualified by a namespace prefix.</summary>
    public const string XqueryDefaultElementNamespace = "http://saxon.sf.net/feature/xqueryDefaultElementNamespace";

    /// <summary>This property defines the default namespace for function names that are not qualified by a namespace prefix.</summary>
    public const string XqueryDefaultFunctionNamespace = "http://saxon.sf.net/feature/xqueryDefaultFunctionNamespace";

    /// <summary>This property defines how the empty sequence is handled in XQuery sorting (the "order by" clause).</summary>
    public const string XqueryEmptyLeast = "http://saxon.sf.net/feature/xqueryEmptyLeast";

    /// <summary>This property defines the default value of the inherit-namespaces property in the XQuery static context.</summary>
    public const string XqueryInheritNamespaces = "http://saxon.sf.net/feature/xqueryInheritNamespaces";

    /// <summary>If the value is false, then when an import module declaration is encountered for a module URI that is already among the known loaded modules (or modules in the process of being compiled), the import module is treated as a reference to the existing module.</summary>
    public const string XqueryMultipleModuleImports = "http://saxon.sf.net/feature/xqueryMultipleModuleImports";

    /// <summary>This property defines whether "boundary space" (insignificant space in direct element constructors) should be retained or not.</summary>
    public const string XqueryPreserveBoundarySpace = "http://saxon.sf.net/feature/xqueryPreserveBoundarySpace";

    /// <summary>This property defines whether unused namespace declarations are retained by XQuery element copy operations.</summary>
    public const string XqueryPreserveNamespaces = "http://saxon.sf.net/feature/xqueryPreserveNamespaces";

    /// <summary>This property defines the default expected context item type for a query.</summary>
    public const string XqueryRequiredContextItemType = "http://saxon.sf.net/feature/xqueryRequiredContextItemType";

    /// <summary>A query will automatically be schema-aware if it contains an import schema declaration.</summary>
    public const string XquerySchemaAware = "http://saxon.sf.net/feature/xquerySchemaAware";

    /// <summary>The specified class is instantiated to create an ErrorListener, and all reports of static errors in a query will go to this ErrorListener.</summary>
    public const string XqueryStaticErrorListenerClass = "http://saxon.sf.net/feature/xqueryStaticErrorListenerClass";

    /// <summary>This property determines the version of XQuery used by the Configuration.</summary>
    public const string XqueryVersion = "http://saxon.sf.net/feature/xqueryVersion";

    /// <summary>This property determines the version of XML Schema used by the Configuration.</summary>
    public const string XsdVersion = "http://saxon.sf.net/feature/xsd-version";

    /// <summary>This property indicates whether assertions (XSLT 3.0 xsl:assert instructions) are enabled or disabled.</summary>
    public const string XsltEnableAssertions = "http://saxon.sf.net/feature/enableAssertions";

    /// <summary>This property indicates the name of a mode within a stylesheet in which execution (using template rules) should begin.</summary>
    public const string XsltInitialMode = "http://saxon.sf.net/feature/initialMode";

    /// <summary>This property indicates the name of a named template within a stylesheet where execution should begin.</summary>
    public const string XsltInitialTemplate = "http://saxon.sf.net/feature/initialTemplate";

    /// <summary>This property indicates whether stylesheets should be compiled with the ability to handle schema-typed input documents.</summary>
    public const string XsltSchemaAware = "http://saxon.sf.net/feature/xsltSchemaAware";

    /// <summary>The specified class is instantiated to create an ErrorListener, and all reports of static errors in a stylesheet will go to this ErrorListener.</summary>
    public const string XsltStaticErrorListenerClass = "http://saxon.sf.net/feature/stylesheetErrorListener";

    /// <summary>This property defines a URIResolver used when dereferencing the URIs that appear in the href attributes of the xsl:include and xsl:import declarations.</summary>
    public const string XsltStaticUriResolverClass = "http://saxon.sf.net/feature/stylesheetURIResolver";

    /// <summary>This property determines the version of XSLT to be supported by default.</summary>
    public const string XsltVersion = "http://saxon.sf.net/feature/xsltVersion";

    /// <summary>This property sets a limit on the amount of backtracking performed during regular expression evaluation.</summary>
    public const string RegexBacktrackingLimit = "http://saxon.sf.net/feature/regexBacktrackingLimit";

    /// <summary>The XSD 1.1 specification states that XPath version 2.0 is used for expressions appearing in assertions and type alternatives.</summary>
    public const string XpathVersionForXsd = "http://saxon.sf.net/feature/xpathVersionForXsd";

    /// <summary>The XSLT 3.0 specification states that processors are required to support XPath 3.0 expressions within stylesheets, together with some extensions (maps) selected from the XPath 3.1 specification.</summary>
    public const string XpathVersionForXslt = "http://saxon.sf.net/feature/xpathVersionForXslt";

    /// <summary>Saxon-EE performs inlining of user-defined functions that are sufficiently simple: they must not be recursive, and they must be below a certain size.</summary>
    public const string ThresholdForFunctionInlining = "http://saxon.sf.net/feature/thresholdForFunctionInlining";

    /// <summary>Obsolete and ignored from Saxon 12.0.</summary>
    public const string ThresholdForHotspotByteCode = "http://saxon.sf.net/feature/thresholdForHotspotByteCode";

    /// <summary>The value is a comma-separated list of permitted protocols.</summary>
    public const string AllowedProtocols = "http://saxon.sf.net/feature/allowedProtocols";

    /// <summary>By default, Saxon attempts to ensure that the run-time code contains no links to the original source stylesheet tree.</summary>
    public const string RetainNodeForDiagnostics = "http://saxon.sf.net/feature/retainNodeForDiagnostics";

    /// <summary>The W3C XSD specification (both 1.0 and 1.1) states that an unresolved reference to an absent schema component does not automatically make the schema invalid; the schema should be usable for validation provided that the missing components are not actually needed in a particular validation episode.</summary>
    public const string AllowUnresolvedSchemaComponents = "http://saxon.sf.net/feature/allowUnresolvedSchemaComponents";

    /// <summary>The value of this property is a regular expression used to decide whether a collection URI is to be treated as representing a ZIP file.</summary>
    public const string ZipUriPattern = "http://saxon.sf.net/feature/zipUriPattern";

    /// <summary>The supplied implementation of ResourceResolver is used to resolve URIs.</summary>
    public const string ResourceResolver = "http://saxon.sf.net/feature/saxon-resource-resolver";

    /// <summary>The supplied class is instantiated and the resulting instance is used as the value of the {@link net.sf.saxon.lib.FeatureKeys#RESOURCE_RESOLVER} property.</summary>
    public const string ResourceResolverClass = "http://saxon.sf.net/feature/saxon-resource-resolver-class";

    /// <summary>Certain expressions that were legal in prior releases are classified as "implausible" in XPath 4.0.</summary>
    public const string AllowImplausibleExpressions = "http://saxon.sf.net/feature/allowImplausibleExpressions";
}
