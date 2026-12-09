// Ported from net/sf/saxon/lib/FeatureData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Lib;

/// <summary>
/// What is known of a configuration feature: its name, code, the Saxon editions that have it,
/// the type of its value, its default, and how a configuration file sets it. (Java
/// <c>FeatureData</c>, generated, as the Java is, from Saxon's list of features; a type the port
/// hasn't got is <c>object</c>.)
/// </summary>
public sealed class FeatureData
{
    /// <summary>Makes the data of a feature.</summary>
    /// <param name="uri">The feature's name.</param>
    /// <param name="code">Its code.</param>
    /// <param name="editions">The editions that have it, such as "HE PE EE".</param>
    /// <param name="type">The type of its value.</param>
    /// <param name="defaultValue">Its default value, or null.</param>
    /// <param name="configFileDetails">How a configuration file sets it.</param>
    public FeatureData(string uri, int code, string editions, System.Type type, object? defaultValue, FeatureConfig configFileDetails)
    {
        Uri = uri;
        Code = code;
        Editions = editions;
        Type = type;
        DefaultValue = defaultValue;
        ConfigFileDetails = configFileDetails;
    }

    /// <summary>The feature's name, a URI.</summary>
    public string Uri { get; }

    /// <summary>The feature's code (<see cref="FeatureCode"/>).</summary>
    public int Code { get; }

    /// <summary>The Saxon editions that have the feature, such as "HE PE EE".</summary>
    public string Editions { get; }

    /// <summary>The type of the feature's value.</summary>
    public System.Type Type { get; }

    /// <summary>The feature's default value, or null.</summary>
    public object? DefaultValue { get; }

    /// <summary>How a configuration file sets the feature.</summary>
    public FeatureConfig ConfigFileDetails { get; }

