// New in the port: the resource resolver of SaxonCS's published API, a delegate where the Java has
// the lib.ResourceResolver interface (IResourceResolver).
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon;
using Saxon.Lib;

namespace Sagain.Api;

/// <summary>Finds a resource (a document, a stylesheet module, a text) for a request.</summary>
/// <param name="request">The request.</param>
/// <returns>The resource, or null to leave the request to the next resolver (in the end, the standard one).</returns>
public delegate IResource? ResourceResolver(ResourceRequest request);

/// <summary>An <see cref="IResourceResolver"/> that calls a <see cref="ResourceResolver"/>.</summary>
internal sealed class ResourceResolverWrapper(ResourceResolver resolver) : IResourceResolver
{
    public ResourceResolver Resolver { get; } = resolver ?? throw new ArgumentNullException(nameof(resolver));

    public Source? Resolve(Saxon.Lib.ResourceRequest request)
    {
        var resource = Resolver(new ResourceRequest(request));
        return resource is null ? null : ApiResources.AsSource(resource);
    }

    /// <summary>An engine resolver for a delegate, or null for null.</summary>
    public static IResourceResolver? Wrap(ResourceResolver? resolver) => resolver is null ? null : new ResourceResolverWrapper(resolver);

    /// <summary>The delegate an engine resolver is, or one that calls it, giving the node it finds.</summary>
    public static ResourceResolver? Unwrap(IResourceResolver? resolver, Processor processor) => resolver switch
    {
        null => null,
        ResourceResolverWrapper w => w.Resolver,
        _ => request => resolver.Resolve(request.Implementation) is { } source
            ? new NodeResource(processor.NewDocumentBuilder().Build(source))
            : null,
    };
}

/// <summary>A text resolver (<c>unparsed-text()</c>) that asks a <see cref="ResourceResolver"/> first.</summary>
internal sealed class TextResolverWrapper(ResourceResolver resolver, IUnparsedTextUriResolver fallback) : IUnparsedTextUriResolver
{
    public ResourceResolver Resolver => resolver;

    public IUnparsedTextUriResolver Fallback => fallback;

    public TextReader? Resolve(string absoluteUri, string? encoding, Configuration config, bool fallbackEncoding)
    {
        var request = new Saxon.Lib.ResourceRequest
        {
            Uri = absoluteUri,
            Nature = Saxon.Lib.ResourceRequest.TextNature,
            RequestedEncoding = encoding,
        };
        var resource = Resolver(new ResourceRequest(request));
        return resource is null
            ? fallback.Resolve(absoluteUri, encoding, config, fallbackEncoding)
            : ApiResources.AsTextReader(resource, encoding);
    }
}
