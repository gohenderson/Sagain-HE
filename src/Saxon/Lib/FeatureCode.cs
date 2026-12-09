// Ported from net/sf/saxon/lib/FeatureCode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>
/// The integer codes of the configuration features, which stay the same from one Saxon release
/// to the next. (Java <c>FeatureCode</c>.)
/// </summary>
public static class FeatureCode
{
    /// <summary>The code of <see cref="Feature.AllowExternalFunctions"/>.</summary>
    public const int AllowExternalFunctions = 1;

    /// <summary>The code of <see cref="Feature.AllowMultithreading"/>.</summary>
    public const int AllowMultithreading = 2;

    /// <summary>The code of <see cref="Feature.AllowOldJavaUriFormat"/>.</summary>
    public const int AllowOldJavaUriFormat = 3;

    /// <summary>The code of <see cref="Feature.AllowSyntaxExtensions"/>.</summary>
    public const int AllowSyntaxExtensions = 4;

    /// <summary>The code of <see cref="Feature.AssertionsCanSeeComments"/>.</summary>
    public const int AssertionsCanSeeComments = 5;

    /// <summary>The code of <see cref="Feature.CollationUriResolver"/>.</summary>
    public const int CollationUriResolver = 6;

    /// <summary>The code of <see cref="Feature.CollationUriResolverClass"/>.</summary>
    public const int CollationUriResolverClass = 7;

    /// <summary>The code of <see cref="Feature.CollectionFinder"/>.</summary>
    public const int CollectionFinder = 8;

    /// <summary>The code of <see cref="Feature.CollectionFinderClass"/>.</summary>
    public const int CollectionFinderClass = 9;

    /// <summary>The code of <see cref="Feature.CompileWithTracing"/>.</summary>
    public const int CompileWithTracing = 12;

    /// <summary>The code of <see cref="Feature.Configuration"/>.</summary>
    public const int Configuration = 13;

    /// <summary>The code of <see cref="Feature.ConfigurationFile"/>.</summary>
    public const int ConfigurationFile = 14;

    /// <summary>The code of <see cref="Feature.DebugByteCode"/>.</summary>
    public const int DebugByteCode = 15;

    /// <summary>The code of <see cref="Feature.DebugByteCodeDir"/>.</summary>
    public const int DebugByteCodeDir = 16;

    /// <summary>The code of <see cref="Feature.DefaultCollation"/>.</summary>
    public const int DefaultCollation = 17;

    /// <summary>The code of <see cref="Feature.DefaultCollection"/>.</summary>
    public const int DefaultCollection = 18;

    /// <summary>The code of <see cref="Feature.DefaultCountry"/>.</summary>
    public const int DefaultCountry = 19;

    /// <summary>The code of <see cref="Feature.DefaultLanguage"/>.</summary>
    public const int DefaultLanguage = 20;

    /// <summary>The code of <see cref="Feature.DefaultRegexEngine"/>.</summary>
    public const int DefaultRegexEngine = 21;

    /// <summary>The code of <see cref="Feature.DisableXslEvaluate"/>.</summary>
    public const int DisableXslEvaluate = 22;

    /// <summary>The code of <see cref="Feature.DisplayByteCode"/>.</summary>
    public const int DisplayByteCode = 23;

    /// <summary>The code of <see cref="Feature.DtdValidation"/>.</summary>
    public const int DtdValidation = 24;

    /// <summary>The code of <see cref="Feature.DtdValidationRecoverable"/>.</summary>
    public const int DtdValidationRecoverable = 25;

    /// <summary>The code of <see cref="Feature.EagerEvaluation"/>.</summary>
    public const int EagerEvaluation = 26;

    /// <summary>The code of <see cref="Feature.EntityResolverClass"/>.</summary>
    public const int EntityResolverClass = 27;

    /// <summary>The code of <see cref="Feature.EnvironmentVariableResolver"/>.</summary>
    public const int EnvironmentVariableResolver = 28;

    /// <summary>The code of <see cref="Feature.EnvironmentVariableResolverClass"/>.</summary>
    public const int EnvironmentVariableResolverClass = 29;

    /// <summary>The code of <see cref="Feature.ErrorListenerClass"/>.</summary>
    public const int ErrorListenerClass = 30;

    /// <summary>The code of <see cref="Feature.ExpandAttributeDefaults"/>.</summary>
    public const int ExpandAttributeDefaults = 31;

    /// <summary>The code of <see cref="Feature.ExpathFileDeleteTemporaryFiles"/>.</summary>
    public const int ExpathFileDeleteTemporaryFiles = 32;