    /// <summary>Every feature, in code order.</summary>
    public static IReadOnlyList<FeatureData> FeatureList { get; } =
    [
        new FeatureData("http://saxon.sf.net/feature/allow-external-functions", 1, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "allowExternalFunctions")),
        new FeatureData("http://saxon.sf.net/feature/allow-multithreading", 2, "EE", typeof(bool), false, new FeatureConfig("global", "allowMultiThreading")),
        new FeatureData("http://saxon.sf.net/feature/allow-old-java-uri-format", 3, "PE EE", typeof(bool), false, new FeatureConfig("global", "allowOldJavaUriFormat")),
        new FeatureData("http://saxon.sf.net/feature/allowSyntaxExtensions", 4, "PE EE", typeof(bool), false, new FeatureConfig("global", "allowSyntaxExtensions")),
        new FeatureData("http://saxon.sf.net/feature/assertionsCanSeeComments", 5, "EE", typeof(bool), false, new FeatureConfig("xsd", "assertionsCanSeeComments")),
        new FeatureData("http://saxon.sf.net/feature/collation-uri-resolver", 6, "HE PE EE", typeof(ICollationUriResolver), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/collation-uri-resolver-class", 7, "HE PE EE", typeof(string), null, new FeatureConfig("global", "collationUriResolver")),
        new FeatureData("http://saxon.sf.net/feature/collection-finder", 8, "HE PE EE", typeof(CollectionFinder), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/collection-finder-class", 9, "HE PE EE", typeof(string), null, new FeatureConfig("global", "collectionFinder")),
        new FeatureData("http://saxon.sf.net/feature/compile-with-tracing", 12, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "compileWithTracing")),
        new FeatureData("http://saxon.sf.net/feature/configuration", 13, "HE PE EE", typeof(Configuration), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/configuration-file", 14, "HE PE EE", typeof(string), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/debugByteCode", 15, "EE", typeof(bool), false, new FeatureConfig("global", "debugByteCode")),
        new FeatureData("http://saxon.sf.net/feature/debugByteCodeDir", 16, "EE", typeof(string), null, new FeatureConfig("global", "debugByteCodeDirectory")),
        new FeatureData("http://saxon.sf.net/feature/defaultCollation", 17, "HE PE EE", typeof(string), null, new FeatureConfig("global", "defaultCollation")),
        new FeatureData("http://saxon.sf.net/feature/defaultCollection", 18, "HE PE EE", typeof(string), null, new FeatureConfig("global", "defaultCollection")),
        new FeatureData("http://saxon.sf.net/feature/defaultCountry", 19, "HE PE EE", typeof(string), null, new FeatureConfig("localizations", "defaultCountry")),
        new FeatureData("http://saxon.sf.net/feature/defaultLanguage", 20, "HE PE EE", typeof(string), null, new FeatureConfig("localizations", "defaultLanguage")),
        new FeatureData("http://saxon.sf.net/feature/defaultRegexEngine", 21, "HE PE EE", typeof(string), null, new FeatureConfig("global", "defaultRegexEngine")),
        new FeatureData("http://saxon.sf.net/feature/disableXslEvaluate", 22, "HE PE EE", typeof(bool), false, new FeatureConfig("xslt", "disableXslEvaluate")),
        new FeatureData("http://saxon.sf.net/feature/displayByteCode", 23, "EE", typeof(bool), false, new FeatureConfig("global", "displayByteCode")),
        new FeatureData("http://saxon.sf.net/feature/validation", 24, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "dtdValidation")),
        new FeatureData("http://saxon.sf.net/feature/dtd-validation-recoverable", 25, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "dtdValidationRecoverable")),
        new FeatureData("http://saxon.sf.net/feature/eagerEvaluation", 26, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "eagerEvaluation")),
        new FeatureData("http://saxon.sf.net/feature/entityResolverClass", 27, "HE PE EE", typeof(string), null, new FeatureConfig("global", "entityResolver")),
        new FeatureData("http://saxon.sf.net/feature/environmentVariableResolver", 28, "HE PE EE", typeof(IEnvironmentVariableResolver), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/environmentVariableResolverClass", 29, "HE PE EE", typeof(string), null, new FeatureConfig("global", "environmentVariableResolver")),
        new FeatureData("http://saxon.sf.net/feature/errorListenerClass", 30, "HE PE EE", typeof(string), null, new FeatureConfig("global", "errorListener")),
        new FeatureData("http://saxon.sf.net/feature/expandAttributeDefaults", 31, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "expandAttributeDefaults")),
        new FeatureData("http://saxon.sf.net/feature/expathFileDeleteTemporaryFiles", 32, "PE EE", typeof(bool), false, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/generateByteCode", 33, "EE", typeof(bool), false, new FeatureConfig("global", "generateByteCode")),
        new FeatureData("http://saxon.sf.net/feature/ignoreSAXSourceParser", 34, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "ignoreSAXSourceParser")),
        new FeatureData("http://saxon.sf.net/feature/implicitSchemaImports", 35, "EE", typeof(bool), false, new FeatureConfig("xsd", "implicitSchemaImports")),
        new FeatureData("http://saxon.sf.net/feature/lazyConstructionMode", 36, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "lazyConstructionMode")),
        new FeatureData("http://saxon.sf.net/feature/licenseFileLocation", 37, "PE EE", typeof(string), null, new FeatureConfig("configuration", "licenseFileLocation")),
        new FeatureData("http://saxon.sf.net/feature/linenumbering", 38, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "lineNumbering")),
        new FeatureData("http://saxon.sf.net/feature/markDefaultedAttributes", 39, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "markDefaultedAttributes")),
        new FeatureData("http://saxon.sf.net/feature/maxCompiledClasses", 40, "EE", typeof(int), null, new FeatureConfig("global", "maxCompiledClasses")),
        new FeatureData("http://saxon.sf.net/feature/messageEmitterClass", 41, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "messageEmitter")),
        new FeatureData("http://saxon.sf.net/feature/moduleURIResolver", 42, "HE PE EE", typeof(IModuleUriResolver), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/moduleURIResolverClass", 43, "HE PE EE", typeof(string), null, new FeatureConfig("xquery", "moduleUriResolver")),
        new FeatureData("http://saxon.sf.net/feature/monitorHotSpotByteCode", 44, "EE", typeof(bool), false, new FeatureConfig("global", "monitorHotSpotByteCode")),
        new FeatureData("http://saxon.sf.net/feature/multipleSchemaImports", 45, "EE", typeof(bool), false, new FeatureConfig("xsd", "multipleSchemaImports")),
        new FeatureData("http://saxon.sf.net/feature/namePool", 46, "HE PE EE", typeof(Om.NamePool), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/occurrenceLimits", 47, "EE", typeof(object), null, new FeatureConfig("xsd", "occurrenceLimits")),
        new FeatureData("http://saxon.sf.net/feature/optimizationLevel", 48, "HE PE EE", typeof(object), null, new FeatureConfig("global", "optimizationLevel")),
        new FeatureData("http://saxon.sf.net/feature/outputURIResolver", 49, "HE PE EE", typeof(object), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/outputURIResolverClass", 50, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "outputUriResolver")),
        new FeatureData("http://saxon.sf.net/feature/preEvaluateDocFunction", 51, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "preEvaluateDoc")),
        new FeatureData("http://saxon.sf.net/feature/recognize-uri-query-parameters", 53, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "recognizeUriQueryParameters")),
        new FeatureData("http://saxon.sf.net/feature/recoveryPolicy", 54, "HE PE EE", typeof(int), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/recoveryPolicyName", 55, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "recoveryPolicy")),
        new FeatureData("http://saxon.sf.net/feature/resultDocumentThreads", 56, "EE", typeof(int), null, new FeatureConfig("xslt", "resultDocumentThreads")),
        new FeatureData("http://saxon.sf.net/feature/retain-dtd-attribute-types", 57, "HE PE EE", typeof(bool), false, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/schemaURIResolver", 58, "EE", typeof(object), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/schemaURIResolverClass", 59, "EE", typeof(string), null, new FeatureConfig("xsd", "schemaUriResolver")),
        new FeatureData("http://saxon.sf.net/feature/schema-validation", 60, "EE", typeof(int), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/schema-validation-mode", 61, "EE", typeof(string), null, new FeatureConfig("global", "schemaValidation")),
        new FeatureData("http://saxon.sf.net/feature/serializerFactoryClass", 62, "HE PE EE", typeof(string), null, new FeatureConfig("global", "serializerFactory")),
        new FeatureData("http://saxon.sf.net/feature/sourceParserClass", 63, "HE PE EE", typeof(string), null, new FeatureConfig("global", "parser")),
        new FeatureData("http://saxon.sf.net/feature/sourceResolverClass", 64, "HE PE EE", typeof(string), null, new FeatureConfig("global", "sourceResolver")),
        new FeatureData("http://saxon.sf.net/feature/stableCollectionUri", 65, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "stableCollectionUri")),
        new FeatureData("http://saxon.sf.net/feature/stableUnparsedText", 66, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "stableUnparsedText")),
        new FeatureData("http://saxon.sf.net/feature/standardErrorOutputFile", 67, "HE PE EE", typeof(string), null, new FeatureConfig("global", "standardErrorOutputFile")),
        new FeatureData("http://saxon.sf.net/feature/streamability", 68, "EE", typeof(string), null, new FeatureConfig("global", "streamability")),
        new FeatureData("http://saxon.sf.net/feature/strictStreamability", 69, "EE", typeof(bool), false, new FeatureConfig("xslt", "strictStreamability")),
        new FeatureData("http://saxon.sf.net/feature/streamingFallback", 70, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "streamingFallback")),
        new FeatureData("http://saxon.sf.net/feature/strip-whitespace", 71, "HE PE EE", typeof(string), null, new FeatureConfig("global", "stripSpace")),
        new FeatureData("http://saxon.sf.net/feature/styleParserClass", 72, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "styleParser")),
        new FeatureData("http://saxon.sf.net/feature/suppressEvaluationExpiryWarning", 73, "PE EE", typeof(bool), false, new FeatureConfig("global", "suppressEvaluationExpiryWarning")),
        new FeatureData("http://saxon.sf.net/feature/suppressXPathWarnings", 74, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "suppressXPathWarnings")),
        new FeatureData("http://saxon.sf.net/feature/suppressXsltNamespaceCheck", 75, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "suppressXsltNamespaceCheck")),
        new FeatureData("http://saxon.sf.net/feature/thresholdForCompilingTypes", 76, "HE PE EE", typeof(int), null, new FeatureConfig("xsd", "thresholdForCompilingTypes")),
        new FeatureData("http://saxon.sf.net/feature/timing", 77, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "timing")),
        new FeatureData("http://saxon.sf.net/feature/trace-external-functions", 78, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "traceExternalFunctions")),
        new FeatureData("http://saxon.sf.net/feature/traceListener", 79, "HE PE EE", typeof(object), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/traceListenerClass", 80, "HE PE EE", typeof(string), null, new FeatureConfig("global", "traceListener")),
        new FeatureData("http://saxon.sf.net/feature/traceListenerOutputFile", 81, "HE PE EE", typeof(string), null, new FeatureConfig("global", "traceListenerOutputFile")),
        new FeatureData("http://saxon.sf.net/feature/trace-optimizer-decisions", 82, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "traceOptimizerDecisions")),
        new FeatureData("http://saxon.sf.net/feature/treeModel", 83, "HE PE EE", typeof(int), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/treeModelName", 84, "HE PE EE", typeof(string), null, new FeatureConfig("global", "treeModel")),
        new FeatureData("http://saxon.sf.net/feature/unparsedTextURIResolver", 85, "HE PE EE", typeof(IUnparsedTextUriResolver), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/unparsedTextURIResolverClass", 86, "HE PE EE", typeof(string), null, new FeatureConfig("global", "unparsedTextURIResolver")),
        new FeatureData("http://saxon.sf.net/feature/uriResolverClass", 87, "HE PE EE", typeof(string), null, new FeatureConfig("global", "uriResolver")),
        new FeatureData("http://saxon.sf.net/feature/use-pi-disable-output-escaping", 88, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "usePiDisableOutputEscaping")),
        new FeatureData("http://saxon.sf.net/feature/use-typed-value-cache", 89, "EE", typeof(bool), false, new FeatureConfig("global", "useTypedValueCache")),
        new FeatureData("http://saxon.sf.net/feature/useXsiSchemaLocation", 90, "EE", typeof(bool), false, new FeatureConfig("xsd", "useXsiSchemaLocation")),
        new FeatureData("http://saxon.sf.net/feature/validation-comments", 91, "EE", typeof(bool), false, new FeatureConfig("global", "validationComments")),
        new FeatureData("http://saxon.sf.net/feature/validation-warnings", 92, "EE", typeof(bool), false, new FeatureConfig("global", "validationWarnings")),
        new FeatureData("http://saxon.sf.net/feature/version-warning", 93, "HE PE EE", typeof(bool), false, new FeatureConfig("xslt", "versionWarning")),
        new FeatureData("http://saxon.sf.net/feature/xinclude-aware", 94, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "xInclude")),
        new FeatureData("http://saxon.sf.net/feature/xml-version", 95, "HE PE EE", typeof(string), null, new FeatureConfig("global", "versionOfXml")),
        new FeatureData("http://saxon.sf.net/feature/parserFeature?uri=", 96, "HE PE EE", typeof(bool), false, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/parserProperty?uri=", 97, "HE PE EE", typeof(bool), false, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/xqueryAllowUpdate", 98, "EE", typeof(bool), false, new FeatureConfig("xquery", "allowUpdate")),
        new FeatureData("http://saxon.sf.net/feature/xqueryConstructionMode", 99, "HE PE EE", typeof(string), null, new FeatureConfig("xquery", "constructionMode")),
        new FeatureData("http://saxon.sf.net/feature/xqueryDefaultElementNamespace", 100, "HE PE EE", typeof(object), null, new FeatureConfig("xquery", "defaultElementNamespace")),
        new FeatureData("http://saxon.sf.net/feature/xqueryDefaultFunctionNamespace", 101, "HE PE EE", typeof(object), null, new FeatureConfig("xquery", "defaultFunctionNamespace")),
        new FeatureData("http://saxon.sf.net/feature/xqueryEmptyLeast", 102, "HE PE EE", typeof(bool), false, new FeatureConfig("xquery", "emptyLeast")),
        new FeatureData("http://saxon.sf.net/feature/xqueryInheritNamespaces", 103, "HE PE EE", typeof(bool), false, new FeatureConfig("xquery", "inheritNamespaces")),
        new FeatureData("http://saxon.sf.net/feature/xqueryMultipleModuleImports", 104, "EE", typeof(bool), false, new FeatureConfig("xquery", "multipleModuleImports")),
        new FeatureData("http://saxon.sf.net/feature/xqueryPreserveBoundarySpace", 105, "HE PE EE", typeof(bool), false, new FeatureConfig("xquery", "preserveBoundarySpace")),
        new FeatureData("http://saxon.sf.net/feature/xqueryPreserveNamespaces", 106, "HE PE EE", typeof(bool), false, new FeatureConfig("xquery", "preserveNamespaces")),
        new FeatureData("http://saxon.sf.net/feature/xqueryRequiredContextItemType", 107, "HE PE EE", typeof(string), null, new FeatureConfig("xquery", "requiredContextItemType")),
        new FeatureData("http://saxon.sf.net/feature/xquerySchemaAware", 108, "EE", typeof(bool), false, new FeatureConfig("xquery", "schemaAware")),
        new FeatureData("http://saxon.sf.net/feature/xqueryStaticErrorListenerClass", 109, "HE PE EE", typeof(string), null, new FeatureConfig("xquery", "staticErrorListener")),
        new FeatureData("http://saxon.sf.net/feature/xqueryVersion", 110, "HE PE EE", typeof(string), null, new FeatureConfig("xquery", "version")),
        new FeatureData("http://saxon.sf.net/feature/xsd-version", 111, "EE", typeof(string), null, new FeatureConfig("xsd", "version")),
        new FeatureData("http://saxon.sf.net/feature/enableAssertions", 112, "HE PE EE", typeof(bool), false, new FeatureConfig("xslt", "enableAssertions")),
        new FeatureData("http://saxon.sf.net/feature/initialMode", 113, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "initialMode")),
        new FeatureData("http://saxon.sf.net/feature/initialTemplate", 114, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "initialTemplate")),
        new FeatureData("http://saxon.sf.net/feature/xsltSchemaAware", 115, "EE", typeof(bool), false, new FeatureConfig("xslt", "schemaAware")),
        new FeatureData("http://saxon.sf.net/feature/stylesheetErrorListener", 116, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "staticErrorListener")),
        new FeatureData("http://saxon.sf.net/feature/stylesheetURIResolver", 117, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "staticUriResolver")),
        new FeatureData("http://saxon.sf.net/feature/xsltVersion", 118, "HE PE EE", typeof(string), null, new FeatureConfig("xslt", "version")),
        new FeatureData("http://saxon.sf.net/feature/regexBacktrackingLimit", 119, "HE PE EE", typeof(int), null, new FeatureConfig("global", "regexBacktrackingLimit")),
        new FeatureData("http://saxon.sf.net/feature/xpathVersionForXsd", 120, "EE", typeof(int), null, new FeatureConfig("global", "xpathVersionForXsd")),
        new FeatureData("http://saxon.sf.net/feature/xpathVersionForXslt", 121, "HE PE EE", typeof(int), null, new FeatureConfig("global", "xpathVersionForXslt")),
        new FeatureData("http://saxon.sf.net/feature/thresholdForFunctionInlining", 122, "EE", typeof(int), null, new FeatureConfig("global", "thresholdForFunctionInlining")),
        new FeatureData("http://saxon.sf.net/feature/thresholdForHotspotByteCode", 123, "EE", typeof(int), null, new FeatureConfig("global", "thresholdForHotspotByteCode")),
        new FeatureData("http://saxon.sf.net/feature/allowedProtocols", 124, "HE PE EE", typeof(string), null, new FeatureConfig("global", "allowedProtocols")),
        new FeatureData("http://saxon.sf.net/feature/retainNodeForDiagnostics", 125, "EE", typeof(bool), false, new FeatureConfig("global", "retainNodeForDiagnostics")),
        new FeatureData("http://saxon.sf.net/feature/allowUnresolvedSchemaComponents", 126, "EE", typeof(bool), false, new FeatureConfig("xsd", "allowUnresolvedSchemaComponents")),
        new FeatureData("http://saxon.sf.net/feature/zipUriPattern", 127, "EE", typeof(string), null, new FeatureConfig("global", "zipUriPattern")),
        new FeatureData("http://saxon.sf.net/feature/saxon-resource-resolver", 128, "HE PE EE", typeof(object), null, new FeatureConfig()),
        new FeatureData("http://saxon.sf.net/feature/saxon-resource-resolver-class", 129, "HE PE EE", typeof(string), null, new FeatureConfig("global", "resourceResolver")),
        new FeatureData("http://saxon.sf.net/feature/allowImplausibleExpressions", 130, "HE PE EE", typeof(bool), false, new FeatureConfig("global", "allowImplausibleExpressions")),    ];
}
