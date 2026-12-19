// Ported from net/sf/saxon/lib/StandardUnparsedTextResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Resource;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The default <see cref="IUnparsedTextUriResolver"/>: asks the configuration's resource
/// resolver, then the <see cref="DirectResourceResolver"/>, for the resource, and reads it in
/// the requested encoding, or one inferred from its start.
/// </summary>
/// <remarks>Java's <c>SAXSource</c> results aren't supported, as in SaxonCS.</remarks>
internal class StandardUnparsedTextResolver : IUnparsedTextUriResolver
{
    /// <summary>Whether to log each step (to the configuration's logger).</summary>
    public bool Debugging { get; set; }

    /// <inheritdoc/>
    public TextReader? Resolve(string absoluteUri, string? encoding, Configuration config, bool fallback)
    {
        if (absoluteUri is null)
        {
            throw new ArgumentNullException(nameof(absoluteUri));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var err = config.Logger;
        if (Debugging)
        {
            err.LogInfo("unparsed-text(): processing " + absoluteUri);
            err.LogInfo("unparsed-text(): requested encoding = " + encoding);
        }
        bool isAbsolute;
        try
        {
            isAbsolute = new JavaUri(absoluteUri).IsAbsolute;
        }
        catch (FormatException)
        {
            isAbsolute = false;
        }
        if (!isAbsolute)
        {
            throw new XPathException("Resolved URI supplied to unparsed-text() is not absolute: " + absoluteUri,
                "FOUT1170");
        }
        var rr = new ResourceRequest
        {
            Uri = absoluteUri,
            Nature = encoding is null ? ResourceRequest.BinaryNature : ResourceRequest.TextNature,
            Purpose = ResourceRequest.AnyPurpose,
        };
        var resolved = rr.Resolve(config.ResourceResolver, new DirectResourceResolver(config))
            ?? throw new XPathException("unparsed-text(): failed to resolve URI " + absoluteUri);
        if (resolved is StreamSource ss)
        {
            return GetReaderFromStreamSource(ss, encoding, config, Debugging, false);
        }
        throw new XPathException("Resolver for unparsed-text() returned non-StreamSource");
    }

    /// <summary>
    /// A reader of a stream source's text: in the given encoding, or else one inferred from
    /// the start of the text (UTF-8 by default).
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="encoding">The encoding, or null.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="debug">Whether to log what is inferred.</param>
    /// <param name="fallback">Whether characters that can't be decoded become U+FFFD.</param>
    /// <exception cref="XPathException">It can't be read.</exception>
    public static TextReader GetReaderFromStreamSource(StreamSource source, string? encoding, Configuration config,
        bool debug, bool fallback)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var inputStream = source.Stream;
        if (inputStream is null)
        {
            if (source.Reader is not null)
            {
                return source.Reader;
            }
            var systemId = source.SystemId;
            if (systemId is not null)
            {
                try
                {
                    return ResourceLoader.UrlReader(config, systemId, encoding);
                }
                catch (IOException e)
                {
                    throw new XPathException("unparsed-text(): cannot retrieve " + systemId, e);
                }
            }
            throw new XPathException("unparsed-text(): resolver returned empty StreamSource");
        }
        // Java's TypedStreamSource, which carries a content type, isn't ported: the Java's
        // default resolver (a CatalogResourceResolver, through the org.xmlresolver library)
        // gives one for every resource it can open, but a file's content type has no charset,
        // so the text is read in the same encoding here. Java bug not kept: for a
        // TypedStreamSource the Java raises an unknown encoding with no error code, so
        // unparsed-text('a.txt', 'nonsense') gives FOUT1170 rather than FOUT1190
        // (SAXON-BUGS.md 58); here DetectEncoding gives FOUT1200, which the functions make
        // FOUT1190 when the encoding was given.
        return DetectEncoding(inputStream, encoding, config, debug);
    }

    /// <summary>A reader of a stream in the given encoding, or one inferred from its start.</summary>
    /// <param name="inputStream">The bytes.</param>
    /// <param name="encoding">The encoding, or null.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="debug">Whether to log what is inferred.</param>
    /// <exception cref="XPathException">The encoding isn't known (FOUT1200).</exception>
    public static TextReader DetectEncoding(Stream inputStream, string? encoding, Configuration config, bool debug)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        try
        {
            if (encoding is null)
            {
                var err = config.Logger;
                encoding = EncodingDetector.InferStreamEncoding(inputStream, "utf-8", debug ? err : null, out inputStream);
                if (debug)
                {
                    err.LogInfo("unparsed-text(): inferred encoding = " + encoding);
                }
            }
        }
        catch (IOException)
        {
            encoding = "UTF-8";
        }
        try
        {
            return ResourceLoader.GetReaderFromStream(inputStream, encoding, false);
        }
        catch (UnsupportedEncodingException e)
        {
            // Java's XPathException(Throwable) takes the cause's toString() as its message
            throw new XPathException("java.io.UnsupportedEncodingException: " + e.Message, e).WithErrorCode("FOUT1200");
        }
    }
}
