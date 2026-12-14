// New in the port: the collection finder of SaxonCS's published API, a delegate over
// IResources where the Java's lib.CollectionFinder gives a ResourceCollection.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Api;

/// <summary>Finds the resources in the collection with a URI (for <c>fn:collection</c> and <c>fn:uri-collection</c>).</summary>
/// <param name="collectionUri">The collection's absolute URI, or null for the default collection.</param>
/// <returns>The resources, or null if there is no such collection.</returns>
public delegate IEnumerable<IResource>? CollectionFinder(Uri? collectionUri);

/// <summary>The engine's view of the API's resources and collection finders.</summary>
internal static class ApiResources
{
    /// <summary>A resource as a source of a document.</summary>
    public static Source AsSource(IResource resource)
    {
        var uri = resource.ResourceUri?.ToString();
        return resource switch
        {
            NodeResource n => n.Node.AsSource(),
            XmlReaderResource x => ((XdmNode)x.GetXdmItem()).AsSource(),
            TextResource { TextReader: { } r } => new StreamSource(r, uri),
            TextResource { InputStream: { } s } => new StreamSource(s, uri),
            TextResource t => new StreamSource(new StringReader(t.Content!), uri),
            BinaryResource b => new StreamSource(b.InputStream, uri),
            _ => resource.GetXdmItem() is XdmNode node
                ? node.AsSource()
                : throw new XPathException("The resource " + uri + " is not an XML document"),
        };
    }

    /// <summary>A resource's text, for <c>unparsed-text()</c>.</summary>
    public static TextReader AsTextReader(IResource resource, string? encoding) => resource switch
    {
        TextResource t => t.OpenReader(encoding),
        BinaryResource b => encoding is null
            ? new StreamReader(b.InputStream, true)
            : new StreamReader(b.InputStream, System.Text.Encoding.GetEncoding(encoding)),
        _ => new StringReader(resource.GetXdmItem().StringValue),
    };

    /// <summary>An API resource as an engine resource.</summary>
    public static Lib.IResource AsEngineResource(IResource resource) => new EngineResource(resource);

    /// <summary>API resources as engine resources, in order.</summary>
    public static List<Lib.IResource> AsEngineResources(IEnumerable<IResource> resources)
    {
        var list = new List<Lib.IResource>();
        foreach (var resource in resources)
        {
            list.Add(AsEngineResource(resource));
        }
        return list;
    }

    private sealed class EngineResource(IResource resource) : Lib.IResource
    {
        public string ResourceUri => resource.ResourceUri?.ToString() ?? "";

        public string ContentType => resource.ContentType ?? "";

        public IItem GetItem() => resource.GetXdmItem().UnderlyingValue;
    }

    /// <summary>An engine collection finder that calls an API one.</summary>
    public static Lib.CollectionFinder Wrap(CollectionFinder finder, Configuration config) => (context, collectionUri) =>
    {
        Uri? uri = null;
        if (collectionUri is not null && !Uri.TryCreate(collectionUri, UriKind.RelativeOrAbsolute, out uri))
        {
            throw new XPathException("Invalid collection URI " + collectionUri, "FODC0004");
        }
        var resources = finder(uri);
        return resources is null
            ? null
            : new Resource.ExplicitCollection(config, collectionUri ?? "", AsEngineResources(resources));
    };

    /// <summary>The resources of a collection an engine finder finds.</summary>
    public static CollectionFinder Unwrap(Lib.CollectionFinder finder, Configuration config) => collectionUri =>
    {
        var context = config.ConversionContext;
        var collection = finder(context, collectionUri?.ToString()!);
        if (collection is null)
        {
            return null;
        }
        var resources = new List<IResource>();
        foreach (var r in collection.GetResources(context))
        {
            if (r is not null)
            {
                resources.Add(new ItemResource(r));
            }
        }
        return resources;
    };

    private sealed class ItemResource(Lib.IResource resource) : IResource
    {
        public Uri? ResourceUri =>
            Uri.TryCreate(resource.ResourceUri, UriKind.RelativeOrAbsolute, out var u) ? u : null;

        public string? ContentType => resource.ContentType;

        public XdmItem GetXdmItem() => XdmItem.WrapItem(resource.GetItem())!;
    }
}