    /// <summary>The code of <see cref="Feature.GenerateByteCode"/>.</summary>
    public const int GenerateByteCode = 33;

    /// <summary>The code of <see cref="Feature.IgnoreSaxSourceParser"/>.</summary>
    public const int IgnoreSaxSourceParser = 34;

    /// <summary>The code of <see cref="Feature.ImplicitSchemaImports"/>.</summary>
    public const int ImplicitSchemaImports = 35;

    /// <summary>The code of <see cref="Feature.LazyConstructionMode"/>.</summary>
    public const int LazyConstructionMode = 36;

    /// <summary>The code of <see cref="Feature.LicenseFileLocation"/>.</summary>
    public const int LicenseFileLocation = 37;

    /// <summary>The code of <see cref="Feature.LineNumbering"/>.</summary>
    public const int LineNumbering = 38;

    /// <summary>The code of <see cref="Feature.MarkDefaultedAttributes"/>.</summary>
    public const int MarkDefaultedAttributes = 39;

    /// <summary>The code of <see cref="Feature.MaxCompiledClasses"/>.</summary>
    public const int MaxCompiledClasses = 40;

    /// <summary>The code of <see cref="Feature.MessageEmitterClass"/>.</summary>
    public const int MessageEmitterClass = 41;

    /// <summary>The code of <see cref="Feature.ModuleUriResolver"/>.</summary>
    public const int ModuleUriResolver = 42;

    /// <summary>The code of <see cref="Feature.ModuleUriResolverClass"/>.</summary>
    public const int ModuleUriResolverClass = 43;

    /// <summary>The code of <see cref="Feature.MonitorHotSpotByteCode"/>.</summary>
    public const int MonitorHotSpotByteCode = 44;

    /// <summary>The code of <see cref="Feature.MultipleSchemaImports"/>.</summary>
    public const int MultipleSchemaImports = 45;

    /// <summary>The code of <see cref="Feature.NamePool"/>.</summary>
    public const int NamePool = 46;

    /// <summary>The code of <see cref="Feature.OccurrenceLimits"/>.</summary>
    public const int OccurrenceLimits = 47;

    /// <summary>The code of <see cref="Feature.OptimizationLevel"/>.</summary>
    public const int OptimizationLevel = 48;

    /// <summary>The code of <see cref="Feature.OutputUriResolver"/>.</summary>
    public const int OutputUriResolver = 49;

    /// <summary>The code of <see cref="Feature.OutputUriResolverClass"/>.</summary>
    public const int OutputUriResolverClass = 50;

    /// <summary>The code of <see cref="Feature.PreEvaluateDocFunction"/>.</summary>
    public const int PreEvaluateDocFunction = 51;

    /// <summary>The code of <see cref="Feature.RecognizeUriQueryParameters"/>.</summary>
    public const int RecognizeUriQueryParameters = 53;

    /// <summary>The code of <see cref="Feature.RecoveryPolicy"/>.</summary>
    public const int RecoveryPolicy = 54;

    /// <summary>The code of <see cref="Feature.RecoveryPolicyName"/>.</summary>
    public const int RecoveryPolicyName = 55;

    /// <summary>The code of <see cref="Feature.ResultDocumentThreads"/>.</summary>
    public const int ResultDocumentThreads = 56;

    /// <summary>The code of <see cref="Feature.RetainDtdAttributeTypes"/>.</summary>
    public const int RetainDtdAttributeTypes = 57;

    /// <summary>The code of <see cref="Feature.SchemaUriResolver"/>.</summary>
    public const int SchemaUriResolver = 58;

    /// <summary>The code of <see cref="Feature.SchemaUriResolverClass"/>.</summary>
    public const int SchemaUriResolverClass = 59;

    /// <summary>The code of <see cref="Feature.SchemaValidation"/>.</summary>
    public const int SchemaValidation = 60;

    /// <summary>The code of <see cref="Feature.SchemaValidationMode"/>.</summary>
    public const int SchemaValidationMode = 61;

    /// <summary>The code of <see cref="Feature.SerializerFactoryClass"/>.</summary>
    public const int SerializerFactoryClass = 62;

    /// <summary>The code of <see cref="Feature.SourceParserClass"/>.</summary>
    public const int SourceParserClass = 63;

    /// <summary>The code of <see cref="Feature.SourceResolverClass"/>.</summary>
    public const int SourceResolverClass = 64;

    /// <summary>The code of <see cref="Feature.StableCollectionUri"/>.</summary>
    public const int StableCollectionUri = 65;

    /// <summary>The code of <see cref="Feature.StableUnparsedText"/>.</summary>
    public const int StableUnparsedText = 66;

