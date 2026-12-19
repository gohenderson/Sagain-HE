// Ported from net/sf/saxon/lib/ResourceRequest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>A request for a resource, passed to an <see cref="IResourceResolver"/>.</summary>
internal class ResourceRequest
{
    /// <summary>The nature of a text file read by <c>unparsed-text()</c>.</summary>
    public const string TextNature = "https://www.iana.org/assignments/media-types/text/plain";

    /// <summary>The nature of a resource read as bytes.</summary>
    public const string BinaryNature = "https://www.iana.org/assignments/media-types/application/binary";

    /// <summary>The nature of an XQuery module.</summary>
    public const string XQueryNature = "https://www.iana.org/assignments/media-types/application/xquery";

    /// <summary>The nature of an XSLT stylesheet module.</summary>
    public const string XsltNature = NamespaceConstant.Xslt;

    /// <summary>The nature of an XML schema document.</summary>
    public const string XsdNature = NamespaceConstant.Schema;

    /// <summary>The nature of an XML document.</summary>
    public const string XmlNature = "https://www.iana.org/assignments/media-types/application/xml";

    /// <summary>The nature of a DTD.</summary>
    public const string DtdNature = "https://www.iana.org/assignments/media-types/application/xml-dtd";

    /// <summary>The nature of an external parsed entity.</summary>
    public const string ExternalEntityNature = "https://www.iana.org/assignments/media-types/application/xml-external-parsed-entity";

    /// <summary>The nature of a schema.</summary>
    public const string SchemaNature = "http://www.w3.org/2001/XMLSchema";

    /// <summary>Any nature (null).</summary>
    public const string? AnyNature = null;

    /// <summary>Any purpose (null).</summary>
    public const string? AnyPurpose = null;

    /// <summary>The purpose of a schema fetched to validate a document.</summary>
    public const string ValidationPurpose = "http://www.rddl.org/purposes#validation";

    /// <summary>The absolute URI of the resource (or the namespace, if <see cref="UriIsNamespace"/>).</summary>
    public string? Uri { get; set; }

    /// <summary>The base URI the relative URI was resolved against, if known.</summary>
    public string? BaseUri { get; set; }

    /// <summary>The URI as written, before it was resolved, if known.</summary>
    public string? RelativeUri { get; set; }

    /// <summary>The public ID (of a DTD or entity), if any.</summary>
    public string? PublicId { get; set; }

    /// <summary>The name of the entity, if the resource is an external entity.</summary>
    public string? EntityName { get; set; }

    /// <summary>What kind of resource is wanted (one of the <c>…Nature</c> constants), or null for any.</summary>
    public string? Nature { get; set; }

    /// <summary>What the resource is wanted for, or null for any purpose.</summary>
    public string? Purpose { get; set; }

    /// <summary>Whether <see cref="Uri"/> is a namespace rather than a location.</summary>
    public bool UriIsNamespace { get; set; }

    /// <summary>Whether the resource will be streamed.</summary>
    public bool Streamable { get; set; }

    /// <summary>The encoding asked for, if any.</summary>
    public string? RequestedEncoding { get; set; }

    /// <summary>A copy of this request.</summary>
    public ResourceRequest Copy() => (ResourceRequest)MemberwiseClone();

    /// <summary>
    /// Asks each resolver in turn (skipping nulls) until one finds the resource.
    /// </summary>
    /// <param name="resolvers">The resolvers.</param>
    /// <returns>The resource, or null if none of them found it. If the URI has a fragment
    /// identifier, the resource is an <see cref="AugmentedSource"/> whose <see cref="IDFilter"/>
    /// keeps only the element with that ID.</returns>
    /// <exception cref="XPathException">A resolver failed.</exception>
    public Source? Resolve(params IResourceResolver?[] resolvers)
    {
        if (resolvers is null)
        {
            throw new ArgumentNullException(nameof(resolvers));
        }
        var requestedUri = RelativeUri ?? Uri!;
        string? id = null;
        var hash = requestedUri.IndexOf('#');
        if (hash >= 0)
        {
            // The Java makes an adjusted copy of the request without the fragment here, and
            // then passes each resolver the original request; so does the port.
            id = requestedUri.Substring(hash + 1);
        }
        Source? resolvedSource = null;
        foreach (var resolver in resolvers)
        {
            if (resolver is not null)
            {
                Source? s;
                try
                {
                    s = resolver.Resolve(this);
                }
                catch (XPathException e) when (e.InnerException is ArgumentException { InnerException: FormatException uriError })
                {
                    throw new XPathException("Invalid URI " + Uri, uriError);
                }
                if (s is not null)
                {
                    resolvedSource = s;
                    break;
                }
            }
        }
        if (resolvedSource is not null && id is not null)
        {
            var augmented = AugmentedSource.MakeAugmentedSource(resolvedSource);
            augmented.AddFilter(next => new IDFilter(next, id));
            resolvedSource = augmented;
        }
        return resolvedSource;
    }
}
