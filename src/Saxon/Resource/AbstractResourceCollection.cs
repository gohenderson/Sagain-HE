// Ported from net/sf/saxon/resource/AbstractResourceCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using IResource = Sagain.Lib.IResource;

namespace Sagain.Resource;

/// <summary>
/// The base of the collections Saxon provides: the collection URI, its query parameters, and
/// how to make a resource from a URI by guessing its media type. (Java
/// <c>AbstractResourceCollection</c>.)
/// </summary>
/// <remarks>
/// Only <c>file:</c> resources (and <c>data:</c> URIs in catalogs) are read: there are no
/// network connections in the port, so a resource in another scheme fails as one that can't be
/// opened, where the Java would ask the server for its content type.
/// </remarks>
internal abstract class AbstractResourceCollection : IResourceCollection
{
    /// <summary>The configuration.</summary>
    protected Configuration Config { get; }

    /// <summary>The query parameters of the collection URI, or null.</summary>
    protected URIQueryParameters? Params { get; set; }

    /// <summary>Makes a collection.</summary>
    /// <param name="config">The configuration.</param>
    protected AbstractResourceCollection(Configuration config)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>Fails with FODC0002 if there is no collection URI (no default collection).</summary>
    /// <param name="collectionUri">The collection URI.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The URI is null.</exception>
    public static void CheckNotNull(string? collectionUri, IXPathContext? context)
    {
        if (collectionUri is null)
        {
            throw new XPathException("No default collection has been defined")
                .WithErrorCode("FODC0002")
                .WithXPathContext(context);
        }
    }

    /// <inheritdoc/>
    public virtual string? CollectionUri { get; protected set; }

    /// <inheritdoc/>
    public abstract IEnumerable<string> GetResourceUris(IXPathContext context);

    /// <inheritdoc/>
    public abstract IEnumerable<IResource?> GetResources(IXPathContext context);

    /// <inheritdoc/>
    /// <remarks>Stable if the query parameter <c>stable=yes</c> says so; with no such parameter,
    /// as <see cref="Configuration.StableCollectionUri"/> says; with no query parameters, not stable.</remarks>
    public virtual bool IsStable(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (Params is null)
        {
            return false;
        }
        return Params.Stable ?? context.Configuration.StableCollectionUri;
    }

    /// <summary>Registers a resource factory for a media type, in the configuration.</summary>
    /// <param name="contentType">The media type.</param>
    /// <param name="factory">The factory.</param>
    public void RegisterContentType(string contentType, ResourceFactory factory) =>
        Config.RegisterMediaType(contentType, factory);

    /// <summary>The parsing options that the query parameters ask for.</summary>
    /// <param name="parameters">The query parameters, or null.</param>
    /// <param name="context">The dynamic context.</param>
    protected static ParseOptions OptionsFromQueryParameters(URIQueryParameters? parameters, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var options = context.Configuration.ParseOptions;
        if (parameters is not null)
        {
            if (parameters.ValidationMode is { } v)
            {
                options = options.WithSchemaValidationMode(v);
            }
            if (parameters.XInclude is { } xInclude)
            {
                options = options.WithXIncludeAware(xInclude);
            }
            if (parameters.SpaceStrippingRule is { } stripSpace)
            {
                options = options.WithSpaceStrippingRule(stripSpace);
            }
            // (The Java's "parser" parameter names a SAX parser class: there are none here.)
            var onError = parameters.OnError ?? URIQueryParameters.OnErrorFail;
            var controller = context.Controller;
            var oldErrorReporter = controller is null ? context.Configuration.MakeErrorReporter() : controller.ErrorReporter;
            options = SetupErrorHandlingForCollection(options, onError, oldErrorReporter);
        }
        return options;
    }