    /// <summary>The code of <see cref="Feature.StandardErrorOutputFile"/>.</summary>
    public const int StandardErrorOutputFile = 67;

    /// <summary>The code of <see cref="Feature.Streamability"/>.</summary>
    public const int Streamability = 68;

    /// <summary>The code of <see cref="Feature.StrictStreamability"/>.</summary>
    public const int StrictStreamability = 69;

    /// <summary>The code of <see cref="Feature.StreamingFallback"/>.</summary>
    public const int StreamingFallback = 70;

    /// <summary>The code of <see cref="Feature.StripWhitespace"/>.</summary>
    public const int StripWhitespace = 71;

    /// <summary>The code of <see cref="Feature.StyleParserClass"/>.</summary>
    public const int StyleParserClass = 72;

    /// <summary>The code of <see cref="Feature.SuppressEvaluationExpiryWarning"/>.</summary>
    public const int SuppressEvaluationExpiryWarning = 73;

    /// <summary>The code of <see cref="Feature.SuppressXpathWarnings"/>.</summary>
    public const int SuppressXpathWarnings = 74;

    /// <summary>The code of <see cref="Feature.SuppressXsltNamespaceCheck"/>.</summary>
    public const int SuppressXsltNamespaceCheck = 75;

    /// <summary>The code of <see cref="Feature.ThresholdForCompilingTypes"/>.</summary>
    public const int ThresholdForCompilingTypes = 76;

    /// <summary>The code of <see cref="Feature.Timing"/>.</summary>
    public const int Timing = 77;

    /// <summary>The code of <see cref="Feature.TraceExternalFunctions"/>.</summary>
    public const int TraceExternalFunctions = 78;

    /// <summary>The code of <see cref="Feature.TraceListener"/>.</summary>
    public const int TraceListener = 79;

    /// <summary>The code of <see cref="Feature.TraceListenerClass"/>.</summary>
    public const int TraceListenerClass = 80;

    /// <summary>The code of <see cref="Feature.TraceListenerOutputFile"/>.</summary>
    public const int TraceListenerOutputFile = 81;

    /// <summary>The code of <see cref="Feature.TraceOptimizerDecisions"/>.</summary>
    public const int TraceOptimizerDecisions = 82;

    /// <summary>The code of <see cref="Feature.TreeModel"/>.</summary>
    public const int TreeModel = 83;

    /// <summary>The code of <see cref="Feature.TreeModelName"/>.</summary>
    public const int TreeModelName = 84;

    /// <summary>The code of <see cref="Feature.UnparsedTextUriResolver"/>.</summary>
    public const int UnparsedTextUriResolver = 85;

    /// <summary>The code of <see cref="Feature.UnparsedTextUriResolverClass"/>.</summary>
    public const int UnparsedTextUriResolverClass = 86;

    /// <summary>The code of <see cref="Feature.UriResolverClass"/>.</summary>
    public const int UriResolverClass = 87;

    /// <summary>The code of <see cref="Feature.UsePiDisableOutputEscaping"/>.</summary>
    public const int UsePiDisableOutputEscaping = 88;

    /// <summary>The code of <see cref="Feature.UseTypedValueCache"/>.</summary>
    public const int UseTypedValueCache = 89;

    /// <summary>The code of <see cref="Feature.UseXsiSchemaLocation"/>.</summary>
    public const int UseXsiSchemaLocation = 90;

    /// <summary>The code of <see cref="Feature.ValidationComments"/>.</summary>
    public const int ValidationComments = 91;

    /// <summary>The code of <see cref="Feature.ValidationWarnings"/>.</summary>
    public const int ValidationWarnings = 92;

    /// <summary>The code of <see cref="Feature.VersionWarning"/>.</summary>
    public const int VersionWarning = 93;

    /// <summary>The code of <see cref="Feature.Xinclude"/>.</summary>
    public const int Xinclude = 94;

    /// <summary>The code of <see cref="Feature.XmlVersion"/>.</summary>
    public const int XmlVersion = 95;

    /// <summary>The code of <see cref="Feature.XmlParserFeature"/>.</summary>
    public const int XmlParserFeature = 96;

    /// <summary>The code of <see cref="Feature.XmlParserProperty"/>.</summary>
    public const int XmlParserProperty = 97;

    /// <summary>The code of <see cref="Feature.XqueryAllowUpdate"/>.</summary>
    public const int XqueryAllowUpdate = 98;

    /// <summary>The code of <see cref="Feature.XqueryConstructionMode"/>.</summary>
    public const int XqueryConstructionMode = 99;

