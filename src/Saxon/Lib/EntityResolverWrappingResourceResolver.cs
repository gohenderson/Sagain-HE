// Ported from net/sf/saxon/lib/EntityResolverWrappingResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Net;
using System.Text;
using System.Xml;
using Saxon.Trans;

namespace Saxon.Lib;

/// <summary>
/// An <see cref="XmlResolver"/> that fetches a document's external DTD and external entities
/// through Saxon's resource resolvers: the configuration's
/// <see cref="Configuration.ResourceResolver"/> first, then the
/// <see cref="DirectResourceResolver"/>, which reads only <c>file:</c> URIs.
/// </summary>
/// <remarks>
/// The Java is a SAX <c>EntityResolver2</c> wrapping one resource resolver; when that resolver
/// gives null, the SAX parser fetches the URI itself, over the network if need be. Here
/// <see cref="DirectResourceResolver"/> takes the parser's place, so nothing is fetched from the
/// network unless the application's resolver does it, and a URI neither can read is an error.
/// Each request has <see cref="ResourceRequest.ExternalEntityNature"/>, for the external DTD as
/// well as for entities, as in the Java.
/// </remarks>
internal class EntityResolverWrappingResourceResolver : XmlResolver
{
    private readonly Configuration _config;

    /// <summary>Makes a resolver that asks the configuration's resource resolvers.</summary>
    /// <param name="config">The configuration.</param>
    public EntityResolverWrappingResourceResolver(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>Credentials aren't used: the resource resolvers make any connections.</summary>
    public override ICredentials Credentials
    {
        set { }
    }

    /// <summary>
    /// Resolves a system identifier against a base URI as the Java does
    /// (<c>ResolveURI.makeAbsolute</c>), so that Java-style URIs such as <c>file:/a/b.xml</c>
    /// work as bases.
    /// </summary>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="relativeUri">The system identifier.</param>
    /// <returns>The absolute URI.</returns>
    public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
    {
        var baseString = baseUri is null ? null : baseUri.IsAbsoluteUri ? baseUri.AbsoluteUri : baseUri.OriginalString;
        try
        {
            if (relativeUri is not null && (baseString is not null || HasScheme(relativeUri)))
            {
                return ToDotNetUri(Functions.ResolveUri.MakeAbsolute(relativeUri, baseString).ToString());
            }
        }
        catch (Exception e) when (e is FormatException or NotSupportedException)
        {
            // as XmlResolver resolves it
        }
        // no base: a file name, relative to the current directory as a SAX parser takes it
        return base.ResolveUri(baseUri, relativeUri);
    }

    // System.Uri doesn't take the Java's file:/a/b form; it's file:///a/b.
    internal static Uri ToDotNetUri(string uri) =>
        new(uri.StartsWith("file:/", StringComparison.Ordinal) && !uri.StartsWith("file://", StringComparison.Ordinal)
            ? "file://" + uri.Substring(5)
            : uri);

    private static bool HasScheme(string uri)
    {
        var colon = uri.IndexOf(':');
        // more than one letter, so that a Windows drive letter isn't taken for a scheme
        if (colon <= 1 || !char.IsLetter(uri[0]))
        {
            return false;
        }
        for (var i = 0; i < colon; i++)
        {
            var c = uri[i];
            if (!(char.IsLetterOrDigit(c) || c is '+' or '-' or '.'))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Fetches an external DTD or entity.
    /// </summary>
    /// <param name="absoluteUri">Its absolute URI.</param>
    /// <param name="role">Not used.</param>
    /// <param name="ofObjectToReturn">The type wanted: <see cref="Stream"/> (or null).</param>
    /// <returns>A stream of the resource's bytes.</returns>
    /// <exception cref="IOException">No resolver could read the resource.</exception>
    /// <exception cref="XmlException">A resolver reported an error.</exception>
    public override object GetEntity(Uri absoluteUri, string? role, System.Type? ofObjectToReturn)
    {
        if (absoluteUri is null)
        {
            throw new ArgumentNullException(nameof(absoluteUri));
        }
        if (ofObjectToReturn is not null && ofObjectToReturn != typeof(Stream) && ofObjectToReturn != typeof(object))
        {
            throw new XmlException("Unsupported entity type " + ofObjectToReturn.Name);
        }
        var uri = absoluteUri.IsAbsoluteUri ? absoluteUri.AbsoluteUri : absoluteUri.OriginalString;
        var request = new ResourceRequest
        {
            Uri = uri,
            Nature = ResourceRequest.ExternalEntityNature,
            Purpose = ResourceRequest.AnyPurpose,
        };
        Source? resolved;
        try
        {
            resolved = request.Resolve(_config.ResourceResolver, new DirectResourceResolver(_config));
        }
        catch (XPathException e)
        {
            // the Java wraps it in a SAXException
            throw new XmlException(e.Message, e);
        }
        if (resolved is StreamSource ss)
        {
            if (ss.Stream is not null)
            {
                return ss.Stream;
            }
            if (ss.Reader is not null)
            {
                // The parser is given bytes; text from the resolver is passed on as UTF-8
                // (which a text declaration naming another encoding would contradict).
                return new MemoryStream(new UTF8Encoding(false).GetBytes(ss.Reader.ReadToEnd()));
            }
        }
        else if (resolved is not null)
        {
            throw new XmlException("Unexpected Source type in resolveEntity()");
        }
        throw new IOException("Cannot read " + uri +
            " (only file: URIs are read unless Configuration.ResourceResolver reads others)");
    }
}
