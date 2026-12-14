// Ported from net/sf/saxon/trans/ConfigurationReader.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Lib.Catalog;
using Saxon.Om;
using Saxon.Resource;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Sxpath;
using Saxon.Trans.Packages;
using Saxon.Type;
using ILocation = Saxon.Api.ILocation;
using IXmlProcessingError = Saxon.Api.IXmlProcessingError;
using StructuredQName = Saxon.Om.StructuredQName;

namespace Saxon.Trans;

/// <summary>
/// Reads a configuration file (<c>config.xml</c>, in the namespace
/// <c>http://saxon.sf.net/ns/configuration</c>) and makes a <see cref="Configuration"/> with its
/// settings. (Java <c>ConfigurationReader</c>.)
/// </summary>
/// <remarks>
/// <para>The reader is a receiver: the file is parsed and its events sent here. Each attribute of
/// <c>global</c>, <c>xquery</c>, <c>xslt</c> and <c>xsd</c> sets a configuration feature, with the
/// value as written; <c>serialization</c> sets the default serialization parameters;
/// <c>resources</c> registers extension functions (by class name), file extensions and catalog
/// files; <c>collations</c> registers collations; <c>localizations</c> sets the default language
/// and country; <c>xsltPackages</c> fills the XSLT compiler's package library. Errors are collected,
/// each is reported as a warning, and the first that isn't a warning is thrown.</para>
/// <para>Differences: a feature the port doesn't have (it throws
/// <see cref="NotSupportedException"/> when set) is an error "Configuration property
/// <i>element</i>/@<i>name</i>: <i>message</i>", as the Java's "not available" ones are. A class
/// name is a .NET type name (<see cref="System.Type.GetType(string)"/>), as for the features.
/// <c>edition="PE"</c> and <c>"EE"</c> make a Saxon-HE configuration, where Saxon-HE's Java
/// fails to load the licensed configuration's class. <c>externalObjectModel</c> is an error: the
/// port has no external object models. Catalog files are set on a new
/// <see cref="CatalogResourceResolver"/> when the configuration has no resource resolver (the
/// Java's default resolver is a <see cref="CatalogResourceResolver"/>).</para>
/// <para>Not ported: <c>classLoader</c>, <c>setClassLoader</c> (Java class loading);
/// <c>checkPlatform</c>, true for every property in the Java (SaxonCS turns away the Java-only
/// ones; the port reads them all);
/// <c>getInputSource</c>, which nothing calls. The license file location
/// (<c>licenseFileLocation</c>, read only for Saxon-PE and Saxon-EE) and
/// <c>importLicenseDetails</c> aren't ported, as for <see cref="Configuration"/>.</para>
/// </remarks>
public class ConfigurationReader : IReceiver
{
    private const int ObsoleteProperty = -9999;

    private int _level;
    private string? _section;
    private string? _subsection;
    private readonly System.Text.StringBuilder _buffer = new(100);
    private readonly List<IXmlProcessingError> _errors = [];
    private PackageLibrary? _packageLibrary;
    private PackageDetails? _currentPackage;
    private Configuration? _baseConfiguration;
    private PipelineConfiguration? _pipe;
    private readonly Stack<string> _localNameStack = new();
    private List<string>? _catalogFiles;

    /// <summary>The configuration being made (null until the root element is read).</summary>
    protected Configuration? TargetConfig { get; private set; }

    /// <inheritdoc/>
    public PipelineConfiguration PipelineConfiguration
    {
        get => _pipe!;
        set => _pipe = value;
    }

    /// <inheritdoc/>
    public string? SystemId { get; set; }

    /// <summary>
    /// New in the port: the logger the new configuration gets as soon as it's made, so that the
    /// warnings and errors found in the file are written there (the command line's error output);
    /// null for the configuration's default (the console). Java writes to <c>System.err</c>.
    /// </summary>
    public Logger? Logger { get; set; }

    /// <summary>
    /// A configuration whose name pool and document number allocator the new configuration
    /// shares (Java <c>setBaseConfiguration</c>), so that their documents can be used together;
    /// <c>fn:transform</c>'s <c>saxon:configuration</c> option sets it.
    /// </summary>
    public Configuration? BaseConfiguration
    {
        set => _baseConfiguration = value;
    }