    /// <summary>The code of <see cref="Feature.XqueryDefaultElementNamespace"/>.</summary>
    public const int XqueryDefaultElementNamespace = 100;

    /// <summary>The code of <see cref="Feature.XqueryDefaultFunctionNamespace"/>.</summary>
    public const int XqueryDefaultFunctionNamespace = 101;

    /// <summary>The code of <see cref="Feature.XqueryEmptyLeast"/>.</summary>
    public const int XqueryEmptyLeast = 102;

    /// <summary>The code of <see cref="Feature.XqueryInheritNamespaces"/>.</summary>
    public const int XqueryInheritNamespaces = 103;

    /// <summary>The code of <see cref="Feature.XqueryMultipleModuleImports"/>.</summary>
    public const int XqueryMultipleModuleImports = 104;

    /// <summary>The code of <see cref="Feature.XqueryPreserveBoundarySpace"/>.</summary>
    public const int XqueryPreserveBoundarySpace = 105;

    /// <summary>The code of <see cref="Feature.XqueryPreserveNamespaces"/>.</summary>
    public const int XqueryPreserveNamespaces = 106;

    /// <summary>The code of <see cref="Feature.XqueryRequiredContextItemType"/>.</summary>
    public const int XqueryRequiredContextItemType = 107;

    /// <summary>The code of <see cref="Feature.XquerySchemaAware"/>.</summary>
    public const int XquerySchemaAware = 108;

    /// <summary>The code of <see cref="Feature.XqueryStaticErrorListenerClass"/>.</summary>
    public const int XqueryStaticErrorListenerClass = 109;

    /// <summary>The code of <see cref="Feature.XqueryVersion"/>.</summary>
    public const int XqueryVersion = 110;

    /// <summary>The code of <see cref="Feature.XsdVersion"/>.</summary>
    public const int XsdVersion = 111;

    /// <summary>The code of <see cref="Feature.XsltEnableAssertions"/>.</summary>
    public const int XsltEnableAssertions = 112;

    /// <summary>The code of <see cref="Feature.XsltInitialMode"/>.</summary>
    public const int XsltInitialMode = 113;

    /// <summary>The code of <see cref="Feature.XsltInitialTemplate"/>.</summary>
    public const int XsltInitialTemplate = 114;

    /// <summary>The code of <see cref="Feature.XsltSchemaAware"/>.</summary>
    public const int XsltSchemaAware = 115;

    /// <summary>The code of <see cref="Feature.XsltStaticErrorListenerClass"/>.</summary>
    public const int XsltStaticErrorListenerClass = 116;

    /// <summary>The code of <see cref="Feature.XsltStaticUriResolverClass"/>.</summary>
    public const int XsltStaticUriResolverClass = 117;

    /// <summary>The code of <see cref="Feature.XsltVersion"/>.</summary>
    public const int XsltVersion = 118;

    /// <summary>The code of <see cref="Feature.RegexBacktrackingLimit"/>.</summary>
    public const int RegexBacktrackingLimit = 119;

    /// <summary>The code of <see cref="Feature.XpathVersionForXsd"/>.</summary>
    public const int XpathVersionForXsd = 120;

    /// <summary>The code of <see cref="Feature.XpathVersionForXslt"/>.</summary>
    public const int XpathVersionForXslt = 121;

    /// <summary>The code of <see cref="Feature.ThresholdForFunctionInlining"/>.</summary>
    public const int ThresholdForFunctionInlining = 122;

    /// <summary>The code of <see cref="Feature.ThresholdForHotspotByteCode"/>.</summary>
    public const int ThresholdForHotspotByteCode = 123;

    /// <summary>The code of <see cref="Feature.AllowedProtocols"/>.</summary>
    public const int AllowedProtocols = 124;

    /// <summary>The code of <see cref="Feature.RetainNodeForDiagnostics"/>.</summary>
    public const int RetainNodeForDiagnostics = 125;

    /// <summary>The code of <see cref="Feature.AllowUnresolvedSchemaComponents"/>.</summary>
    public const int AllowUnresolvedSchemaComponents = 126;

    /// <summary>The code of <see cref="Feature.ZipUriPattern"/>.</summary>
    public const int ZipUriPattern = 127;

    /// <summary>The code of <see cref="Feature.ResourceResolver"/>.</summary>
    public const int ResourceResolver = 128;

    /// <summary>The code of <see cref="Feature.ResourceResolverClass"/>.</summary>
    public const int ResourceResolverClass = 129;

    /// <summary>The code of <see cref="Feature.AllowImplausibleExpressions"/>.</summary>
    public const int AllowImplausibleExpressions = 130;
}
