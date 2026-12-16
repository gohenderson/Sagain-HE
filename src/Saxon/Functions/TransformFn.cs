// Ported from net/sf/saxon/functions/TransformFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Collections.Concurrent;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Value;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Functions;

/// <summary>
/// <c>fn:transform</c>: runs an XSLT transformation, compiled from the stylesheet the options
/// name, and gives a map of its results. (Java <c>TransformFn</c>.)
/// </summary>
/// <remarks>
/// The transformation runs in the caller's configuration, or with the Saxon vendor option
/// <c>saxon:configuration</c> in one read from that configuration file. Not ported: schema validation of the
/// source (Saxon-HE has no schemas), streaming and tracing. As in the Java, the compiler and
/// the transformation get the caller's resource resolver.
/// </remarks>
internal class TransformFn : SystemFunction, ICallable
{
    private static readonly string[] TransformOptionNames30 =
    [
        "package-name", "package-version", "package-node", "package-location", "static-params", "global-context-item",
        "template-params", "tunnel-params", "initial-function", "function-params",
        "enable-assertions",
    ];

    private const string DummyBaseOutputUriScheme = "dummy";

    private static bool IsTransformOptionName30(string str) => Array.IndexOf(TransformOptionNames30, str) >= 0;

    /// <summary>The options <c>fn:transform</c> accepts, with their types.</summary>
    /// <param name="version">The language version.</param>
    /// <returns>The options parameter.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var op = new OptionsParameter(version);
        op.AddAllowedOption("base-output-uri", SequenceType.SingleString);
        op.AddAllowedOption("cache", SequenceType.SingleBoolean);
        op.AddAllowedOption("delivery-format", SequenceType.SingleString);
        op.AddAllowedOption("enable-assertions", SequenceType.SingleBoolean);
        op.AddAllowedOption("enable-messages", SequenceType.SingleBoolean);
        op.AddAllowedOption("enable-trace", SequenceType.SingleBoolean);
        op.AddAllowedOption("function-params", ArrayItemType.SingleArray);
        op.AddAllowedOption("global-context-item", SequenceType.SingleItem);
        op.AddAllowedOption("initial-function", BuiltInAtomicType.QName.One());
        op.AddAllowedOption("initial-match-selection", SequenceType.AnySequence);
        op.AddAllowedOption("initial-mode", BuiltInAtomicType.QName.One());
        op.AddAllowedOption("initial-template", BuiltInAtomicType.QName.One());
        op.AddAllowedOption("package-location", SequenceType.SingleString);
        op.AddAllowedOption("package-name", SequenceType.SingleString);
        op.AddAllowedOption("package-node", SequenceType.SingleNode);
        op.AddAllowedOption("package-version", SequenceType.SingleString);
        op.AddAllowedOption("post-process", SequenceType.MakeSequenceType(
            new SpecificFunctionType([SequenceType.SingleString, SequenceType.AnySequence], SequenceType.AnySequence),
            StaticProperty.ExactlyOne));
        op.AddAllowedOption("requested-properties", MapType.AnyMapType.One());
        op.AddAllowedOption("serialization-params", MapType.AnyMapType.One());
        op.AddAllowedOption("source-location", SequenceType.SingleString); // Saxon extension (feature 3619)
        op.AddAllowedOption("source-node", SequenceType.SingleNode);
        op.AddAllowedOption("static-params", MapType.AnyMapType.One());
        op.AddAllowedOption("stylesheet-base-uri", SequenceType.SingleString);
        op.AddAllowedOption("stylesheet-location", SequenceType.SingleString);
        op.AddAllowedOption("stylesheet-node", SequenceType.SingleNode);
        op.AddAllowedOption("stylesheet-params", MapType.AnyMapType.One());
        op.AddAllowedOption("stylesheet-text", SequenceType.SingleString);
        op.AddAllowedOption("template-params", MapType.AnyMapType.One());
        op.AddAllowedOption("tunnel-params", MapType.AnyMapType.One());
        op.AddAllowedOption("vendor-options", MapType.AnyMapType.One());
        op.AddAllowedOption("xslt-version", BuiltInAtomicType.Decimal.One());
        return op;
    }

    private static void CheckTransformOptions(Dictionary<string, IGroundedValue> options, int languageVersion)
    {
        if (options.Count == 0)
        {
            throw new XPathException("No transformation options supplied", "FOXT0002");
        }
        foreach (var keyName in options.Keys)
        {
            if (IsTransformOptionName30(keyName) && languageVersion < 30)
            {
                throw new XPathException("The transform option " + keyName + " is only available when using an XSLT 3.0 processor", "FOXT0002");
            }
        }
    }

    private static string CheckStylesheetMutualExclusion30(Dictionary<string, IGroundedValue> map)
    {
        var styleOption = ExactlyOneOf(map, "stylesheet-location", "stylesheet-node", "stylesheet-text",
                                       "package-name", "package-node", "package-location");
        if (styleOption == "package-location")
        {
            throw new XPathException("The transform option " + styleOption + " is not implemented in Saxon", "FOXT0002");
        }
        return styleOption;
    }

    private static string? OneOf(Dictionary<string, IGroundedValue> map, params string[] keys)
    {
        string? found = null;
        foreach (var s in keys)
        {
            if (map.ContainsKey(s))
            {
                if (found is not null)
                {
                    throw new XPathException(
                        "The following transform options are mutually exclusive: " + Enumerate(keys), "FOXT0002");
                }
                found = s;
            }
        }
        return found;
    }

    // The Java's error has no code (SAXON-BUGS.md); the specification's is FOXT0002.
    private static string ExactlyOneOf(Dictionary<string, IGroundedValue> map, params string[] keys) =>
        OneOf(map, keys) ?? throw new XPathException("One of the following transform options must be present: " + Enumerate(keys), "FOXT0002");

    private static string Enumerate(params string[] keys) => string.Join(" | ", keys);

    private static string? CheckInvocationMutualExclusion30(Dictionary<string, IGroundedValue> map) =>
        OneOf(map, "initial-mode", "initial-template", "initial-function");

    private static void Unsuitable(string option, string value) =>
        throw new XPathException("No XSLT processor is available with xsl:" + option + " = " + value, "FOXT0001");

    private static bool AsBoolean(AtomicValue value)
    {
        if (value is BooleanValue b)
        {
            return b.BoolValue;
        }
        if (value is StringValue)
        {
            var s = Whitespace.NormalizeWhitespace(value.UnicodeStringValue).ToString();
            if (s is "yes" or "true" or "1")
            {
                return true;
            }
            if (s is "no" or "false" or "0")
            {
                return false;
            }
        }
        throw new XPathException("Unrecognized boolean value " + value, "FOXT0002");
    }

    // Saxon-HE has no licensed features, so a schema-aware or streaming processor is never
    // available, and turning those off changes nothing.
    private static void SetRequestedProperties(Dictionary<string, IGroundedValue> options, XsltCompiler xsltCompiler)
    {
        var requestedProps = (MapItem)options["requested-properties"].Head()!;
        foreach (var kvp in requestedProps.KeyValuePairs())
        {
            var option = kvp.Key;
            var optionName = ((QNameValue)option).StructuredQName;
            var value = (AtomicValue)kvp.Value.Head()!;
            if (!optionName.HasUri(NamespaceUri.Xslt))
            {
                continue;
            }
            var val = value.StringValue;
            switch (optionName.LocalPart)
            {
                case "vendor-url":
                    if (!(val.Contains("saxonica.com") || val == "Saxonica"))
                    {
                        Unsuitable("vendor-url", val);
                    }
                    break;
                case "product-name":
                    if (val != "SAXON")
                    {
                        // The Java names the option vendor-url here (SAXON-BUGS.md).
                        Unsuitable("product-name", val);
                    }
                    break;
                case "product-version":
                    if (!SaxonVersion.ProductVersion.StartsWith(val, StringComparison.Ordinal))
                    {
                        Unsuitable("product-version", val);
                    }
                    break;
                case "is-schema-aware":
                    if (AsBoolean(value))
                    {
                        Unsuitable("is-schema-aware", val);
                    }
                    break;
                case "supports-serialization":
                case "supports-backwards-compatibility":
                case "supports-namespace-axis":
                case "supports-higher-order-functions":
                    if (!AsBoolean(value))
                    {
                        Unsuitable(optionName.LocalPart, val);
                    }
                    break;
                case "supports-streaming":
                    if (AsBoolean(value))
                    {
                        Unsuitable("supports-streaming", val);
                    }
                    break;
                case "supports-dynamic-evaluation":
                    if (!AsBoolean(value))
                    {
                        // The Java sets Feature.DISABLE_XSL_EVALUATE on the processor, whose
                        // configuration is the caller's, so xsl:evaluate stays disabled for every
                        // later compilation (SAXON-BUGS.md); the port disables it for this
                        // transformation's compiler only.
                        xsltCompiler.UnderlyingCompilerInfo.IsXslEvaluateDisabled = true;
                    }
                    break;
                case "xpath-version":
                    if (!double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var xp) || xp > 3.1)
                    {
                        Unsuitable("xpath-version", val);
                    }
                    break;
                case "xsd-version":
                    if (!double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var xsd) || xsd > 1.1)
                    {
                        Unsuitable("xsd-version", val);
                    }
                    break;
            }
        }
    }

    private static void SetStaticParams(Dictionary<string, IGroundedValue> options, XsltCompiler xsltCompiler)
    {
        var staticParamsMap = (MapItem)options["static-params"].Head()!;
        foreach (var kvp in staticParamsMap.KeyValuePairs())
        {
            if (kvp.Key is not QNameValue q)
            {
                throw new XPathException("Parameter names in static-params must be supplied as QNames", "FOXT0002");
            }
            xsltCompiler.SetParameter(new QName(q.StructuredQName), XdmValue.Wrap(kvp.Value));
        }
    }

    private XsltExecutable GetStylesheet(Dictionary<string, IGroundedValue> options, XsltCompiler xsltCompiler,
                                         string styleOptionStr, IXPathContext context)
    {
        var styleOptionItem = options[styleOptionStr].Head()!;
        JavaUri? stylesheetBaseUri = null;
        if (options.TryGetValue("stylesheet-base-uri", out var seq))
        {
            var styleBaseUri = seq.Head()!.StringValue;
            try
            {
                stylesheetBaseUri = JavaUri.Create(styleBaseUri);
                if (!stylesheetBaseUri.IsAbsolute)
                {
                    stylesheetBaseUri = JavaUri.Create(StaticBaseUriString ?? "").Resolve(styleBaseUri);
                }
            }
            catch (FormatException e)
            {
                // Java's URI.create throws an IllegalArgumentException
                throw new XPathException("Invalid stylesheet-base-uri " + styleBaseUri + ": " + e.Message);
            }
        }
        var compileErrors = new List<IXmlProcessingError>();
        var originalReporter = xsltCompiler.UnderlyingErrorReporter;
        xsltCompiler.UnderlyingErrorReporter = new TransformErrorReporter(compileErrors, originalReporter);
        var cacheable = !options.ContainsKey("static-params");
        if (options.TryGetValue("cache", out var cacheOption))
        {
            cacheable &= ((BooleanValue)cacheOption.Head()!).BoolValue;
        }
        var cache = context.Controller!.StylesheetCache;
        XsltExecutable? executable = null;
        var config = xsltCompiler.Processor.Implementation;
        switch (styleOptionStr)
        {
            case "stylesheet-location":
                var stylesheetLocation = styleOptionItem.StringValue;
                if (cacheable)
                {
                    executable = cache.GetStylesheetByLocation(stylesheetLocation);
                }
                if (executable is null)
                {
                    Source? style;
                    try
                    {
                        var @base = StaticBaseUriString;
                        var request = new ResourceRequest
                        {
                            BaseUri = @base,
                            RelativeUri = stylesheetLocation,
                            Uri = ResolveUri.MakeAbsolute(stylesheetLocation, @base).ToString(),
                            Nature = ResourceRequest.XsltNature,
                            Purpose = ResourceRequest.AnyPurpose,
                        };
                        style = request.Resolve(xsltCompiler.ResourceResolver, config.ResourceResolver, new DirectResourceResolver(config));
                    }
                    catch (FormatException e)
                    {
                        throw new XPathException("Failed to resolve stylesheet-location in fn:transform: " + e.Message);
                    }
                    try
                    {
                        executable = xsltCompiler.Compile(style!);
                    }
                    catch (SaxonApiException e)
                    {
                        throw ReportCompileError(e, compileErrors);
                    }
                    if (cacheable)
                    {
                        cache.SetStylesheetByLocation(stylesheetLocation, executable);
                    }
                }
                break;
            case "stylesheet-node":
            case "package-node":
                var stylesheetNode = (INodeInfo)styleOptionItem;
                if (stylesheetBaseUri is not null && stylesheetNode.BaseUri != stylesheetBaseUri.ToAsciiString())
                {
                    var newBaseUri = stylesheetBaseUri.ToAsciiString();
                    var rebased = new RebasedDocument(stylesheetNode.TreeInfo, _ => newBaseUri, _ => newBaseUri);
                    stylesheetNode = rebased.RootNode;
                }
                if (cacheable)
                {
                    executable = cache.GetStylesheetByNode(stylesheetNode);
                }
                if (executable is null)
                {
                    var source = new NodeSource(stylesheetNode);
                    if (stylesheetBaseUri is not null)
                    {
                        source.SystemId = stylesheetBaseUri.ToAsciiString();
                    }
                    try
                    {
                        executable = xsltCompiler.Compile(source);
                    }
                    catch (SaxonApiException e)
                    {
                        throw ReportCompileError(e, compileErrors);
                    }
                    if (cacheable)
                    {
                        cache.SetStylesheetByNode(stylesheetNode, executable);
                    }
                }
                break;
            case "stylesheet-text":
                var stylesheetText = styleOptionItem.StringValue;
                if (cacheable)
                {
                    executable = cache.GetStylesheetByText(stylesheetText);
                }
                if (executable is null)
                {
                    var style = new StreamSource(new StringReader(stylesheetText), stylesheetBaseUri?.ToAsciiString());
                    try
                    {
                        executable = xsltCompiler.Compile(style);
                    }
                    catch (SaxonApiException e)
                    {
                        throw ReportCompileError(e, compileErrors);
                    }
                    if (cacheable)
                    {
                        cache.SetStylesheetByText(stylesheetText, executable);
                    }
                }
                break;
            case "package-name":
                var packageName = Whitespace.Trim(styleOptionItem.StringValue);
                string? packageVersion = null;
                if (options.TryGetValue("package-version", out var pv))
                {
                    packageVersion = pv.Head()!.StringValue;
                }
                try
                {
                    // The Java passes a null version range on, which PackageVersionRanges rejects.
                    var pack = xsltCompiler.ObtainPackage(packageName, packageVersion!)
                        ?? throw new XPathException("Cannot locate package " + packageName + " version " + packageVersion, "FOXT0002");
                    executable = pack.Link();
                }
                catch (SaxonApiException e)
                {
                    throw e.InnerException as XPathException ?? new XPathException(e);
                }
                break;
        }
        return executable!;
    }

    // Collects the compile-time errors (not warnings), and passes everything on.
    private sealed class TransformErrorReporter(List<IXmlProcessingError> compileErrors, IErrorReporter originalReporter) : IErrorReporter
    {
        public void Report(IXmlProcessingError error)
        {
            if (!error.IsWarning)
            {
                compileErrors.Add(error);
            }
            originalReporter.Report(error);
        }
    }

    // The exception for a stylesheet that failed to compile: its first error, with FOXT0002
    // for an error without a code or a parse error.
    private static XPathException ReportCompileError(SaxonApiException e, List<IXmlProcessingError> compileErrors)
    {
        if (compileErrors.Count > 0)
        {
            return XPathException.FromXmlProcessingError(compileErrors[0])
                .MaybeWithErrorCode("FOXT0002")
                .ReplacingErrorCode("SXXP0003", "FOXT0002");
        }
        return e.InnerException as XPathException ?? new XPathException(e);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var options = Details.OptionDetails!.ProcessSuppliedOptions((MapItem)arguments[0].Head()!, context, version);
        var vendorOptions = options.TryGetValue("vendor-options", out var vendorOptionsValue) ? (MapItem)vendorOptionsValue.Head()! : null;
        var controller = context.Controller;
        var targetConfig = context.Configuration;
        var writeResultDocuments = false;
        if (vendorOptions is not null)
        {
            var configOption = vendorOptions.Get(new QNameValue("", NamespaceUri.Saxon, "configuration"));
            if (configOption is not null)
            {
                // The transformation runs in a configuration read from the file, sharing the
                // caller's name pool. (The Java also refuses schema-typed nodes in its parameters
                // then; Saxon-HE has none.)
                var configFile = (INodeInfo)configOption.Head()!;
                targetConfig = Configuration.ReadConfiguration(new NodeSource(configFile), targetConfig);
                if (!context.Configuration.GetBooleanProperty(Lib.Feature.AllowExternalFunctions))
                {
                    targetConfig.SetBooleanProperty(Lib.Feature.AllowExternalFunctions, false);
                }
            }
            var optionValue = vendorOptions.Get(new QNameValue("", NamespaceUri.Saxon, "schema-validation"));
            if (optionValue is not null)
            {
                var schemaValidation = Validation.GetCode(optionValue.Head()!.StringValue);
                if (schemaValidation is Validation.Strict or Validation.Lax)
                {
                    throw new XPathException("Schema validation requires Saxon-EE", "SXSE0001");
                }
            }
            optionValue = vendorOptions.Get(new QNameValue("", NamespaceUri.Saxon, "write-result-documents"));
            if (optionValue is not null)
            {
                writeResultDocuments = ExpressionTool.EffectiveBooleanValue(optionValue.Iterate());
            }
        }
        var processor = new Processor(targetConfig);
        var languageVersion = RetainedStaticContext.PackageData.HostLanguageVersion;
        CheckTransformOptions(options, languageVersion);
        var request40 = false;
        if (options.TryGetValue("xslt-version", out var xsltVersion))
        {
            var requestedVersion = ((DecimalValue)xsltVersion.Head()!).ToDouble();
            if (requestedVersion * 10 > languageVersion)
            {
                throw new XPathException("The transform option xslt-version is higher than the language version supported by the calling transformation", "FOXT0002");
            }
            if (requestedVersion == 4)
            {
                request40 = true;
            }
        }
        var principalInput = OneOf(options, "source-node", "source-location", "initial-match-selection");
        var invocationName = CheckInvocationMutualExclusion30(options) ?? "invocation";
        if (invocationName != "initial-template" && invocationName != "initial-function" && principalInput is null)
        {
            invocationName = "initial-template";
            options["initial-template"] = new QNameValue("", NamespaceUri.Xslt, "initial-template");
        }
        if (invocationName == "initial-function" && !options.ContainsKey("function-params"))
        {
            throw new XPathException("Use of the transform option initial-function requires the function parameters to be supplied using the option function-params", "FOXT0002");
        }
        if (invocationName != "initial-function" && options.ContainsKey("function-params"))
        {
            throw new XPathException("The transform option function-params can only be used if the option initial-function is also used", "FOXT0002");
        }
        var styleOption = CheckStylesheetMutualExclusion30(options);
        var xsltCompiler = processor.NewXsltCompiler();
        xsltCompiler.ResourceResolver = context.ResourceResolver;
        if (options.ContainsKey("requested-properties"))
        {
            SetRequestedProperties(options, xsltCompiler);
        }
        var errorReporter = controller?.ErrorReporter ?? targetConfig.MakeErrorReporter();
        xsltCompiler.UnderlyingErrorReporter = errorReporter;
        if (request40)
        {
            xsltCompiler.XsltLanguageVersion = "4.0";
        }
        if (options.ContainsKey("static-params"))
        {
            SetStaticParams(options, xsltCompiler);
        }
        var enableAssertions = false;
        var enableMessages = true;
        if (options.TryGetValue("enable-assertions", out var ea))
        {
            enableAssertions = ea.EffectiveBooleanValue();
            xsltCompiler.AssertionsEnabled = enableAssertions;
        }
        var sheet = GetStylesheet(options, xsltCompiler, styleOption, context);
        var transformer = sheet.Load30();
        transformer.UnderlyingController.ErrorReporter = errorReporter;
        transformer.ResourceResolver = context.ResourceResolver;
        var deliveryFormat = "document";
        INodeInfo? sourceNode = null;
        string? sourceLocation = null;
        XdmValue? initialMatchSelection = null;
        QName? initialTemplate = null;
        QName? initialMode = null;
        string? baseOutputUri = null;
        var stylesheetParams = new Dictionary<QName, XdmValue>();
        MapItem? serializationParamsMap = null;
        XdmItem? globalContextItem = null;
        var templateParams = new Dictionary<QName, XdmValue>();
        var tunnelParams = new Dictionary<QName, XdmValue>();
        QName? initialFunction = null;
        XdmValue[]? functionParams = null;
        IFunctionItem? postProcessor = null;
        var principalResultKey = "output";
        foreach (var entry in options)
        {
            var value = entry.Value;
            var head = value.Head();
            switch (entry.Key)
            {
                case "source-node":
                    sourceNode = (INodeInfo)head!;
                    break;
                case "source-location":
                    sourceLocation = head!.StringValue;
                    try
                    {
                        sourceLocation = ResolveUri.MakeAbsolute(sourceLocation, StaticBaseUriString).ToString();
                    }
                    catch (FormatException e)
                    {
                        throw new XPathException("Invalid source-location: " + sourceLocation, e);
                    }
                    break;
                case "initial-template":
                    initialTemplate = new QName(((QNameValue)head!).StructuredQName);
                    break;
                case "initial-mode":
                    initialMode = new QName(((QNameValue)head!).StructuredQName);
                    break;
                case "initial-match-selection":
                    initialMatchSelection = XdmValue.Wrap(value);
                    break;
                case "delivery-format":
                    deliveryFormat = head!.StringValue;
                    if (deliveryFormat is not ("document" or "serialized" or "raw"))
                    {
                        throw new XPathException("The transform option delivery-format should be one of: document|serialized|raw ", "FOXT0002");
                    }
                    break;
                case "base-output-uri":
                    baseOutputUri = head!.StringValue;
                    principalResultKey = baseOutputUri;
                    break;
                case "serialization-params":
                    serializationParamsMap = (MapItem)head!;
                    break;
                case "stylesheet-params":
                    ProcessParams((MapItem)head!, stylesheetParams);
                    break;
                case "global-context-item":
                    globalContextItem = (XdmItem)XdmValue.Wrap(head);
                    break;
                case "template-params":
                    ProcessParams((MapItem)head!, templateParams);
                    break;
                case "tunnel-params":
                    ProcessParams((MapItem)head!, tunnelParams);
                    break;
                case "initial-function":
                    initialFunction = new QName(((QNameValue)head!).StructuredQName);
                    break;
                case "function-params":
                    var functionParamsArray = (ArrayItem)head!;
                    functionParams = new XdmValue[functionParamsArray.ArrayLength];
                    for (var i = 0; i < functionParams.Length; i++)
                    {
                        functionParams[i] = XdmValue.Wrap(functionParamsArray.Get(i));
                    }
                    break;
                case "post-process":
                    postProcessor = (IFunctionItem)head!;
                    break;
                case "enable-assertions":
                    enableAssertions = head!.EffectiveBooleanValue();
                    break;
                case "enable-messages":
                    enableMessages = head!.EffectiveBooleanValue();
                    break;
            }
        }
        if (baseOutputUri is null)
        {
            if (controller is XsltController xc)
            {
                baseOutputUri = xc.BaseOutputUri;
            }
            baseOutputUri ??= StaticBaseUriString;
        }
        else
        {
            try
            {
                var @base = JavaUri.Create(baseOutputUri);
                if (!@base.IsAbsolute)
                {
                    @base = JavaUri.Create(StaticBaseUriString ?? "").Resolve(baseOutputUri);
                    baseOutputUri = @base.ToAsciiString();
                }
            }
            catch (FormatException)
            {
                throw new XPathException("Invalid base output URI " + baseOutputUri, "FOXT0002");
            }
        }
        var deliverer = Deliverer.MakeDeliverer(processor, deliveryFormat);
        deliverer.Transformer = transformer;
        deliverer.BaseOutputUri = baseOutputUri;
        deliverer.PrincipalResultKey = principalResultKey;
        deliverer.SetPostProcessor(postProcessor, context);
        if (writeResultDocuments)
        {
            deliverer = new DelegatingDeliverer(deliverer,
                (controller as XsltController)?.ResultDocumentResolver ?? new StandardResultDocumentResolver());
        }
        var newController = transformer.UnderlyingController;
        newController.ResultDocumentResolver = deliverer;
        var destination = deliverer.GetPrimaryDestination(serializationParamsMap);
        ISequence? result;
        try
        {
            transformer.SetStylesheetParameters(stylesheetParams);
            transformer.BaseOutputURI = baseOutputUri;
            transformer.SetInitialTemplateParameters(templateParams, false);
            transformer.SetInitialTemplateParameters(tunnelParams, true);
            transformer.AssertionsEnabled = enableAssertions;
            if (controller is XsltController callerController)
            {
                transformer.MessageListener = enableMessages ? callerController.MessageHandler : _ => { };
            }
            else if (!enableMessages)
            {
                transformer.MessageListener = _ => { };
            }
            if (sourceNode is not null && globalContextItem is null)
            {
                transformer.SetGlobalContextItem(new XdmNode(sourceNode.Root));
            }
            if (globalContextItem is not null)
            {
                transformer.SetGlobalContextItem(globalContextItem);
            }
            if (initialTemplate is not null)
            {
                transformer.CallTemplate(initialTemplate, destination);
                result = deliverer.GetPrimaryResult();
            }
            else if (initialFunction is not null)
            {
                transformer.CallFunction(initialFunction, functionParams!, destination);
                result = deliverer.GetPrimaryResult();
            }
            else
            {
                if (initialMode is not null)
                {
                    transformer.InitialMode = initialMode;
                }
                if (initialMatchSelection is null && sourceNode is not null)
                {
                    initialMatchSelection = XdmValue.Wrap(sourceNode);
                }
                if (initialMatchSelection is null && sourceLocation is not null)
                {
                    transformer.Transform(new StreamSource((Stream?)null, sourceLocation), destination);
                }
                else
                {
                    transformer.ApplyTemplates(initialMatchSelection!, destination);
                }
                result = deliverer.GetPrimaryResult();
            }
        }
        catch (SaxonApiException e)
        {
            if (e.InnerException is XPathException e2)
            {
                e2.IsGlobalError = false;
                throw e2;
            }
            throw new XPathException(e);
        }
        MapItem resultMap = EmptyMap.Instance40;
        resultMap = deliverer.PopulateResultMap(resultMap);
        if (result is not null)
        {
            resultMap = resultMap.Put(new StringValue(principalResultKey), result.Materialize());
        }
        return resultMap;
    }

    private static void ProcessParams(MapItem suppliedParams, Dictionary<QName, XdmValue> checkedParams)
    {
        foreach (var kvp in suppliedParams.KeyValuePairs())
        {
            if (kvp.Key is not QNameValue q)
            {
                throw new XPathException("The names of parameters must be supplied as QNames", "FOXT0002");
            }
            checkedParams[new QName(q.StructuredQName)] = XdmValue.Wrap(kvp.Value);
        }
    }

    // Where the principal and secondary results of the transformation go, in the requested
    // delivery format; it is the transformation's result document resolver.
    private abstract class Deliverer : IResultDocumentResolver
    {
        private IFunctionItem? _postProcessor;
        private IXPathContext? _context;

        public static Deliverer MakeDeliverer(Processor processor, string deliveryFormat) => deliveryFormat switch
        {
            "document" => new DocumentDeliverer(),
            "serialized" => new SerializedDeliverer(processor),
            "raw" => new RawDeliverer(),
            _ => throw new ArgumentException("delivery-format"),
        };

        public Xslt30Transformer? Transformer { get; set; }

        public string? PrincipalResultKey { get; set; }

        public string? BaseOutputUri { get; set; }

        public void SetPostProcessor(IFunctionItem? postProcessor, IXPathContext context)
        {
            _postProcessor = postProcessor;
            _context = context;
        }

        protected static JavaUri GetAbsoluteUri(string href, string? baseUri)
        {
            try
            {
                return ResolveUri.MakeAbsolute(href, baseUri);
            }
            catch (FormatException e)
            {
                throw new XPathException(e);
            }
        }

        public abstract MapItem PopulateResultMap(MapItem resultMap);

        public abstract IDestination GetPrimaryDestination(MapItem? serializationParamsMap);

        protected static Serializer MakeSerializer(Processor processor, MapItem? serializationParamsMap)
        {
            var serializer = processor.NewSerializer();
            if (serializationParamsMap is null)
            {
                return serializer;
            }
            foreach (var kvp in serializationParamsMap.KeyValuePairs())
            {
                // See bug 29440/29443. For the time being, accept both the old and new forms of serialization params
                var param = kvp.Key;
                QName paramName = param switch
                {
                    StringValue => new QName(param.StringValue),
                    QNameValue q => new QName(q.StructuredQName),
                    _ => throw new XPathException("Serialization parameters must be strings or QNames", "XPTY0004"),
                };
                string? paramValue = null;
                var supplied = kvp.Value;
                if (supplied.Length == 0)
                {
                    continue;
                }
                if (supplied.Length == 1)
                {
                    var val = supplied.ItemAt(0);
                    switch (val)
                    {
                        case StringValue:
                            paramValue = val.StringValue;
                            break;
                        case BooleanValue b:
                            paramValue = b.BoolValue ? "yes" : "no";
                            break;
                        case DecimalValue:
                            paramValue = val.StringValue;
                            break;
                        case QNameValue qv:
                            paramValue = qv.StructuredQName.EQName;
                            break;
                        case MapItem m when paramName.ClarkName == SaxonOutputKeys.UseCharacterMaps:
                            var charMap = Serialize.ToCharacterMap(m);
                            var charMapIndex = new CharacterMapIndex();
                            charMapIndex.PutCharacterMap(charMap.Name, charMap);
                            serializer.SetCharacterMap(charMapIndex);
                            var existingMaps = serializer.GetOutputProperty(Serializer.Property.UseCharacterMaps);
                            serializer.SetOutputProperty(Serializer.Property.UseCharacterMaps,
                                existingMaps is null ? charMap.Name.EQName : existingMaps + " " + charMap.Name.EQName);
                            continue;
                    }
                }
                if (paramValue is null)
                {
                    paramValue = "";
                    using var iter = supplied.Iterate();
                    for (var it = iter.Next(); it is not null; it = iter.Next())
                    {
                        if (it is QNameValue qn)
                        {
                            paramValue += " " + qn.StructuredQName.EQName;
                        }
                        else
                        {
                            throw new XPathException("Value of serialization parameter " + paramName.EQName + " not recognized", "XPTY0004");
                        }
                    }
                }
                var prop = Serializer.GetProperty(paramName);
                if (paramName.ClarkName == OutputKeys.CdataSectionElements
                    || paramName.ClarkName == SaxonOutputKeys.SuppressIndentation)
                {
                    var existing = serializer.GetOutputProperty(paramName);
                    serializer.SetOutputProperty(prop, existing is null ? paramValue : existing + paramValue);
                }
                else
                {
                    serializer.SetOutputProperty(prop, paramValue);
                }
            }
            return serializer;
        }

        public abstract ISequence? GetPrimaryResult();

        public IGroundedValue PostProcess(string? uri, ISequence result)
        {
            if (_postProcessor is not null)
            {
                // With no base output URI, the Java's StringValue of null fails (SAXON-BUGS.md, 130).
                result = _postProcessor.Call(_context!.NewCleanContext(), [new StringValue(uri ?? ""), result]);
            }
            return result.Materialize();
        }

        public abstract IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties);
    }

    private sealed class DocumentDeliverer : Deliverer
    {
        private readonly ConcurrentDictionary<string, IGroundedValue> _results = new(StringComparer.Ordinal);
        private readonly XdmDestination _destination = new();

        public override IDestination GetPrimaryDestination(MapItem? serializationParamsMap) => _destination;

        public override ISequence? GetPrimaryResult()
        {
            var node = _destination.XdmNode;
            return node is null ? null : PostProcess(BaseOutputUri, node.UnderlyingNode);
        }

        public override IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var absolute = GetAbsoluteUri(href, baseUri);
            var destination = new XdmDestination { DestinationBaseUri = new Uri(absolute.ToAsciiString(), UriKind.RelativeOrAbsolute) };
            destination.OnClose(() =>
            {
                var root = destination.XdmNode!;
                var result = PostProcess(absolute.ToAsciiString(), root.UnderlyingValue);
                _results[absolute.ToAsciiString()] = result;
            });
            var pipe = context.Controller!.MakePipelineConfiguration();
            return destination.GetReceiver(pipe, properties);
        }

        public override MapItem PopulateResultMap(MapItem resultMap)
        {
            foreach (var entry in _results)
            {
                resultMap = resultMap.Put(new StringValue(entry.Key), entry.Value);
            }
            return resultMap;
        }
    }