    /// <summary>Reads a configuration file and makes the configuration it describes.</summary>
    /// <param name="source">The configuration file.</param>
    /// <returns>The new configuration.</returns>
    /// <exception cref="XPathException">The file can't be read, or isn't a valid configuration
    /// file (the first error; each is also reported, as a warning).</exception>
    public Configuration MakeConfiguration(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var localConfig = _baseConfiguration;
        if (localConfig is null)
        {
            if (_pipe is null)
            {
                localConfig = new Configuration();
                PipelineConfiguration = localConfig.MakePipelineConfiguration();
            }
            else
            {
                localConfig = _pipe.Configuration;
            }
        }
        else
        {
            _pipe ??= localConfig.MakePipelineConfiguration();
        }
        SystemId = source.SystemId;
        Sender.Send(source, this, new ParseOptions());

        if (_errors.Count > 0)
        {
            IXmlProcessingError? foundFatal = null;
            var reporter = TargetConfig is not null ? TargetConfig.MakeErrorReporter()
                : Logger is not null ? new StandardErrorReporter(Logger) : new StandardErrorReporter();
            foreach (var err in _errors)
            {
                if (!err.IsWarning)
                {
                    foundFatal ??= err;
                }
                reporter.Report(err.AsWarning());
            }
            if (foundFatal is not null)
            {
                throw XPathException.FromXmlProcessingError(foundFatal);
            }
        }
        return TargetConfig!;
    }

    /// <inheritdoc/>
    public void Open()
    {
    }

    /// <inheritdoc/>
    public void StartDocument(int properties)
    {
    }

    /// <inheritdoc/>
    public void EndDocument()
    {
        if (TargetConfig is not null)
        {
            TargetConfig.DefaultXsltCompilerInfo.PackageLibrary = _packageLibrary!;
        }
    }

