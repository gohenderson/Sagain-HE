// Ported from net/sf/saxon/lib/SerializerFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// Builds serialization pipelines: for a destination and a set of serialization parameters,
/// the chain of filters (sequence normalization, character maps, Unicode normalization,
/// CDATA sections, namespace declarations, indentation) that ends in an emitter. An
/// application can change a step by subclassing it and overriding a factory method.
/// </summary>
/// <remarks>
/// <para>
/// The port puts this class in <c>Sagain.Serialize</c> (the Java's is in <c>net.sf.saxon.lib</c>)
/// with the rest of serialization. The destination is an <see cref="IUnicodeWriter"/> (the
/// Java's <c>UnicodeWriterResult</c>); the API's destinations write bytes to a stream.
/// Not ported: the JAXP <c>Result</c> forms (<c>getReceiver</c> for a <c>Result</c>,
/// <c>getReceiverForNonSerializedResult</c>, <c>saveExpandedResult</c>) and StAX
/// (<c>getXMLStreamWriter</c>); the constructor from a <c>PipelineConfiguration</c>
/// (<c>SerializerFactory</c>); <c>canonicalJsonIsSupported</c> (always true in the Java);
/// <c>createSaxonSerializationMethod</c> (Saxon-PE's methods) and
/// <c>createUserDefinedOutputMethod</c> (no reflexive loading); <c>newXML10ContentChecker</c>
/// (XML 1.1 output); and <c>newSequenceWrapper</c> (<see cref="Query.QueryResult"/> makes its
/// <see cref="Query.SequenceWrapper"/> itself).
/// </para>
/// <para>
/// Ported: the xml, html, xhtml, text, json and adaptive output methods, and leaving the
/// method out (<see cref="UncommittedSerializer"/>, which chooses by the first element). Saxon-PE's methods
/// aren't in Saxon-HE, and <c>saxon:next-in-chain</c> fails as it does in Saxon-HE (see
/// <see cref="PrepareNextStylesheet"/>). A user-defined
/// method, which the Java loads as a Java class by name, isn't supported (SECURITY.md: no
/// reflexive loading): it fails as an unknown class does in the Java (SXCH0004).
/// </para>
/// </remarks>
internal class SerializerFactory
{
    /// <summary>A factory for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public SerializerFactory(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>
    /// Prepares another stylesheet to handle this one's output (<c>saxon:next-in-chain</c>). For
    /// internal use. Saxon-HE doesn't have the feature, so this always fails with a
    /// <see cref="LicenseException"/>, as the Java does; Saxon-PE overrides it.
    /// </summary>
    /// <param name="pipe">The current pipeline.</param>
    /// <param name="href">The next stylesheet's URI.</param>
    /// <param name="baseUri">The base URI for resolving <paramref name="href"/>.</param>
    /// <param name="writer">Where the current stylesheet's output goes.</param>
    /// <returns>A replacement destination for the current stylesheet.</returns>
    /// <exception cref="LicenseException">Always, in Saxon-HE.</exception>
    public virtual SequenceReceiver? PrepareNextStylesheet(PipelineConfiguration pipe, string href, string baseUri, IUnicodeWriter writer)
    {
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        pipe.Configuration.CheckLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition, "saxon:next-in-chain", -1);
        return null;
    }

    /// <summary>A serialization pipeline that writes to a <see cref="IUnicodeWriter"/>.</summary>
    /// <param name="writer">Where the output goes.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="pipe">The pipeline configuration.</param>
    /// <returns>The pipeline's first receiver, to which the items to serialize are appended
    /// between <c>Open</c> and <c>Close</c>.</returns>
    /// <exception cref="XPathException">The parameters aren't valid.</exception>
    public virtual IReceiver GetReceiver(IUnicodeWriter writer, SerializationProperties parameters, PipelineConfiguration pipe)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        var props = parameters.Properties;
        var charMapIndex = parameters.CharacterMapIndex ?? new CharacterMapIndex();
        var nextInChain = props.GetProperty(SaxonOutputKeys.NextInChain);
        if (!string.IsNullOrEmpty(nextInChain))
        {
            var baseUri = props.GetProperty(SaxonOutputKeys.NextInChainBaseUri) ?? "";
            return PrepareNextStylesheet(pipe, nextInChain!, baseUri, writer)
                ?? throw new InvalidOperationException("No receiver for saxon:next-in-chain");
        }
        var paramDoc = props.GetProperty(SaxonOutputKeys.ParameterDocument);
        if (!string.IsNullOrEmpty(paramDoc))
        {
            (props, parameters) = ReadParameterDocument(paramDoc!, props, charMapIndex);
        }
        var method = props.GetProperty(OutputKeys.Method);
        if (method is null)
        {
            return NewUncommittedSerializer(writer, new Sink(pipe), parameters);
        }
        SequenceReceiver target;
        Emitter? emitter;
        switch (method)
        {
            case "xml":
                emitter = NewXmlEmitter(props);
                emitter.PipelineConfiguration = pipe;
                emitter.SetUnicodeWriter(writer);
                target = CreateXmlSerializer((XmlEmitter)emitter, parameters);
                break;
            case "text":
                emitter = NewTextEmitter();
                emitter.PipelineConfiguration = pipe;
                emitter.SetUnicodeWriter(writer);
                target = CreateTextSerializer(emitter, parameters);
                break;
            case "json":
                {
                    props.SetProperty(OutputKeys.OmitXmlDeclaration, "yes");
                    var je = new JsonEmitter(pipe, writer, props);
                    var js = new JsonSerializer(pipe, je, props);
                    if (props.GetProperty(SaxonOutputKeys.Canonical) == "yes")
                    {
                        js.SetCanonicalPropertySorter();
                    }
                    else
                    {
                        var sortOrder = props.GetProperty(SaxonOutputKeys.PropertyOrder);
                        if (sortOrder is not null)
                        {
                            js.SetPropertySorter(GetPropertySorter(sortOrder));
                        }
                    }
                    var characterMapExpander = MakeCharacterMapExpander(pipe, props, charMapIndex);
                    var normalizer = MakeUnicodeNormalizer(pipe, props);
                    return CustomizeJsonSerializer(js, props, characterMapExpander, normalizer);
                }
            case "adaptive":
                {
                    var ae = new AdaptiveEmitter(pipe, writer);
                    ae.SetOutputProperties(props);
                    var characterMapExpander = MakeCharacterMapExpander(pipe, props, charMapIndex);
                    var normalizer = MakeUnicodeNormalizer(pipe, props);
                    return CustomizeAdaptiveSerializer(ae, props, characterMapExpander, normalizer);
                }
            case "html":
                emitter = NewHtmlEmitter(props);
                emitter.PipelineConfiguration = pipe;
                emitter.SetUnicodeWriter(writer);
                target = CreateHtmlSerializer(emitter, parameters, pipe);
                break;
            case "xhtml":
                emitter = NewXhtmlEmitter(props);
                emitter.PipelineConfiguration = pipe;
                emitter.SetUnicodeWriter(writer);
                target = CreateXhtmlSerializer(emitter, parameters, pipe);
                break;
            default:
                if (method.StartsWith("{", StringComparison.Ordinal))
                {
                    method = "Q" + method;
                }
                if (method.StartsWith("Q{" + NamespaceConstant.Saxon + "}", StringComparison.Ordinal))
                {
                    throw new XPathException("Saxon serialization methods require Saxon-PE to be enabled");
                }
                // The Java's DynamicLoader says "required class" when the class isn't found
                _ = StructuredQName.FromEQName40(method);
                throw new XPathException("Cannot create user-supplied output method. Failed to load required class", "SXCH0004");
        }
        emitter.SetOutputProperties(props);
        target.SystemId = null;
        return target;
    }

    // The serialization parameters in a parameter document (XSLT's parameter-document), merged
    // with those given; the document is read through the resource resolvers.
    private (OutputProperties, SerializationProperties) ReadParameterDocument(
        string paramDoc, OutputProperties props, CharacterMapIndex charMapIndex)
    {
        var @base = props.GetProperty(SaxonOutputKeys.ParameterDocumentBaseUri);
        var props2 = new OutputProperties(props);
        props2.SetProperty(SaxonOutputKeys.ParameterDocument, "");
        var rr = new ResourceRequest { RelativeUri = paramDoc, BaseUri = @base };
        try
        {
            rr.Uri = ResolveUri.MakeAbsolute(paramDoc, @base).ToString();
        }
        catch (FormatException err)
        {
            throw new XPathException(err.Message, err);
        }
        rr.Nature = NamespaceConstant.Output;
        rr.Purpose = ResourceRequest.AnyPurpose;
        var source = rr.Resolve(Configuration.ResourceResolver, new DirectResourceResolver(Configuration)) as StreamSource
            ?? throw new XPathException("Cannot read the serialization parameter document " + rr.Uri);
        ITreeInfo doc;
        try
        {
            using var stream = source.Stream ?? Resource.ResourceLoader.UrlStream(Configuration, rr.Uri!);
            doc = Configuration.BuildDocumentTree(stream, source.SystemId);
        }
        catch (IOException err)
        {
            throw new XPathException("Cannot read the serialization parameter document " + rr.Uri, err);
        }
        var ph = new SerializationParamsHandler();
        ph.SetSerializationParams(doc.RootNode);
        var paramDocProps = ph.GetSerializationProperties().Properties;
        foreach (var name in paramDocProps.PropertyNames)
        {
            props2.SetProperty(name, paramDocProps.GetProperty(name)!);
        }
        var charMap = ph.CharacterMap;
        if (charMap is not null)
        {
            props2.SetProperty(SaxonOutputKeys.UseCharacterMaps, charMap.Name.ClarkName);
            charMapIndex.PutCharacterMap(charMap.Name, charMap);
        }
        return (props2, new SerializationProperties(props2, charMapIndex));
    }

    private ProxyReceiver? MakeUnicodeNormalizer(PipelineConfiguration pipe, OutputProperties props)
    {
        var normForm = props.GetProperty(SaxonOutputKeys.NormalizationForm);
        return normForm is not null && normForm != "none" ? NewUnicodeNormalizer(new Sink(pipe), props) : null;
    }

    private CharacterMapExpander? MakeCharacterMapExpander(PipelineConfiguration pipe, OutputProperties props, CharacterMapIndex charMapIndex)
    {
        var useMaps = props.GetProperty(SaxonOutputKeys.UseCharacterMaps);
        return useMaps is not null ? charMapIndex.MakeCharacterMapExpander(useMaps, new Sink(pipe), this) : null;
    }

    /// <summary>The comparer for saxon:property-order, which Saxon-HE hasn't got.</summary>
    /// <param name="sortSpecification">The parameter's value.</param>
    /// <exception cref="XPathException">Always, in Saxon-HE.</exception>
    protected virtual IComparer<AtomicValue> GetPropertySorter(string sortSpecification) =>
        throw new XPathException("Serialization property saxon:property-order is not available in Saxon-HE");

    /// <summary>Finishes the json method's pipeline: its character maps and Unicode normalization.</summary>
    /// <param name="emitter">The serializer.</param>
    /// <param name="props">The serialization parameters.</param>
    /// <param name="characterMapExpander">The character maps, if any.</param>
    /// <param name="normalizer">The Unicode normalizer, if any.</param>
    /// <returns>The pipeline's first receiver.</returns>
    protected virtual SequenceReceiver CustomizeJsonSerializer(JsonSerializer emitter, OutputProperties props,
        CharacterMapExpander? characterMapExpander, ProxyReceiver? normalizer)
    {
        if (emitter is null)
        {
            throw new ArgumentNullException(nameof(emitter));
        }
        if (normalizer is UnicodeNormalizer un)
        {
            emitter.SetNormalizationForm(un.NormalizationForm);
        }
        if (characterMapExpander?.CharacterMap is { } map)
        {
            emitter.SetCharacterMap(map);
        }
        return emitter;
    }

    /// <summary>Finishes the adaptive method's pipeline: its character maps and Unicode normalization.</summary>
    /// <param name="emitter">The emitter.</param>
    /// <param name="props">The serialization parameters.</param>
    /// <param name="characterMapExpander">The character maps, if any.</param>
    /// <param name="normalizer">The Unicode normalizer, if any.</param>
    /// <returns>The pipeline's first receiver.</returns>
    protected virtual SequenceReceiver CustomizeAdaptiveSerializer(AdaptiveEmitter emitter, OutputProperties props,
        CharacterMapExpander? characterMapExpander, ProxyReceiver? normalizer)
    {
        if (emitter is null)
        {
            throw new ArgumentNullException(nameof(emitter));
        }
        // The Java passes the normalization form on, but the adaptive emitter ignores it
        _ = normalizer;
        if (characterMapExpander?.CharacterMap is { } map)
        {
            emitter.SetCharacterMap(map);
        }
        return emitter;
    }

    /// <summary>
    /// The sequence normalizer that starts a pipeline: for json and adaptive, none (the
    /// receiver itself); otherwise, one that follows item-separator.
    /// </summary>
    /// <param name="receiver">The rest of the pipeline.</param>
    /// <param name="properties">The serialization parameters.</param>
    public virtual SequenceReceiver MakeSequenceNormalizer(IReceiver receiver, OutputProperties properties)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var method = properties.GetProperty(OutputKeys.Method);
        if (method is "json" or "adaptive")
        {
            return receiver as SequenceReceiver ?? new TreeReceiver(receiver);
        }
        var pipe = receiver.PipelineConfiguration;
        var separator = properties.GetProperty(SaxonOutputKeys.ItemSeparator);
        SequenceReceiver result = separator is null or "#absent"
            ? new SequenceNormalizerWithSpaceSeparator(receiver)
            : new SequenceNormalizerWithItemSeparator(receiver, StringView.Of(separator));
        result.PipelineConfiguration = pipe;
        return result;
    }

    /// <summary>The pipeline of the xml output method, ending in an emitter.</summary>
    /// <param name="emitter">The emitter.</param>
    /// <param name="parameters">The serialization parameters.</param>
    protected virtual SequenceReceiver CreateXmlSerializer(XmlEmitter emitter, SerializationProperties parameters)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        IReceiver target;
        var props = parameters.Properties;
        var canonical = props.GetProperty(SaxonOutputKeys.Canonical) == "yes";
        target = props.GetProperty(OutputKeys.Indent) == "yes" || canonical ? NewXmlIndenter(emitter, props) : emitter;
        target = new NamespaceDifferencer(target, props);
        // (The Java adds an XML10ContentChecker for version 1.0 when the configuration is for
        // XML 1.1; the configuration here is always XML 1.0.)
        target = InjectUnicodeNormalizer(parameters, target);
        if (!canonical)
        {
            target = InjectCharacterMapExpander(parameters, target, true);
        }
        var cdataElements = props.GetProperty(OutputKeys.CdataSectionElements);
        if (!string.IsNullOrEmpty(cdataElements) && !canonical)
        {
            target = NewCdataFilter(target, props);
        }
        if (canonical)
        {
            target = NewAttributeSorter(target, props);
            target = NewNamespaceSorter(target, props);
        }
        else if (!string.IsNullOrEmpty(props.GetProperty(SaxonOutputKeys.AttributeOrder)))
        {
            target = NewAttributeSorter(target, props);
        }
        return MakeSequenceNormalizer(target, props);
    }

    /// <summary>The pipeline of the html output method, ending in an emitter.</summary>
    /// <param name="emitter">The emitter.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="pipe">The pipeline configuration.</param>
    protected virtual SequenceReceiver CreateHtmlSerializer(Emitter emitter, SerializationProperties parameters,
        PipelineConfiguration pipe)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        IReceiver target = emitter;
        var props = parameters.Properties;
        if (props.GetProperty(OutputKeys.Indent) != "no")
        {
            target = NewHtmlIndenter(target, props);
        }
        target = new NamespaceDifferencer(target, props);
        target = InjectUnicodeNormalizer(parameters, target);
        target = InjectCharacterMapExpander(parameters, target, true);
        if (!string.IsNullOrEmpty(props.GetProperty(OutputKeys.CdataSectionElements)))
        {
            target = NewCdataFilter(target, props);
        }
        if (SaxonOutputKeys.IsHtmlVersion5(props))
        {
            target = AddHtml5Component(target, props);
        }
        if (props.GetProperty(SaxonOutputKeys.EscapeUriAttributes) != "no")
        {
            target = NewHtmlUriEscaper(target, props);
        }
        if (props.GetProperty(SaxonOutputKeys.IncludeContentType) != "no")
        {
            target = NewHtmlMetaTagAdjuster(target, props);
        }
        if (!string.IsNullOrEmpty(props.GetProperty(SaxonOutputKeys.AttributeOrder)))
        {
            target = NewAttributeSorter(target, props);
        }
        return MakeSequenceNormalizer(target, props);
    }

    /// <summary>The pipeline of the xhtml output method, ending in an emitter.</summary>
    /// <param name="emitter">The emitter.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="pipe">The pipeline configuration.</param>
    protected virtual SequenceReceiver CreateXhtmlSerializer(Emitter emitter, SerializationProperties parameters,
        PipelineConfiguration pipe)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        IReceiver target = emitter;
        var props = parameters.Properties;
        if (props.GetProperty(OutputKeys.Indent) != "no")
        {
            target = NewXhtmlIndenter(target, props);
        }
        target = new NamespaceDifferencer(target, props);
        target = InjectUnicodeNormalizer(parameters, target);
        target = InjectCharacterMapExpander(parameters, target, true);
        if (!string.IsNullOrEmpty(props.GetProperty(OutputKeys.CdataSectionElements)))
        {
            target = NewCdataFilter(target, props);
        }
        if (SaxonOutputKeys.IsXhtmlHtmlVersion5(props))
        {
            target = AddHtml5Component(target, props);
        }
        if (props.GetProperty(SaxonOutputKeys.EscapeUriAttributes) != "no")
        {
            target = NewXhtmlUriEscaper(target, props);
        }
        if (props.GetProperty(SaxonOutputKeys.IncludeContentType) != "no")
        {
            target = NewXhtmlMetaTagAdjuster(target, props);
        }
        if (!string.IsNullOrEmpty(props.GetProperty(SaxonOutputKeys.AttributeOrder)))
        {
            target = NewAttributeSorter(target, props);
        }
        return MakeSequenceNormalizer(target, props);
    }

    /// <summary>
    /// The step that does HTML5's namespace work: a <see cref="NamespaceReducer"/> and an
    /// <see cref="XhtmlPrefixRemover"/>.
    /// </summary>
    /// <param name="target">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    public virtual IReceiver AddHtml5Component(IReceiver target, OutputProperties outputProperties)
    {
        target = new NamespaceReducer(target);
        return new XhtmlPrefixRemover(target);
    }

    /// <summary>The pipeline of the text output method, ending in an emitter.</summary>
    /// <param name="emitter">The emitter.</param>
    /// <param name="parameters">The serialization parameters.</param>
    protected virtual SequenceReceiver CreateTextSerializer(Emitter emitter, SerializationProperties parameters)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        var props = parameters.Properties;
        var target = InjectUnicodeNormalizer(parameters, emitter);
        target = InjectCharacterMapExpander(parameters, target, false);
        target = AddTextOutputFilter(target, props);
        return MakeSequenceNormalizer(target, props);
    }

    /// <summary>Adds the character maps named by use-character-maps, if any.</summary>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="output">The rest of the pipeline.</param>
    /// <param name="useNullMarkers">Whether to mark replacements with zero characters.</param>
    /// <exception cref="XPathException">A map isn't defined (SEPM0016).</exception>
    protected virtual IReceiver InjectCharacterMapExpander(SerializationProperties parameters, IReceiver output, bool useNullMarkers)
    {
        var charMapIndex = (parameters ?? throw new ArgumentNullException(nameof(parameters))).CharacterMapIndex;
        if (charMapIndex is not null)
        {
            var useMaps = parameters.Properties.GetProperty(SaxonOutputKeys.UseCharacterMaps);
            if (useMaps is not null)
            {
                var expander = charMapIndex.MakeCharacterMapExpander(useMaps, output, this);
                // Null when use-character-maps names no map (Java bug 127, SAXON-BUGS.md)
                if (expander is not null)
                {
                    expander.UseNullMarkers = useNullMarkers;
                    return expander;
                }
            }
        }
        return output;
    }

    /// <summary>Adds Unicode normalization, if normalization-form asks for it.</summary>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="output">The rest of the pipeline.</param>
    /// <exception cref="XPathException">The form isn't known (SESU0011).</exception>
    protected virtual IReceiver InjectUnicodeNormalizer(SerializationProperties parameters, IReceiver output)
    {
        var props = (parameters ?? throw new ArgumentNullException(nameof(parameters))).Properties;
        var normForm = props.GetProperty(SaxonOutputKeys.NormalizationForm);
        return normForm is not null && normForm != "none" ? NewUnicodeNormalizer(output, props) : output;
    }

    /// <summary>The emitter of the xml method.</summary>
    /// <param name="properties">The serialization parameters.</param>
    protected virtual Emitter NewXmlEmitter(OutputProperties properties) => new XmlEmitter();

    /// <summary>Makes the serializer used when no output method is given.</summary>
    /// <param name="writer">Where the output goes.</param>
    /// <param name="nextReceiver">The receiver to use until the method is chosen.</param>
    /// <param name="parameters">The serialization parameters.</param>
    protected virtual UncommittedSerializer NewUncommittedSerializer(IUnicodeWriter writer, IReceiver nextReceiver,
        SerializationProperties parameters) => new(writer, nextReceiver, parameters);

    /// <summary>The emitter of the html method: HTML5's, or HTML 4's for an html-version below 5.</summary>
    /// <param name="properties">The serialization parameters.</param>
    protected virtual Emitter NewHtmlEmitter(OutputProperties properties) =>
        SaxonOutputKeys.IsHtmlVersion5(properties) ? new Html50Emitter() : new Html40Emitter();

    /// <summary>The emitter of the xhtml method: XHTML5's, or XHTML 1's for an html-version below 5.</summary>
    /// <param name="properties">The serialization parameters.</param>
    protected virtual Emitter NewXhtmlEmitter(OutputProperties properties) =>
        SaxonOutputKeys.IsXhtmlHtmlVersion5(properties) ? new Xhtml5Emitter() : new Xhtml1Emitter();

    /// <summary>A filter for the text method's output: none (Saxon-PE adds one).</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="properties">The serialization parameters.</param>
    public virtual IReceiver AddTextOutputFilter(IReceiver nextReceiver, OutputProperties properties) => nextReceiver;

    /// <summary>The emitter of the text method.</summary>
    protected virtual Emitter NewTextEmitter() => new TextEmitter();

    /// <summary>The indenter of the xml method.</summary>
    /// <param name="nextReceiver">The emitter.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewXmlIndenter(XmlEmitter nextReceiver, OutputProperties outputProperties)
    {
        var r = new XmlIndenter(nextReceiver);
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>The indenter of the html method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewHtmlIndenter(IReceiver nextReceiver, OutputProperties outputProperties)
    {
        var r = new HtmlIndenter(nextReceiver, "html");
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>The indenter of the xhtml method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewXhtmlIndenter(IReceiver nextReceiver, OutputProperties outputProperties)
    {
        var htmlVersion = (outputProperties ?? throw new ArgumentNullException(nameof(outputProperties)))
            .GetProperty("html-version");
        var method = htmlVersion is not null && htmlVersion.StartsWith("5", StringComparison.Ordinal) ? "xhtml5" : "xhtml";
        var r = new HtmlIndenter(nextReceiver, method);
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>The filter that adds or replaces the content-type meta tag, for the xhtml method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual MetaTagAdjuster NewXhtmlMetaTagAdjuster(IReceiver nextReceiver, OutputProperties outputProperties)
    {
        var r = new MetaTagAdjuster(nextReceiver);
        r.SetIsXhtml(true);
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>The filter that adds or replaces the content-type meta tag, for the html method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual MetaTagAdjuster NewHtmlMetaTagAdjuster(IReceiver nextReceiver, OutputProperties outputProperties)
    {
        var r = new MetaTagAdjuster(nextReceiver);
        r.SetIsXhtml(false);
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>The filter that escapes URI attributes, for the html method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewHtmlUriEscaper(IReceiver nextReceiver, OutputProperties outputProperties) =>
        new HtmlUriEscaper(nextReceiver);

    /// <summary>The filter that escapes URI attributes, for the xhtml method.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewXhtmlUriEscaper(IReceiver nextReceiver, OutputProperties outputProperties) =>
        new XhtmlUriEscaper(nextReceiver);

    /// <summary>The filter that writes CDATA sections.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual ProxyReceiver NewCdataFilter(IReceiver nextReceiver, OutputProperties outputProperties)
    {
        var r = new CdataFilter(nextReceiver);
        r.SetOutputProperties(outputProperties);
        return r;
    }

    /// <summary>A filter that sorts attributes: none in Saxon-HE.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual IReceiver NewAttributeSorter(IReceiver nextReceiver, OutputProperties outputProperties) => nextReceiver;

    /// <summary>A filter that sorts namespace declarations: none in Saxon-HE.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    protected virtual IReceiver NewNamespaceSorter(IReceiver nextReceiver, OutputProperties outputProperties) => nextReceiver;

    /// <summary>The Unicode normalizer.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    /// <exception cref="XPathException">The form isn't known (SESU0011).</exception>
    protected virtual ProxyReceiver NewUnicodeNormalizer(IReceiver nextReceiver, OutputProperties outputProperties) =>
        new UnicodeNormalizer((outputProperties ?? throw new ArgumentNullException(nameof(outputProperties)))
            .GetProperty(SaxonOutputKeys.NormalizationForm)!, nextReceiver);

    /// <summary>The filter that applies character maps.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    public virtual CharacterMapExpander NewCharacterMapExpander(IReceiver nextReceiver) => new(nextReceiver);

    /// <summary>
    /// Checks a serialization parameter's value, giving it in its normal form (yes or no for a
    /// boolean, EQNames for a list of names).
    /// </summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The value, or null.</param>
    /// <exception cref="XPathException">The value isn't valid (SEPM0016), or the parameter
    /// isn't known (XQST0109).</exception>
    public virtual string? CheckOutputProperty(string key, string? value)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        if (!key.StartsWith("{", StringComparison.Ordinal))
        {
            switch (key)
            {
                case SaxonOutputKeys.AllowDuplicateNames:
                case SaxonOutputKeys.EscapeUriAttributes:
                case SaxonOutputKeys.IncludeContentType:
                case SaxonOutputKeys.JsonLines:
                case OutputKeys.Indent:
                case OutputKeys.OmitXmlDeclaration:
                case SaxonOutputKeys.UndeclarePrefixes:
                case SaxonOutputKeys.BuildTree:
                case SaxonOutputKeys.ByteOrderMark:
                case SaxonOutputKeys.Canonical:
                case SaxonOutputKeys.EscapeSolidus:
                    if (value is not null)
                    {
                        value = CheckYesOrNo(key, value);
                    }
                    break;
                case OutputKeys.CdataSectionElements:
                case SaxonOutputKeys.SuppressIndentation:
                case SaxonOutputKeys.UseCharacterMaps:
                    if (value is not null)
                    {
                        value = CheckListOfEQNames(key, value);
                    }
                    break;
                case OutputKeys.DoctypePublic:
                    if (value is not null)
                    {
                        CheckPublicIdentifier(value);
                    }
                    break;
                case OutputKeys.DoctypeSystem:
                    if (value is not null)
                    {
                        CheckSystemIdentifier(value);
                    }
                    break;
                case OutputKeys.Encoding:
                case SaxonOutputKeys.ItemSeparator:
                case OutputKeys.MediaType:
                case SaxonOutputKeys.ParameterDocument:
                case OutputKeys.Version:
                    // no constraints
                    break;
                case SaxonOutputKeys.HtmlVersion:
                    if (value is not null)
                    {
                        CheckDecimal(key, value);
                    }
                    break;
                case OutputKeys.Method:
                case SaxonOutputKeys.JsonNodeOutputMethod:
                    if (value is not null)
                    {
                        value = CheckMethod(key, value);
                    }
                    break;
                case SaxonOutputKeys.NormalizationForm:
                    if (value is not null)
                    {
                        CheckNormalizationForm(value);
                    }
                    break;
                case OutputKeys.Standalone:
                    if (value is not null && value != "omit")
                    {
                        try
                        {
                            value = CheckYesOrNo(key, value);
                        }
                        catch (XPathException)
                        {
                            throw new XPathException("Serialization parameter {standalone} must have the value yes|no, true|false, 1|0, or 'omit'", "SEPM0016");
                        }
                    }
                    break;
                default:
                    throw new XPathException("Unknown serialization parameter " + Err.Wrap(key), "XQST0109");
            }
        }
        else if (key.StartsWith("{http://saxon.sf.net/}", StringComparison.Ordinal))
        {
            // some of Saxon's parameters are recognized in HE, for internal purposes
            switch (key)
            {
                case SaxonOutputKeys.SpecVersion:
                case SaxonOutputKeys.ParameterDocumentBaseUri:
                    break;
                case SaxonOutputKeys.SupplySourceLocator:
                case SaxonOutputKeys.Unfailing:
                    if (value is not null)
                    {
                        value = CheckYesOrNo(key, value);
                    }
                    break;
                default:
                    throw new XPathException("Serialization parameter " + Err.Wrap(key, Err.EQName) + " is not available in Saxon-HE", "XQST0109");
            }
        }
        return value;
    }

    /// <summary>yes or no, for yes|no, true|false or 1|0.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="XPathException">It's none of these (SEPM0016).</exception>
    protected static string CheckYesOrNo(string key, string value) => value switch
    {
        "yes" or "true" or "1" => "yes",
        "no" or "false" or "0" => "no",
        _ => throw new XPathException("Serialization parameter " + Err.Wrap(key) + " must have the value yes|no, true|false, or 1|0", "SEPM0016"),
    };

    private string CheckMethod(string key, string value)
    {
        if (value is not ("xml" or "html" or "xhtml" or "text"))
        {
            string allowed;
            if (key == SaxonOutputKeys.JsonNodeOutputMethod)
            {
                allowed = "xml|html|xhtml|text";
            }
            else
            {
                allowed = "xml|html|xhtml|text|json|adaptive";
                if (value is "json" or "adaptive")
                {
                    return value;
                }
            }
            if (value.StartsWith("{", StringComparison.Ordinal))
            {
                value = "Q" + value;
            }
            if (IsValidEQName(value))
            {
                CheckExtensions(value);
            }
            else
            {
                throw new XPathException("Invalid value (" + value + ") for serialization method: " +
                    "must be " + allowed + ", or a QName in 'Q{uri}local' form", "SEPM0016");
            }
        }
        return value;
    }

    private static void CheckNormalizationForm(string value)
    {
        if (!NameChecker.IsValidNmtoken(StringView.Of(value)))
        {
            throw new XPathException("Invalid value for normalization-form: " +
                "must be NFC, NFD, NFKC, NFKD, fully-normalized, or none", "SEPM0016");
        }
    }

    private static bool IsValidEQName(string value)
    {
        if (value.Length == 0 || !value.StartsWith("Q{", StringComparison.Ordinal))
        {
            return false;
        }
        var closer = value.IndexOf('}', 2);
        return closer >= 2 && closer != value.Length - 1 && NameChecker.IsValidNCName(value.Substring(closer + 1));
    }

    private static bool IsValidClarkName(string value) =>
        value.StartsWith("{", StringComparison.Ordinal) ? IsValidEQName("Q" + value) : IsValidEQName("Q{}" + value);

    /// <summary>Checks that a value is a non-negative integer.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="XPathException">It isn't (SEPM0016).</exception>
    protected static void CheckNonNegativeInteger(string key, string value)
    {
        if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) || n < 0)
        {
            throw new XPathException("Value of " + Err.Wrap(key) + " must be a non-negative integer", "SEPM0016");
        }
    }

    private static void CheckDecimal(string key, string value)
    {
        if (!BigDecimalValue.CastableAsDecimal(value))
        {
            throw new XPathException("Value of " + Err.Wrap(key) + " must be a decimal number", "SEPM0016");
        }
    }

    /// <summary>A list of names as EQNames (a Clark name or a no-namespace name made an EQName), each followed by a space.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The list.</param>
    /// <exception cref="XPathException">A name isn't valid (SEPM0016).</exception>
    protected static string CheckListOfEQNames(string key, string value)
    {
        var builder = new StringBuilder();
        foreach (var s in Tokens(value))
        {
            if (IsValidEQName(s) || NameChecker.IsValidNCName(s))
            {
                builder.Append(s);
            }
            else if (IsValidClarkName(s))
            {
                builder.Append(s.StartsWith("{", StringComparison.Ordinal) ? "Q" : "Q{}").Append(s);
            }
            else
            {
                throw new XPathException("Value of " + Err.Wrap(key) + " must be a list of QNames in 'Q{uri}local' notation", "SEPM0016");
            }
            builder.Append(' ');
        }
        return builder.ToString();
    }

    /// <summary>A list of names as EQNames, or <c>*</c>, separated by spaces.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The list.</param>
    /// <exception cref="XPathException">A name isn't valid (SEPM0016).</exception>
    protected static string CheckListOfEQNamesAllowingStar(string key, string value)
    {
        var builder = new StringBuilder();
        foreach (var s in Tokens(value))
        {
            if (s == "*" || IsValidEQName(s) || NameChecker.IsValidNCName(s))
            {
                builder.Append(s);
            }
            else if (IsValidClarkName(s))
            {
                builder.Append(s.StartsWith("{", StringComparison.Ordinal) ? "Q" : "Q{}").Append(s);
            }
            else
            {
                throw new XPathException("Value of " + Err.Wrap(key) + " must be a list of QNames in 'Q{uri}local' notation", "SEPM0016");
            }
            builder.Append(' ');
        }
        return builder.ToString().Trim();
    }

    // Java's Whitespace.Tokenizer: tokens separated by XML whitespace.
    private static string[] Tokens(string value) => value.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

    // Java: ^[\s\r\na-zA-Z0-9\-'()+,./:=?;!*#@$_%]*$, where \s is Java's [ \t\n\x0B\f\r]
    private static void CheckPublicIdentifier(string value)
    {
        foreach (var c in value)
        {
            var ok = c is ' ' or '\t' or '\n' or '\u000B' or '\f' or '\r'
                || c is >= 'a' and <= 'z' || c is >= 'A' and <= 'Z' || c is >= '0' and <= '9'
                || "-'()+,./:=?;!*#@$_%".IndexOf(c) >= 0;
            if (!ok)
            {
                throw new XPathException("Invalid character in doctype-public parameter", "SEPM0016");
            }
        }
    }

    private static void CheckSystemIdentifier(string value)
    {
        if (value.IndexOf('\'') >= 0 && value.IndexOf('"') >= 0)
        {
            throw new XPathException("The doctype-system parameter must not contain both an apostrophe and a quotation mark", "SEPM0016");
        }
    }

    /// <summary>Checks a method that's a QName: none is available in Saxon-HE.</summary>
    /// <param name="key">The method's name.</param>
    /// <exception cref="XPathException">Always.</exception>
    protected virtual void CheckExtensions(string key) =>
        throw new XPathException("Serialization property " + Err.Wrap(key, Err.EQName) + " is not available in Saxon-HE");
}