#pragma warning disable CA1001 // The StringWriter holds no unmanaged resources
    private sealed class SerializedDeliverer(Processor processor) : Deliverer
#pragma warning restore CA1001
    {
        private readonly ConcurrentDictionary<string, IGroundedValue> _results = new(StringComparer.Ordinal);
        private StringWriter? _primaryBuilder;

        public override IDestination GetPrimaryDestination(MapItem? serializationParamsMap)
        {
            var serializer = MakeSerializer(processor, serializationParamsMap);
            _primaryBuilder = new StringWriter();
            serializer.SetOutputWriter(_primaryBuilder);
            return serializer;
        }

        public override ISequence? GetPrimaryResult()
        {
            var str = _primaryBuilder!.ToString();
            if (str.Length == 0)
            {
                return null;
            }
            return PostProcess(BaseOutputUri, new StringValue(str));
        }

        public override IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var absolute = GetAbsoluteUri(href, baseUri);
            if (absolute.Scheme == DummyBaseOutputUriScheme)
            {
                throw new XPathException("The location of output documents is undefined: use the transform option base-output-uri", "FOXT0002");
            }
            var writer = new StringWriter();
            var serializer = MakeSerializer(processor, null);
            serializer.SetCharacterMap(properties.CharacterMapIndex);
            serializer.SetOutputWriter(writer);
            serializer.OnClose(() =>
            {
                var result = PostProcess(absolute.ToAsciiString(), new StringValue(writer.ToString()));
                _results[absolute.ToAsciiString()] = result;
            });
            try
            {
                var pipe = context.Controller!.MakePipelineConfiguration();
                var output = serializer.GetReceiver(pipe, properties);
                output.SystemId = absolute.ToAsciiString();
                return output;
            }
            catch (SaxonApiException e)
            {
                throw e.InnerException as XPathException ?? new XPathException(e);
            }
        }

        public override MapItem PopulateResultMap(MapItem resultMap)
        {
            foreach (var entry in _results)
            {
                resultMap = resultMap.Put(new StringValue(entry.Key), entry.Value);
            }
            return resultMap;
        }
    }

    private sealed class RawDeliverer : Deliverer
    {
        private readonly ConcurrentDictionary<string, IGroundedValue> _results = new(StringComparer.Ordinal);
        private readonly RawDestination _primaryDestination = new();

        public override IDestination GetPrimaryDestination(MapItem? serializationParamsMap) => _primaryDestination;

        public override ISequence? GetPrimaryResult() =>
            PostProcess(BaseOutputUri, _primaryDestination.XdmValue!.UnderlyingValue);

        public override IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var absolute = GetAbsoluteUri(href, baseUri);
            var destination = new RawDestination();
            destination.OnClose(() =>
            {
                destination.Close();
                var result = PostProcess(absolute.ToAsciiString(), destination.XdmValue!.UnderlyingValue);
                _results[absolute.ToAsciiString()] = result;
            });
            var pipe = context.Controller!.MakePipelineConfiguration();
            return destination.GetReceiver(pipe, properties);
        }

        public override MapItem PopulateResultMap(MapItem resultMap)
        {
            foreach (var entry in _results)
            {
                resultMap = resultMap.Put(new StringValue(entry.Key), entry.Value);
            }
            return resultMap;
        }
    }

    private sealed class DelegatingDeliverer(Deliverer primary, IResultDocumentResolver secondary) : Deliverer
    {
        public override MapItem PopulateResultMap(MapItem resultMap) => primary.PopulateResultMap(resultMap);

        public override IDestination GetPrimaryDestination(MapItem? serializationParamsMap) =>
            primary.GetPrimaryDestination(serializationParamsMap);

        public override ISequence? GetPrimaryResult() => primary.GetPrimaryResult();

        public override IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties) =>
            secondary.Resolve(context, href, baseUri, properties);
    }
}
