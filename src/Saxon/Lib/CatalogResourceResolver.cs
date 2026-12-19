// Ported from net/sf/saxon/lib/CatalogResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Lib.Catalog;
using Sagain.Resource;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// A resource resolver that uses XML catalogs (OASIS XML Catalogs 1.1): a resource whose URI,
/// or external identifier, a catalog maps is read from where the catalog says.
/// </summary>
/// <remarks>
/// <para>The Java wraps the xmlresolver library's <c>XMLResolver</c>; the port's
/// <see cref="CatalogManager"/> looks URIs up as that does (ARCHITECTURE.md, "lib: catalogs").
/// The catalogs are set with <see cref="SetFeature{T}"/> and <see cref="ResolverFeatures.CatalogFiles"/>;
/// there are none at first, so every request gives null.</para>
/// <para>Unlike xmlresolver, which by default opens a resource no catalog maps itself, this
/// gives null for one, so that the next resolver (in the end <see cref="DirectResourceResolver"/>)
/// reads it; and the resource a catalog maps to is read with <see cref="ResourceLoader"/>, so
/// it must be a <c>file:</c> URI (SECURITY.md).</para>
/// <para>Not ported: <c>getExternalSubset</c> and the SAX <c>resolveEntity(publicId, systemId)</c>,
/// which belong to SAX's <c>EntityResolver2</c>, and <c>resolveNamespace</c>, which nothing in
/// Saxon calls.</para>
/// </remarks>
internal class CatalogResourceResolver : IResourceResolver, IConfigurableResourceResolver
{
    private readonly CatalogManager? _manager;

    /// <summary>
    /// Creates a resolver with no catalogs. (As in the Java, which gives xmlresolver an empty
    /// list so that it doesn't read <c>./catalog.xml</c>.)
    /// </summary>
    public CatalogResourceResolver()
        : this(new CatalogManager())
    {
    }

    /// <summary>Creates a resolver that uses the given catalogs.</summary>
    /// <param name="manager">The catalogs, or null for a resolver that resolves nothing.</param>
    public CatalogResourceResolver(CatalogManager? manager) => _manager = manager;

    /// <summary>The catalogs this resolver uses, or null.</summary>
    public CatalogManager? CatalogManager => _manager;

    /// <inheritdoc/>
    /// <remarks>The feature's value, or the type's default if there's no <see cref="CatalogManager"/>.</remarks>
    public T? GetFeature<T>(ResolverFeature<T> feature) => _manager is null ? default : _manager.GetFeature(feature);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">There's no <see cref="CatalogManager"/>
    /// (Java <c>NullPointerException</c>).</exception>
    public void SetFeature<T>(ResolverFeature<T> feature, T value)
    {
        if (_manager is null)
        {
            throw new InvalidOperationException("The catalog resolver has no catalog manager");
        }
        _manager.SetFeature(feature, value);
    }

    /// <summary>
    /// Finds the resource the catalogs map a request to: by its URI, unless it's a DTD or an
    /// external entity, which are found by their system and public identifiers and name.
    /// </summary>
    /// <param name="request">What is wanted.</param>
    /// <returns>The resource, or null if no catalog maps it or it can't be read.</returns>
    /// <exception cref="XPathException">The URI isn't valid.</exception>
    public Source? Resolve(ResourceRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (_manager is null)
        {
            return null;
        }
        var href = request.RelativeUri ?? request.Uri;
        string? name = null;
        string? publicId = null;
        // Java bug not kept: the Java passes the entity name and public identifier on for an
        // external entity only, so a DTD request has no name and xmlresolver throws a
        // NullPointerException for it (SAXON-BUGS.md 117). They're passed on for a DTD too.
        if (request.Nature is ResourceRequest.ExternalEntityNature or ResourceRequest.DtdNature)
        {
            name = request.EntityName;
            publicId = request.PublicId;
        }
        var found = Lookup(href, request.BaseUri, request.Nature, request.Purpose, name, publicId);
        return found is null ? null : Open(found);
    }

