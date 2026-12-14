// Ported from net/sf/saxon/resource/CatalogCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Resource;

/// <summary>
/// A collection described by a catalog: an XML document
/// <c>&lt;collection stable="true|false"&gt;&lt;doc href="..."/&gt;...&lt;/collection&gt;</c>
/// whose <c>doc</c> elements give the resources' URIs, relative to the catalog. (Java
/// <c>CatalogCollection</c>.)
/// </summary>
internal class CatalogCollection : AbstractResourceCollection
{
    private bool _stable;

    /// <summary>Makes the collection of a catalog.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="collectionUri">The catalog's absolute URI.</param>
    public CatalogCollection(Configuration config, string collectionUri)
        : base(config)
    {
        CollectionUri = collectionUri;
    }

    /// <inheritdoc/>
    public override IEnumerable<string> GetResourceUris(IXPathContext context)
    {
        CheckNotNull(CollectionUri, context);
        return CatalogContents(CollectionUri!, context);
    }

    /// <inheritdoc/>
    public override IEnumerable<IResource?> GetResources(IXPathContext context)
    {
        CheckNotNull(CollectionUri, context);
        var resourceUris = GetResourceUris(context);
        return Resources();

        IEnumerable<IResource?> Resources()
        {
            foreach (var uri in resourceUris)
            {
                yield return Resource(uri);
            }
        }

        IResource? Resource(string uri)
        {
            try
            {
                if (uri.StartsWith("data:", StringComparison.Ordinal))
                {
                    IResource basicResource;
                    try
                    {
                        basicResource = DataURIScheme.Decode(new JavaUri(uri));
                    }
                    catch (Exception e) when (e is FormatException or ArgumentException)
                    {
                        throw new XPathException(e.Message, e);
                    }
                    return MakeTypedResource(context, basicResource);
                }
                var id = GetInputDetails(uri);
                id.ParseOptions = context.Configuration.ParseOptions.WithSpaceStrippingRule(null) /* the Java's whitespaceRules field, never set */;
                id.ResourceUri = uri;
                return MakeResource(context, id);
            }
            catch (XPathException e)
            {
                // A catalog has no query parameters, so, as in the Java, a failure is kept for
                // when the resource is read.
                int? onError = URIQueryParameters.OnErrorFail;
                if (Params is not null)
                {
                    onError = Params.OnError;
                }
                if (onError == URIQueryParameters.OnErrorFail)
                {
                    return new FailedResource(uri, e);
                }
                if (onError == URIQueryParameters.OnErrorWarning)
                {
                    context.Controller!.Warning("collection(): failed to parse " + uri + ": " + e.Message, e.ShowErrorCode(), null);
                }
                return (IResource?)null;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>As the catalog's <c>stable</c> attribute says, once it has been read; false until then.</remarks>
    public override bool IsStable(IXPathContext context) => _stable;

    /// <summary>Reads a stream as text in a named encoding, putting U+FFFD for bytes that can't
    /// be decoded, as Java's <c>ByteArrayOutputStream.toString(String)</c> does.</summary>
    /// <param name="input">The bytes; the stream is closed.</param>
    /// <param name="encoding">Java's name for the encoding.</param>
    /// <exception cref="IOException">The stream can't be read, or the encoding isn't known.</exception>
    public static string MakeStringFromStream(Stream input, string encoding)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        try
        {
            using var reader = JavaCharsets.MakeReader(input, encoding, true);
            return reader.ReadToEnd();
        }
        catch (ArgumentException e)
        {
            throw new IOException(encoding, e);
        }
    }

    /// <summary>Reads the catalog and gives the absolute URIs of its documents.</summary>
    /// <param name="href">The catalog's URI.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The catalog can't be read or isn't a valid catalog (FODC0004).</exception>
    protected IEnumerable<string> CatalogContents(string href, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var source = DocumentFn.ResolveUri(href, null, null, context);
        var options = new ParseOptions()
            .WithSchemaValidationMode(Validation.Skip)
            .WithDtdValidationMode(Validation.Skip);
        var catalog = context.Configuration.BuildDocumentTree(source, options);
        var iter = catalog.RootNode.IterateChildAxis(NodeKindType.Element);
        var top = (INodeInfo?)iter.Next();
        if (top is null || !(top.LocalPart == "collection" && top.NamespaceUri.Equals(NamespaceUri.Null)))
        {
            string message;
            if (top is null)
            {
                message = "No outermost element found in collection catalog";
            }
            else
            {
                message = "Outermost element of collection catalog should be Q{}collection " +
                          "(found Q{" + top.NamespaceUri + "}" + top.LocalPart + ")";
            }
            throw new XPathException(message)
                .WithErrorCode("FODC0004")
                .WithXPathContext(context);
        }
        iter.Dispose();
        var stableAtt = top.GetAttributeValue(NamespaceUri.Null, "stable");
        if (stableAtt is not null)
        {
            if (stableAtt == "true")
            {
                _stable = true;
            }
            else if (stableAtt == "false")
            {
                _stable = false;
            }
            else
            {
                throw new XPathException(
                        "The 'stable' attribute of element <collection> must be true or false")
                    .WithErrorCode("FODC0004")
                    .WithXPathContext(context);
            }
        }
        var documents = top.IterateChildAxis(NodeKindType.Element);
        var result = new List<string>();
        while (documents.Next() is INodeInfo item)
        {
            if (!(item.LocalPart == "doc" && item.NamespaceUri.Equals(NamespaceUri.Null)))
            {
                throw new XPathException("Children of <collection> element must be <doc> elements")
                    .WithErrorCode("FODC0004")
                    .WithXPathContext(context);
            }
            var hrefAtt = item.GetAttributeValue(NamespaceUri.Null, "href")
                ?? throw new XPathException("A <doc> element in the collection catalog has no @href attribute")
                    .WithErrorCode("FODC0004")
                    .WithXPathContext(context);
            string uri;
            try
            {
                uri = ResolveUri.MakeAbsolute(hrefAtt, item.BaseUri).ToString();
            }
            catch (FormatException)
            {
                throw new XPathException("Invalid base URI or href URI in collection catalog: ("
                                         + item.BaseUri + ", " + hrefAtt + ")")
                    .WithErrorCode("FODC0004")
                    .WithXPathContext(context);
            }
            result.Add(uri);
        }
        return result;
    }
}