    /// <summary>Sets the error reporter for parsing a collection's documents, as <c>on-error</c> asks.</summary>
    /// <param name="options">The options.</param>
    /// <param name="onError">One of <see cref="URIQueryParameters.OnErrorFail"/>,
    /// <see cref="URIQueryParameters.OnErrorWarning"/> or <see cref="URIQueryParameters.OnErrorIgnore"/>.</param>
    /// <param name="oldErrorReporter">The reporter to send warnings to.</param>
    public static ParseOptions SetupErrorHandlingForCollection(ParseOptions options, int onError, IErrorReporter oldErrorReporter)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (onError == URIQueryParameters.OnErrorIgnore)
        {
            options = options.WithErrorReporter(new ErrorSuppressor());
        }
        else if (onError == URIQueryParameters.OnErrorWarning)
        {
            options = options.WithErrorReporter(new ErrorAsWarningReporter(oldErrorReporter));
        }
        return options;
    }

    private sealed class ErrorSuppressor : IErrorReporter
    {
        public void Report(IXmlProcessingError processingError)
        {
        }
    }

    private sealed class ErrorAsWarningReporter(IErrorReporter originalErrorReporter) : IErrorReporter
    {
        public void Report(IXmlProcessingError error)
        {
            if (error is null)
            {
                throw new ArgumentNullException(nameof(error));
            }
            if (error.IsWarning)
            {
                originalErrorReporter.Report(error);
            }
            else
            {
                originalErrorReporter.Report(error.AsWarning());
                var supp = new XmlProcessingIncident("The document will be excluded from the collection",
                                                     SaxonErrorCode.SXWN9050).AsWarning();
                supp.Location = error.Location;
                originalErrorReporter.Report(supp);
            }
        }
    }

    /// <summary>
    /// What is known about a resource before it is read: its URI, perhaps its content (bytes or
    /// text), its media type and encoding, and how to parse it. (Java <c>InputDetails</c>.)
    /// </summary>
#pragma warning disable CA1034, CA1819 // A nested class with a byte array, as in the Java
    public class InputDetails
    {
        /// <summary>The resource's URI.</summary>
        public string? ResourceUri { get; set; }

        /// <summary>The resource's bytes, if read.</summary>
        public byte[]? BinaryContent { get; set; }

        /// <summary>The resource's text, if read.</summary>
        public string? CharacterContent { get; set; }

        /// <summary>The media type, if known.</summary>
        public string? ContentType { get; set; }

        /// <summary>The character encoding, if known.</summary>
        public string? Encoding { get; set; }

        /// <summary>How to parse the resource if it is XML, or null for the configuration's options.</summary>
        public ParseOptions? ParseOptions { get; set; }

        /// <summary>What to do when the resource can't be read (a <see cref="URIQueryParameters"/> code).</summary>
        public int OnError { get; set; } = URIQueryParameters.OnErrorFail;

        /// <summary>Opens the resource.</summary>
        /// <param name="config">The configuration.</param>
        /// <exception cref="IOException">It can't be opened.</exception>
        public Stream GetInputStream(Configuration config) =>
            ResourceLoader.UrlStream(config, ResourceUri ?? throw new IOException("The resource has no URI"));

        /// <summary>The resource's bytes: its binary content, its text encoded, or what it holds.</summary>
        /// <param name="config">The configuration.</param>
        /// <exception cref="XPathException">It can't be read.</exception>
        public byte[] ObtainBinaryContent(Configuration config)
        {
            if (BinaryContent is not null)
            {
                return BinaryContent;
            }
            if (CharacterContent is not null)
            {
                return BinaryResource.Encode(CharacterContent, Encoding ?? "UTF-8");
            }
            try
            {
                using var stream = GetInputStream(config);
                return BinaryResource.ReadBinaryFromStream(stream, ResourceUri);
            }
            catch (IOException e)
            {
                throw new XPathException(e.Message, e);
            }
        }

        /// <summary>
        /// The resource's text: its character content, its bytes decoded, or what it holds, in its
        /// encoding or the one its first bytes show (UTF-8 by default).
        /// </summary>
        /// <param name="config">The configuration.</param>
        /// <returns>The text, or null if it can't be read and <see cref="OnError"/> isn't "fail".</returns>
        /// <exception cref="XPathException">It can't be read, and <see cref="OnError"/> is "fail".</exception>
        public string? ObtainCharacterContent(Configuration config)
        {
            if (CharacterContent is not null)
            {
                return CharacterContent;
            }
            if (BinaryContent is not null && Encoding is not null)
            {
                return BinaryResource.Decode(BinaryContent, Encoding);
            }
            try
            {
                var stream = GetInputStream(config);
                var enc = Encoding;
                if (enc is null)
                {
                    enc = EncodingDetector.InferStreamEncoding(stream, "UTF-8", null, out stream);
                }
                return CharacterContent = CatalogCollection.MakeStringFromStream(stream, enc);
            }
            catch (IOException e)
            {
                if (OnError == URIQueryParameters.OnErrorFail)
                {
                    throw new XPathException(e.Message, e);
                }
                return null;
            }
        }
    }