    /// <summary>
    /// Finds the external entity the catalogs map an external identifier to (Java SAX
    /// <c>resolveEntity(name, publicId, baseURI, systemId)</c>). As in the Java, the name isn't
    /// used.
    /// </summary>
    /// <param name="name">The entity's name, or null.</param>
    /// <param name="publicId">Its public identifier, or null.</param>
    /// <param name="baseUri">The base URI of the system identifier, or null.</param>
    /// <param name="systemId">Its system identifier, as written, or null.</param>
    /// <returns>The entity, or null if no catalog maps it or it can't be read.</returns>
    /// <exception cref="XPathException">The URI isn't valid.</exception>
    public Source? ResolveEntity(string? name, string? publicId, string? baseUri, string? systemId)
    {
        _ = name;
        if (_manager is null)
        {
            return null;
        }
        var found = Lookup(systemId, baseUri, ResourceRequest.ExternalEntityNature, ResourceRequest.AnyPurpose, null, publicId);
        return found is null ? null : Open(found);
    }

    // Reads the resource a catalog mapped to, or gives null if it can't be read, as xmlresolver
    // does (so that the next resolver tries the URI as requested). xmlresolver opens any URL;
    // the port reads file: URIs only (SECURITY.md).
    private static StreamSource? Open(string uri)
    {
        try
        {
            return new StreamSource(ResourceLoader.UrlStream(null, uri), uri);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // xmlresolver's XMLResolver.lookup: what the catalogs map a URI or external identifier to.
    private string? Lookup(string? href, string? baseUri, string? nature, string? purpose, string? name, string? publicId)
    {
        if (nature == ResourceRequest.DtdNature)
        {
            return LookupDtd(href, baseUri, name, publicId);
        }
        if (nature == ResourceRequest.ExternalEntityNature)
        {
            return LookupEntity(href, baseUri, name, publicId);
        }
        var found = LookupUri(href, baseUri, nature, purpose);
        if (found is null && nature is null)
        {
            found = LookupEntity(href, baseUri, name, publicId);
            if (found is null && name is not null)
            {
                found = LookupDtd(href, baseUri, name, publicId);
            }
        }
        return found;
    }

    private string? LookupUri(string? href, string? baseUri, string? nature, string? purpose)
    {
        if (href is null && baseUri is null)
        {
            return null;
        }
        var found = _manager!.LookupUri(href ?? baseUri!, nature, purpose);
        if (found is null && MakeAbsolute(href, baseUri) is { } absolute)
        {
            found = _manager.LookupUri(absolute, nature, purpose);
        }
        return found;
    }

    private string? LookupEntity(string? systemId, string? baseUri, string? name, string? publicId)
    {
        if (name is null && publicId is null && systemId is null && baseUri is null)
        {
            return null;
        }
        var uriForSystem = _manager!.GetFeature(ResolverFeatures.UriForSystem);
        var found = _manager.LookupEntity(name, systemId, publicId);
        if (found is null && systemId is not null && uriForSystem)
        {
            found = _manager.LookupUri(systemId);
        }
        if (found is null && MakeAbsolute(systemId, baseUri) is { } absolute)
        {
            found = _manager.LookupEntity(name, absolute, publicId);
            if (found is null && uriForSystem)
            {
                found = _manager.LookupUri(absolute);
            }
        }
        return found;
    }

    private string? LookupDtd(string? systemId, string? baseUri, string? name, string? publicId)
    {
        var found = _manager!.LookupDoctype(name, systemId, publicId);
        if (found is null && baseUri is not null && MakeAbsolute(systemId, baseUri) is { } absolute)
        {
            found = _manager.LookupDoctype(name, absolute, publicId);
        }
        return found;
    }

    // The URI made absolute against the base URI, if that changes it, or null.
    private static string? MakeAbsolute(string? uri, string? baseUri)
    {
        try
        {
            string? absolute = null;
            if (baseUri is not null && new JavaUri(baseUri) is { IsAbsolute: true } @base)
            {
                absolute = string.IsNullOrEmpty(uri) ? @base.ToString() : CatalogUris.Resolve(@base, uri!).ToString();
            }
            else if (uri is not null && new JavaUri(uri).IsAbsolute)
            {
                absolute = uri;
            }
            return absolute is not null && absolute != uri ? absolute : null;
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            var formatError = e as FormatException ?? e.InnerException as FormatException;
            throw new XPathException("Exception from catalog resolver resolveNamespace(): ",
                new ArgumentException(e.Message, formatError ?? e));
        }
    }
}