    /// <inheritdoc/>
    public void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }

    /// <inheritdoc/>
    public void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public void Comment(UnicodeString content, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public void Append(IItem item, ILocation location, int properties) =>
        ReceiverDefaults.Append(this, item, location, properties);

    /// <inheritdoc/>
    public void Append(IItem item) => ReceiverDefaults.Append(this, item);

    /// <inheritdoc/>
    public void Close()
    {
    }

    /// <inheritdoc/>
    public bool UsesTypeAnnotations => false;

    /// <inheritdoc/>
    public bool HandlesAppend => false;

    /// <inheritdoc/>
    public void Characters(UnicodeString chars, ILocation location, int properties) =>
        _buffer.Append(chars.ToString());

    /// <inheritdoc/>
    public void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        var uri = elemName.NamespaceUri;
        var localName = elemName.LocalPart;
        _localNameStack.Push(localName);
        _buffer.Clear();
        if (uri.Equals(NamespaceUri.SaxonConfiguration))
        {
            if (_level == 0)
            {
                StartConfiguration(localName, attributes);
            }
            if (_level == 1)
            {
                _section = localName;
                switch (localName)
                {
                    case "global":
                        ReadGlobalElement(attributes);
                        break;
                    case "serialization":
                        ReadSerializationElement(attributes, namespaces);
                        break;
                    case "xquery":
                        ReadXQueryElement(attributes);
                        break;
                    case "xslt":
                        ReadXsltElement(attributes);
                        break;
                    case "xsltPackages":
                        break; // no action until later
                    case "xsd":
                        ReadXsdElement(attributes);
                        break;
                    case "resources":
                        _catalogFiles = [];
                        break;
                    case "collations":
                        break; // no action until later
                    case "localizations":
                        ReadLocalizationsElement(attributes);
                        break;
                    default:
                        Error(localName, null, null, null);
                        break;
                }
            }
            else if (_level == 2)
            {
                _subsection = localName;
                switch (_section)
                {
                    case "resources":
                        if (localName == "fileExtension")
                        {
                            ReadFileExtension(attributes);
                        }
                        break; // the others wait for EndElement
                    case "collations":
                        if (localName != "collation")
                        {
                            Error(localName, null, null, "collation");
                        }
                        else
                        {
                            ReadCollation(attributes);
                        }
                        break;
                    case "localizations":
                        if (localName != "localization")
                        {
                            Error(localName, null, null, "localization");
                        }
                        else
                        {
                            ReadLocalization(attributes);
                        }
                        break;
                    case "xslt":
                        if (localName == "extensionElement")
                        {
                            ReadExtensionElement(attributes);
                        }
                        else
                        {
                            Error(localName, null, null, null);
                        }
                        break;
                    case "xsltPackages":
                        if (localName == "package")
                        {
                            ReadXsltPackage(attributes);
                        }
                        break;
                }
            }
            else if (_level == 3 && _subsection == "package")
            {
                if (localName == "withParam")
                {
                    ReadWithParam(attributes, namespaces);
                }
                else
                {
                    Error(localName, null, null, null);
                }
            }
        }
        else
        {
            _errors.Add(new XmlProcessingIncident(
                "Configuration elements must be in namespace " + NamespaceConstant.SaxonConfiguration));
        }
        _level++;
    }

    private void StartConfiguration(string localName, IAttributeMap atts)
    {
        if (localName != "configuration")
        {
            Error(localName, null, null, "configuration");
        }
        var edition = atts.GetValue("edition") ?? "HE";
        switch (edition)
        {
            case "HE":
                TargetConfig = new Configuration();
                break;
            case "PE":
            case "EE":
                // Saxon-PE and Saxon-EE aren't ported (the Java fails to load their classes).
                _errors.Add(new XmlProcessingIncident("Configuration edition " + edition + " is not available in Saxon-HE"));
                TargetConfig = new Configuration();
                break;
            default:
                Error("configuration", "edition", edition, "HE|PE|EE");
                TargetConfig = new Configuration();
                break;
        }
        if (Logger is not null)
        {
            TargetConfig.Logger = Logger;
        }
        if (_baseConfiguration is not null)
        {
            TargetConfig.NamePool = _baseConfiguration.NamePool;
            TargetConfig.DocumentNumberAllocator = _baseConfiguration.DocumentNumberAllocator;
        }
        _packageLibrary = new PackageLibrary(TargetConfig.DefaultXsltCompilerInfo);
        var targetEdition = atts.GetValue("targetEdition");
        if (targetEdition is not null)
        {
            _packageLibrary.CompilerInfo.TargetEdition = targetEdition;
        }
        var label = atts.GetValue("label");
        if (label is not null)
        {
            TargetConfig.Label = label;
        }
    }

    // The attributes in no namespace with a value, by name, and "#element".
    private static Dictionary<string, string> NonEmptyAttributes(IAttributeMap atts, string element)
    {
        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in atts)
        {
            var value = a.Value;
            if (value.Length > 0 && a.NodeName.NamespaceUri.IsEmpty)
            {
                props[a.NodeName.LocalPart] = value;
            }
        }
        props["#element"] = element;
        return props;
    }

    private void ReportUnrecognized(Dictionary<string, string> props, string element)
    {
        var names = new string[props.Count];
        props.Keys.CopyTo(names, 0);
        Array.Sort(names, StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (name != "#element")
            {
                Error(element, name, props[name], "#unrecognized");
            }
        }
    }

    private void ReadGlobalElement(IAttributeMap atts)
    {
        var props = NonEmptyAttributes(atts, "global");
        // allowedProtocols="" means no protocols, which the feature calls "#none".
        foreach (var a in atts)
        {
            if (a.NodeName.NamespaceUri.IsEmpty && a.NodeName.LocalPart == "allowedProtocols" && a.Value.Length == 0)
            {
                props["allowedProtocols"] = "#none";
            }
        }
        ApplyProperty(props, "allowedProtocols", FeatureCode.AllowedProtocols, "JN");
        ApplyProperty(props, "allowExternalFunctions", FeatureCode.AllowExternalFunctions, "J");
        ApplyProperty(props, "allowImplausibleExpressions", FeatureCode.AllowImplausibleExpressions, "JN");
        ApplyProperty(props, "allowMultiThreading", FeatureCode.AllowMultithreading, "JN");
        ApplyProperty(props, "allowOldJavaUriFormat", FeatureCode.AllowOldJavaUriFormat, "J");
        ApplyProperty(props, "allowSyntaxExtensions", FeatureCode.AllowSyntaxExtensions, "JN");
        ApplyProperty(props, "collationUriResolver", FeatureCode.CollationUriResolverClass, "J");
        ApplyProperty(props, "collectionFinder", FeatureCode.CollectionFinderClass, "J");
        ApplyProperty(props, "compileWithTracing", FeatureCode.CompileWithTracing, "JN");
        ApplyProperty(props, "debugByteCode", ObsoleteProperty, "J");
        ApplyProperty(props, "debugByteCodeDirectory", ObsoleteProperty, "J");
        ApplyProperty(props, "defaultCollation", FeatureCode.DefaultCollation, "JN");
        ApplyProperty(props, "defaultCollection", FeatureCode.DefaultCollection, "JN");
        ApplyProperty(props, "defaultRegexEngine", FeatureCode.DefaultRegexEngine, "J");
        ApplyProperty(props, "displayByteCode", ObsoleteProperty, "J");
        ApplyProperty(props, "dtdValidation", FeatureCode.DtdValidation, "JN");
        ApplyProperty(props, "dtdValidationRecoverable", FeatureCode.DtdValidationRecoverable, "J");
        ApplyProperty(props, "eagerEvaluation", FeatureCode.EagerEvaluation, "JN");
        ApplyProperty(props, "entityResolver", FeatureCode.EntityResolverClass, "J");
        ApplyProperty(props, "environmentVariableResolver", FeatureCode.EnvironmentVariableResolverClass, "J");
        ApplyProperty(props, "errorListener", FeatureCode.ErrorListenerClass, "J");
        ApplyProperty(props, "expandAttributeDefaults", FeatureCode.ExpandAttributeDefaults, "JN");
        ApplyProperty(props, "generateByteCode", ObsoleteProperty, "J");
        ApplyProperty(props, "ignoreSAXSourceParser", FeatureCode.IgnoreSaxSourceParser, "J");
        ApplyProperty(props, "lazyConstructionMode", ObsoleteProperty, "JN");
        ApplyProperty(props, "lineNumbering", FeatureCode.LineNumbering, "JN");
        ApplyProperty(props, "markDefaultedAttributes", FeatureCode.MarkDefaultedAttributes, "J");
        ApplyProperty(props, "maxCompiledClasses", ObsoleteProperty, "J");
        ApplyProperty(props, "monitorHotSpotByteCode", ObsoleteProperty, "J");
        ApplyProperty(props, "optimizationLevel", FeatureCode.OptimizationLevel, "JN");
        ApplyProperty(props, "parser", FeatureCode.SourceParserClass, "J");
        ApplyProperty(props, "preEvaluateDoc", FeatureCode.PreEvaluateDocFunction, "JN");
        ApplyProperty(props, "recognizeUriQueryParameters", FeatureCode.RecognizeUriQueryParameters, "JN");
        ApplyProperty(props, "regexBacktrackingLimit", FeatureCode.RegexBacktrackingLimit, "JN");
        ApplyProperty(props, "resourceResolver", FeatureCode.ResourceResolverClass, "J");
        ApplyProperty(props, "retainNodeForDiagnostics", FeatureCode.RetainNodeForDiagnostics, "JN");
        ApplyProperty(props, "schemaValidation", FeatureCode.SchemaValidationMode, "JN");
        ApplyProperty(props, "serializerFactory", FeatureCode.SerializerFactoryClass, "J");
        ApplyProperty(props, "sourceResolver", FeatureCode.SourceResolverClass, "J");
        ApplyProperty(props, "stableCollectionUri", FeatureCode.StableCollectionUri, "JN");
        ApplyProperty(props, "stableUnparsedText", FeatureCode.StableUnparsedText, "JN");
        ApplyProperty(props, "standardErrorOutputFile", FeatureCode.StandardErrorOutputFile, "JN");
        ApplyProperty(props, "streamability", FeatureCode.Streamability, "JN");
        ApplyProperty(props, "streamingFallback", FeatureCode.StreamingFallback, "JN");
        ApplyProperty(props, "stripSpace", FeatureCode.StripWhitespace, "JN");
        ApplyProperty(props, "styleParser", FeatureCode.StyleParserClass, "J");
        ApplyProperty(props, "suppressEvaluationExpiryWarning", FeatureCode.SuppressEvaluationExpiryWarning, "JN");
        ApplyProperty(props, "suppressXPathWarnings", FeatureCode.SuppressXpathWarnings, "JN");
        ApplyProperty(props, "suppressXsltNamespaceCheck", FeatureCode.SuppressXsltNamespaceCheck, "JN");
        ApplyProperty(props, "thresholdForFunctionInlining", FeatureCode.ThresholdForFunctionInlining, "JN");
        ApplyProperty(props, "thresholdForHotspotByteCode", ObsoleteProperty, "J");
        ApplyProperty(props, "timing", FeatureCode.Timing, "JN");
        ApplyProperty(props, "traceExternalFunctions", FeatureCode.TraceExternalFunctions, "JN");
        ApplyProperty(props, "traceListener", FeatureCode.TraceListenerClass, "J");
        ApplyProperty(props, "traceListenerOutputFile", FeatureCode.TraceListenerOutputFile, "JN");
        ApplyProperty(props, "traceOptimizerDecisions", FeatureCode.TraceOptimizerDecisions, "JN");
        ApplyProperty(props, "treeModel", FeatureCode.TreeModelName, "JN");
        // Two spellings are accepted (Saxon bug 6201); the schema's is "unparsedTextURIResolver".
        ApplyProperty(props, "unparsedTextUriResolver", FeatureCode.UnparsedTextUriResolverClass, "J");
        ApplyProperty(props, "unparsedTextURIResolver", FeatureCode.UnparsedTextUriResolverClass, "J");
        ApplyProperty(props, "uriResolver", FeatureCode.UriResolverClass, "J");
        ApplyProperty(props, "usePiDisableOutputEscaping", FeatureCode.UsePiDisableOutputEscaping, "JN");
        ApplyProperty(props, "useTypedValueCache", FeatureCode.UseTypedValueCache, "JN");
        ApplyProperty(props, "validationComments", FeatureCode.ValidationComments, "JN");
        ApplyProperty(props, "validationWarnings", FeatureCode.ValidationWarnings, "JN");
        ApplyProperty(props, "versionOfXml", FeatureCode.XmlVersion, "J");
        ApplyProperty(props, "xInclude", FeatureCode.Xinclude, "J");
        ApplyProperty(props, "xpathVersionForXsd", FeatureCode.XpathVersionForXsd, "JN");
        ApplyProperty(props, "xpathVersionForXslt", FeatureCode.XpathVersionForXslt, "JN");
        ApplyProperty(props, "zipUriPattern", FeatureCode.ZipUriPattern, "JN");
        ReportUnrecognized(props, "global");
    }

    // Not ported: checkPlatform, which is always true in the Java (SaxonCS turns away the
    // Java-only properties); the port reads them all.
    private void ApplyProperty(Dictionary<string, string> props, string attributeName, int featureCode, string flags)
    {
        _ = flags;
        if (!props.TryGetValue(attributeName, out var value))
        {
            return;
        }
        var element = props["#element"];
        if (featureCode == ObsoleteProperty)
        {
            Error(element, attributeName, value, "#obsolete");
            props.Remove(attributeName);
            return;
        }
        try
        {
            TargetConfig!.SetConfigurationProperty(FeatureIndex.GetData(featureCode)!.Uri, value);
            props.Remove(attributeName);
        }
        catch (NotSupportedException e)
        {
            // New in the port: a feature the port doesn't have.
            Error(element, attributeName, value, "Property " + attributeName + " is not available in the port");
            _ = e;
        }
        catch (ArgumentException e)
        {
            var message = e.Message;
            if (message.StartsWith(attributeName, StringComparison.Ordinal))
            {
                message = message.Replace(attributeName, "Value");
            }
            if (message.StartsWith("Unknown configuration property", StringComparison.Ordinal))
            {
                message = "Property " + attributeName + " is not available in Saxon-" + TargetConfig!.EditionCode;
            }
            Error(element, attributeName, value, message);
        }
    }

    private void ReadSerializationElement(IAttributeMap atts, NamespaceMap nsMap)
    {
        var props = new OutputProperties();
        foreach (var a in atts)
        {
            var value = a.Value;
            if (value.Length == 0)
            {
                continue;
            }
            try
            {
                ResultDocument.SetSerializationProperty(props, a.NodeName.NamespaceUri, a.NodeName.LocalPart,
                    value, nsMap, false, TargetConfig!);
            }
            catch (XPathException e)
            {
                _errors.Add(new XmlProcessingException(e));
            }
        }
        TargetConfig!.DefaultSerializationProperties = props;
    }

    private void ReadCollation(IAttributeMap atts)
    {
        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        string? collationUri = null;
        foreach (var a in atts)
        {
            var value = a.Value;
            if (!a.NodeName.NamespaceUri.IsEmpty || value.Length == 0)
            {
                continue;
            }
            if (a.NodeName.LocalPart == "uri")
            {
                collationUri = value;
            }
            else
            {
                props[a.NodeName.LocalPart] = value;
            }
        }
        if (collationUri is null)
        {
            // The Java goes on to register the collation under a null URI.
            _errors.Add(new XmlProcessingIncident("collation specified with no uri"));
            return;
        }
        IStringCollator? collator = null;
        try
        {
            collator = CollationFactory.MakeCollation(TargetConfig!, collationUri, props);
        }
        catch (XPathException e)
        {
            // The Java goes on to register a null collator.
            _errors.Add(new XmlProcessingIncident(e.Message));
            return;
        }
        TargetConfig!.RegisterCollation(collationUri, collator);
    }

    private void ReadLocalizationsElement(IAttributeMap atts)
    {
        foreach (var a in atts)
        {
            if (!a.NodeName.NamespaceUri.IsEmpty || a.Value.Length == 0)
            {
                continue;
            }
            if (a.NodeName.LocalPart == "defaultLanguage")
            {
                TargetConfig!.SetConfigurationProperty(FeatureKeys.DefaultLanguage, a.Value);
            }
            if (a.NodeName.LocalPart == "defaultCountry")
            {
                TargetConfig!.SetConfigurationProperty(FeatureKeys.DefaultCountry, a.Value);
            }
        }
    }

    private void ReadLocalization(IAttributeMap atts)
    {
        string? lang = null;
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in atts)
        {
            if (!a.NodeName.NamespaceUri.IsEmpty || a.Value.Length == 0)
            {
                continue;
            }
            if (a.NodeName.LocalPart == "lang")
            {
                lang = a.Value;
            }
            else
            {
                properties[a.NodeName.LocalPart] = a.Value;
            }
        }
        if (lang is not null)
        {
            TargetConfig!.LocalizerFactory?.SetLanguageProperties(lang, properties);
        }
    }

    private void ReadFileExtension(IAttributeMap atts)
    {
        var extension = atts.GetValue("extension");
        var mediaType = atts.GetValue("mediaType");
        if (extension is null)
        {
            Error("fileExtension", "extension", null, null);
        }
        if (mediaType is null)
        {
            Error("fileExtension", "mediaType", null, null);
        }
        if (extension is not null && mediaType is not null)
        {
            TargetConfig!.RegisterFileExtension(extension, mediaType);
        }
    }

    /// <summary>Reads an XSLT extension element's details: an error in Saxon-HE (Saxon-PE reads them).</summary>
    /// <param name="atts">The attributes of the <c>extensionElement</c> element.</param>
    protected virtual void ReadExtensionElement(IAttributeMap atts)
    {
        _errors.Add(new XmlProcessingIncident("Extension elements are not available in Saxon" +
                                              SaxonVersion.SoftwarePlatform + "-" + TargetConfig!.EditionCode));
    }

    /// <summary>Reads a <c>package</c> of <c>xsltPackages</c> into the package library.</summary>
    /// <param name="atts">The attributes of the <c>package</c> element.</param>
    protected virtual void ReadXsltPackage(IAttributeMap atts)
    {
        var name = atts.GetValue("name");
        if (name is null)
        {
            var attName = "exportLocation";
            var location = atts.GetValue("exportLocation");
            if (location is null)
            {
                attName = "sourceLocation";
                location = atts.GetValue("sourceLocation");
            }
            if (location is null)
            {
                Error("package", attName, null, null);
                return;
            }
            JavaUri uri;
            try
            {
                uri = ResolveUri.MakeAbsolute(location, SystemId);
            }
            catch (FormatException)
            {
                Error("package", attName, location, "Requires a valid URI.");
                return;
            }
            try
            {
                _packageLibrary!.AddPackage(new FileInfo(JavaFile.FromUri(uri)));
            }
            catch (XPathException e)
            {
                Error(e);
            }
        }
        else
        {
            var version = atts.GetValue("version") ?? "1";
            VersionedPackageName vpn;
            try
            {
                vpn = new VersionedPackageName(name, version);
            }
            catch (XPathException)
            {
                Error("package", "version", version, null);
                _currentPackage = null;
                return;
            }
            var details = new PackageDetails(vpn);
            _currentPackage = details;
            var sourceLoc = atts.GetValue("sourceLocation");
            if (sourceLoc is not null)
            {
                try
                {
                    details.SourceLocation = new StreamSource { SystemId = ResolveUri.MakeAbsolute(sourceLoc, SystemId).ToString() };
                }
                catch (FormatException)
                {
                    Error("package", "sourceLocation", sourceLoc, "Requires a valid URI.");
                }
            }
            var exportLoc = atts.GetValue("exportLocation");
            if (exportLoc is not null)
            {
                try
                {
                    details.ExportLocation = new StreamSource { SystemId = ResolveUri.MakeAbsolute(exportLoc, SystemId).ToString() };
                }
                catch (FormatException)
                {
                    Error("package", "exportLocation", exportLoc, "Requires a valid URI.");
                }
            }
            var priority = atts.GetValue("priority");
            if (priority is not null)
            {
                if (int.TryParse(priority, System.Globalization.NumberStyles.AllowLeadingSign,
                        System.Globalization.CultureInfo.InvariantCulture, out var p))
                {
                    details.Priority = p;
                }
                else
                {
                    Error("package", "priority", priority, "Requires an integer.");
                }
            }
            details.BaseName = atts.GetValue("base");
            details.ShortName = atts.GetValue("shortName");
            _packageLibrary!.AddPackage(details);
        }
    }

    /// <summary>Reads a static parameter (<c>withParam</c>) of the current package.</summary>
    /// <param name="atts">The attributes of the <c>withParam</c> element.</param>
    /// <param name="nsMap">The namespaces in scope, for the name and the expression.</param>
    protected virtual void ReadWithParam(IAttributeMap atts, NamespaceMap nsMap)
    {
        if (_currentPackage is null)
        {
            // The package had no name, or an invalid version (already an error).
            return;
        }
        if (_currentPackage.ExportLocation is not null)
        {
            Error("withParam", null, null, "Not allowed when @exportLocation exists");
        }
        var name = atts.GetValue("name");
        if (name is null)
        {
            Error("withParam", "name", null, null);
            return;
        }
        var qp = new QNameParser(nsMap).WithAcceptEQName(true, 40);
        StructuredQName qName;
        try
        {
            qName = qp.Parse(name, NamespaceUri.Null);
        }
        catch (XPathException)
        {
            Error("withParam", "name", name, "Requires valid QName");
            return;
        }
        var select = atts.GetValue("select");
        if (select is null)
        {
            Error("withParam", "select", null, null);
            return;
        }
        var env = new IndependentContext(TargetConfig!);
        env.SetNamespaceResolver(nsMap);
        IGroundedValue value;
        try
        {
            // Java bug 139: the Java parses the expression and evaluates it without type-checking
            // it, so an arithmetic expression (which gets its calculator then) fails with
            // NullPointerException. The port compiles it as an XPath expression is compiled.
            var exp = new XPathEvaluator(TargetConfig!) { StaticContext = env }.CreateExpression(select);
            value = SequenceTool.ToGroundedValue(exp.Iterate(exp.CreateDynamicContext()));
        }
        catch (XPathException e)
        {
            Error(e);
            return;
        }
        _currentPackage.StaticParams ??= new Dictionary<StructuredQName, IGroundedValue>();
        _currentPackage.StaticParams[qName] = value;
    }

    private void ReadXQueryElement(IAttributeMap atts)
    {
        var props = NonEmptyAttributes(atts, "xquery");
        ApplyProperty(props, "allowUpdate", FeatureCode.XqueryAllowUpdate, "JN");
        ApplyProperty(props, "constructionMode", FeatureCode.XqueryConstructionMode, "JN");
        ApplyProperty(props, "defaultElementNamespace", FeatureCode.XqueryDefaultElementNamespace, "JN");
        ApplyProperty(props, "defaultFunctionNamespace", FeatureCode.XqueryDefaultFunctionNamespace, "JN");
        ApplyProperty(props, "emptyLeast", FeatureCode.XqueryEmptyLeast, "JN");
        ApplyProperty(props, "inheritNamespaces", FeatureCode.XqueryInheritNamespaces, "JN");
        ApplyProperty(props, "moduleUriResolver", FeatureCode.ModuleUriResolverClass, "J");
        ApplyProperty(props, "multipleModuleImports", FeatureCode.XqueryMultipleModuleImports, "JN");
        ApplyProperty(props, "preserveBoundarySpace", FeatureCode.XqueryPreserveBoundarySpace, "JN");
        ApplyProperty(props, "preserveNamespaces", FeatureCode.XqueryPreserveNamespaces, "JN");
        ApplyProperty(props, "requiredContextItemType", FeatureCode.XqueryRequiredContextItemType, "JN");
        ApplyProperty(props, "schemaAware", FeatureCode.XquerySchemaAware, "JN");
        ApplyProperty(props, "staticErrorListener", FeatureCode.XqueryStaticErrorListenerClass, "J");
        ApplyProperty(props, "version", FeatureCode.XqueryVersion, "JN");
        ReportUnrecognized(props, "xquery");
    }

    private void ReadXsltElement(IAttributeMap atts)
    {
        var props = NonEmptyAttributes(atts, "xslt");
        ApplyProperty(props, "disableXslEvaluate", FeatureCode.DisableXslEvaluate, "JN");
        ApplyProperty(props, "enableAssertions", FeatureCode.XsltEnableAssertions, "JN");
        ApplyProperty(props, "initialMode", FeatureCode.XsltInitialMode, "JN");
        ApplyProperty(props, "initialTemplate", FeatureCode.XsltInitialTemplate, "JN");
        ApplyProperty(props, "messageEmitter", ObsoleteProperty, "J");
        ApplyProperty(props, "outputUriResolver", FeatureCode.OutputUriResolverClass, "J");
        ApplyProperty(props, "recoveryPolicy", ObsoleteProperty, "JN");
        ApplyProperty(props, "resultDocumentThreads", FeatureCode.ResultDocumentThreads, "JN");
        ApplyProperty(props, "schemaAware", FeatureCode.XsltSchemaAware, "JN");
        ApplyProperty(props, "staticErrorListener", FeatureCode.XsltStaticErrorListenerClass, "J");
        ApplyProperty(props, "staticUriResolver", FeatureCode.XsltStaticUriResolverClass, "J");
        ApplyProperty(props, "strictStreamability", FeatureCode.StrictStreamability, "JN");
        ApplyProperty(props, "styleParser", FeatureCode.StyleParserClass, "J");
        ApplyProperty(props, "version", FeatureCode.XsltVersion, "JN");
        ApplyProperty(props, "versionWarning", ObsoleteProperty, "JN");
        ReportUnrecognized(props, "xslt");
    }

    private void ReadXsdElement(IAttributeMap atts)
    {
        var props = NonEmptyAttributes(atts, "xsd");
        ApplyProperty(props, "allowUnresolvedSchemaComponents", FeatureCode.AllowUnresolvedSchemaComponents, "JN");
        ApplyProperty(props, "assertionsCanSeeComments", FeatureCode.AssertionsCanSeeComments, "JN");
        ApplyProperty(props, "implicitSchemaImports", FeatureCode.ImplicitSchemaImports, "JN");
        ApplyProperty(props, "multipleSchemaImports", FeatureCode.MultipleSchemaImports, "JN");
        ApplyProperty(props, "occurrenceLimits", FeatureCode.OccurrenceLimits, "JN");
        ApplyProperty(props, "schemaUriResolver", FeatureCode.SchemaUriResolverClass, "J");
        ApplyProperty(props, "thresholdForCompilingTypes", ObsoleteProperty, "JN");
        ApplyProperty(props, "useXsiSchemaLocation", FeatureCode.UseXsiSchemaLocation, "JN");
        ApplyProperty(props, "version", FeatureCode.XsdVersion, "JN");
        ReportUnrecognized(props, "xsd");
    }

    private void Error(string element, string? attribute, string? actual, string? required)
    {
        XmlProcessingIncident err;
        if (attribute is null)
        {
            err = required == "#obsolete"
                ? new XmlProcessingIncident("Obsolete configuration element " + element).AsWarning()
                : new XmlProcessingIncident("Invalid configuration element " + element);
        }
        else if (actual is null)
        {
            err = new XmlProcessingIncident("Missing configuration property " + element + "/@" + attribute);
        }
        else if (required == "#unrecognized")
        {
            err = new XmlProcessingIncident("Unrecognized configuration property " + element + "/@" + attribute);
        }
        else if (required == "#obsolete")
        {
            err = new XmlProcessingIncident("Obsolete configuration property " + element + "/@" + attribute).AsWarning();
        }
        else if (required is not null && required.Contains("is not available in"))
        {
            err = new XmlProcessingIncident("Configuration property " + element + "/@" + attribute + ": " + required);
        }
        else
        {
            err = new XmlProcessingIncident("Invalid configuration property " + element + "/@" + attribute +
                                            ". Supplied value: '" + actual + "'; required: '" + (required ?? "null") + "'");
        }
        _errors.Add(err);
    }

    /// <summary>Records an error found while reading the file.</summary>
    /// <param name="err">The error.</param>
    protected void Error(XPathException err) => _errors.Add(new XmlProcessingException(err));

    /// <summary>Records that a class named in the file can't be used.</summary>
    /// <param name="element">The element.</param>
    /// <param name="attribute">The attribute, or null for the element's content.</param>
    /// <param name="actual">The class name given.</param>
    /// <param name="required">The type the class must have.</param>
    /// <param name="cause">Why it can't be used.</param>
    protected void ErrorClass(string element, string? attribute, string actual, System.Type required, Exception? cause)
    {
        _errors.Add(new XmlProcessingIncident("Invalid configuration property " + element +
                                              (attribute is null ? "" : "/@" + attribute) +
                                              ". Supplied value '" + actual +
                                              "', required value is the name of a class that implements '" +
                                              required.FullName + "'")
        { Cause = cause });
    }

    /// <inheritdoc/>
    public void EndElement()
    {
        var localName = _localNameStack.Pop();
        if (_level == 3 && _section == "resources")
        {
            var content = _buffer.ToString();
            if (content.Length > 0)
            {
                switch (localName)
                {
                    case "externalObjectModel":
                        // The port has no external object models.
                        ErrorClass("externalObjectModel", null, content, typeof(object),
                            new NotSupportedException("External object models are not available in the port"));
                        break;
                    case "extensionFunction":
                        try
                        {
                            var function = InstantiateClass<ExtensionFunctionDefinition>(content);
                            TargetConfig!.RegisterExtensionFunction(function);
                        }
                        catch (Exception e) when (e is ArgumentException or InvalidCastException or XPathException)
                        {
                            ErrorClass("extensionFunction", null, content, typeof(ExtensionFunctionDefinition), e);
                        }
                        break;
                    case "schemaDocument":
                    case "schemaComponentModel":
                        Error(localName, null, null, "#obsolete");
                        break;
                    case "catalogFile":
                        _catalogFiles!.Add(JavaUri.Create(SystemId!).Resolve(content).ToString());
                        break;
                    case "fileExtension":
                        break; // done in StartElement
                    default:
                        Error(localName, null, null, null);
                        break;
                }
            }
        }
        if (_level == 2 && localName == "resources" && _catalogFiles!.Count != 0)
        {
            ObtainCatalogResolver().SetFeature(ResolverFeatures.CatalogFiles, _catalogFiles);
        }
        _level--;
        _buffer.Clear();
    }

    // The catalog resolver to give the catalog files to. The Java's default resource resolver is a
    // CatalogResourceResolver; the port's is null, so one is made. Java bug 141: the Java gives
    // the files only to a CatalogResourceResolver that is the configuration's resolver itself, so
    // after allowedProtocols (which wraps it) they are dropped; the port looks inside the wrapper.
    private CatalogResourceResolver ObtainCatalogResolver()
    {
        var config = TargetConfig!;
        switch (config.ResourceResolver)
        {
            case CatalogResourceResolver crr:
                return crr;
            case ProtocolRestrictor.RestrictedResourceResolver { Next: CatalogResourceResolver inner }:
                return inner;
            case ProtocolRestrictor.RestrictedResourceResolver { Next: null } restricted:
                {
                    var made = NewCatalogResolver(config);
                    config.ResourceResolver = restricted.Restrictor.AsResourceResolver(made);
                    return made;
                }
            case null:
                {
                    var made = NewCatalogResolver(config);
                    config.ResourceResolver = made;
                    return made;
                }
            default:
                // Some other resolver: the catalog files go to one nobody asks (as in the Java).
                return NewCatalogResolver(config);
        }
    }

    private static CatalogResourceResolver NewCatalogResolver(Configuration config) =>
        new(new CatalogManager { Logger = config.Logger });

    // Java Configuration.getInstance: a class by name, made with its constructor of no arguments.
    private static T InstantiateClass<T>(string className) where T : class
    {
        System.Type type;
        object? obj;
        try
        {
            type = System.Type.GetType(className, throwOnError: true)!;
            obj = Activator.CreateInstance(type);
        }
        catch (Exception e) when (e is TypeLoadException or FileNotFoundException or MissingMethodException
                                      or System.Reflection.TargetInvocationException or MemberAccessException)
        {
            throw new XPathException("Failed to load " + className, e);
        }
        return obj as T ?? throw new InvalidCastException(className + " is not a " + typeof(T).Name);
    }
}