#pragma warning restore CA1034, CA1819

    /// <summary>
    /// Finds out about a resource from its URI: its media type, from the query parameter
    /// <c>content-type</c>, its name or (if that type has no factory) its first bytes.
    /// </summary>
    /// <param name="resourceUri">The resource's absolute URI.</param>
    /// <exception cref="XPathException">The URI is invalid or the resource can't be read.</exception>
    protected InputDetails GetInputDetails(string resourceUri)
    {
        var inputDetails = new InputDetails();
        try
        {
            inputDetails.ResourceUri = resourceUri;
            var uri = new JavaUri(resourceUri);
            var isFile = uri.Scheme == "file";
            if (isFile)
            {
                inputDetails.ContentType = Params?.ContentType ?? GuessContentTypeFromName(resourceUri);
            }
            else
            {
                // The Java asks the server (URLConnection.getContentType); the port makes no
                // network connections.
                throw new IOException("Cannot read " + resourceUri + ": only file: URIs are read");
            }
            if (inputDetails.ContentType is null || Config.GetResourceFactoryForMediaType(inputDetails.ContentType) is null)
            {
                byte[] start;
                var path = ResourceLoader.FileUrlToPath(resourceUri);
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read))
                {
                    if (stream.Length <= 1024)
                    {
                        inputDetails.BinaryContent = BinaryResource.ReadBinaryFromStream(stream, resourceUri);
                        start = inputDetails.BinaryContent;
                    }
                    else
                    {
                        start = JavaCharsets.ReadUpTo(stream, 16);
                    }
                }
                inputDetails.ContentType = GuessContentTypeFromContent(start);
            }
            if (Params?.OnError is { } onError)
            {
                inputDetails.OnError = onError;
            }
            return inputDetails;
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new XPathException(e.Message, e);
        }
    }

    /// <summary>The media type for a resource's name: Java's guess from its extension, or the
    /// configuration's media type for the extension.</summary>
    /// <param name="resourceUri">The resource's URI or name.</param>
    protected string? GuessContentTypeFromName(string resourceUri)
    {
        var contentTypeFromName = JavaContentTypes.GuessContentTypeFromName(resourceUri);
        if (contentTypeFromName is null)
        {
            var extension = GetFileExtension(resourceUri);
            if (extension is not null)
            {
                contentTypeFromName = Config.GetMediaTypeForFileExtension(extension);
            }
        }
        return contentTypeFromName;
    }

    /// <summary>The media type that a resource's first bytes show, or null (Java's guess).</summary>
    /// <param name="start">The first bytes (16 are enough).</param>
    protected static string? GuessContentTypeFromContent(byte[] start) =>
        JavaContentTypes.GuessContentTypeFromStream(start);

    private static string? GetFileExtension(string name)
    {
        var i = name.LastIndexOf('.');
        var p = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
        if (i > p && i + 1 < name.Length)
        {
            return name.Substring(i + 1);
        }
        return null;
    }

    /// <summary>Makes a resource from its details, by the factory for its media type (binary if none).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="details">The resource's details.</param>
    /// <exception cref="XPathException">It can't be made.</exception>
    public static IResource MakeResource(IXPathContext context, InputDetails details)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        ResourceFactory? factory = null;
        var contentType = details.ContentType;
        if (contentType is not null)
        {
            factory = context.Configuration.GetResourceFactoryForMediaType(contentType);
        }
        factory ??= BinaryResource.Factory;
        return factory(context, details);
    }

    /// <summary>
    /// Remakes a binary or text resource as the resource its media type calls for, if a factory
    /// is registered for it.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="basicResource">The resource.</param>
    /// <exception cref="XPathException">It can't be made.</exception>
    public IResource MakeTypedResource(IXPathContext context, IResource basicResource)
    {
        if (basicResource is null)
        {
            throw new ArgumentNullException(nameof(basicResource));
        }
        var mediaType = basicResource.ContentType;
        var factory = Config.GetResourceFactoryForMediaType(mediaType);
        if (factory is null)
        {
            return basicResource;
        }
        if (basicResource is BinaryResource br)
        {
            var details = new InputDetails
            {
                BinaryContent = br.Data,
                ContentType = mediaType,
                ResourceUri = basicResource.ResourceUri,
            };
            return factory(context, details);
        }
        if (basicResource is UnparsedTextResource utr)
        {
            var details = new InputDetails
            {
                CharacterContent = utr.GetContent(),
                ContentType = mediaType,
                ResourceUri = basicResource.ResourceUri,
            };
            return factory(context, details);
        }
        return basicResource;
    }

    /// <summary>Makes a resource from its URI.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="resourceUri">The resource's URI.</param>
    /// <exception cref="XPathException">It can't be read or made.</exception>
    public IResource MakeResource(IXPathContext context, string resourceUri) =>
        MakeResource(context, GetInputDetails(resourceUri));

    /// <summary>
    /// Asks the collection to strip whitespace from its documents as it builds them.
    /// </summary>
    /// <param name="rules">Which whitespace text nodes to strip.</param>
    /// <returns>True if the collection will do it; false (the default) if the caller must.</returns>
    public virtual bool StripWhitespace(ISpaceStrippingRule? rules) => false;
}
