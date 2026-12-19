// Ported from net/sf/saxon/lib/StandardModuleURIResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The standard module URI resolver: it reads the modules at the location hints (through the
/// configuration's resource resolver), or, if there are none or none can be read, it treats
/// the module namespace as the location. (Java <c>StandardModuleURIResolver</c>.)
/// </summary>
/// <remarks>
/// The Java's resource resolvers can give a <c>SAXSource</c> or an <c>AugmentedSource</c>,
/// which it turns into a <see cref="StreamSource"/>; the port's resolvers give only
/// <see cref="StreamSource"/>s.
/// </remarks>
internal class StandardModuleUriResolver : IModuleUriResolver
{
    private Configuration? _config;

    /// <summary>A resolver with no configuration yet.</summary>
    public StandardModuleUriResolver()
    {
    }

    /// <summary>A resolver for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public StandardModuleUriResolver(Configuration config)
    {
        _config = config;
    }

    /// <summary>Sets the configuration, unless it's set already.</summary>
    /// <param name="config">The configuration.</param>
    public void SetConfiguration(Configuration config) => _config ??= config;

    /// <inheritdoc/>
    public StreamSource[] Resolve(string? moduleUri, string? baseUri, string[] locations)
    {
        if (locations is null)
        {
            throw new ArgumentNullException(nameof(locations));
        }
        if (locations.Length > 0)
        {
            // One or more locations given: import modules from all these locations
            var moduleSources = new List<StreamSource>();
            foreach (var hint in locations)
            {
                var ss = ResolveLocationHint(baseUri, hint);
                if (ss?.Stream is not null)
                {
                    moduleSources.Add(ss);
                }
            }
            if (moduleSources.Count > 0)
            {
                return moduleSources.ToArray();
            }
        }

        if (_config is null)
        {
            throw new InvalidOperationException("No Configuration available in StandardModuleResolver");
        }
        var source = moduleUri is not null || baseUri is not null ? ResolveModuleUri(moduleUri, baseUri) : null;
        if (source is not null)
        {
            return [source];
        }
        throw new XPathException("Cannot locate module for namespace " + moduleUri)
            .WithErrorCode("XQST0059").AsStaticError();
    }

    /// <summary>Reads a module from its module namespace, as a URI of last resort.</summary>
    /// <param name="moduleUri">The module namespace.</param>
    /// <param name="baseUri">The base URI.</param>
    /// <returns>The source, or null if there's none.</returns>
    protected StreamSource? ResolveModuleUri(string? moduleUri, string? baseUri)
    {
        try
        {
            if (_config is not null)
            {
                var rr = new ResourceRequest
                {
                    Uri = moduleUri,
                    // This is a namespace of sorts, but for a module namespace it is also the URI
                    // of last resort; the DirectResourceResolver ignores namespaces, so say it isn't.
                    UriIsNamespace = false,
                    BaseUri = baseUri,
                    Nature = ResourceRequest.XQueryNature,
                };
                var source = rr.Resolve(_config.ResourceResolver, new DirectResourceResolver(_config));
                // The Java returns the source even when nothing could be read from it (the
                // DirectResourceResolver gives one with no stream), and reading the module then
                // fails with an I/O error that has no error code, instead of XQST0059
                // (SAXON-BUGS.md, 73). As for a location hint, the port takes only a source it
                // can read.
                if (source is StreamSource { Stream: null, Reader: null })
                {
                    return null;
                }
                if (source is not null)
                {
                    return ToStreamSource(source);
                }
            }
        }
        catch (XPathException)
        {
            // never mind
        }
        return null;
    }

    private static StreamSource ToStreamSource(Source src)
    {
        if (src is AugmentedSource augmented)
        {
            src = augmented.ContainedSource;
        }
        // The Java also converts a SAXSource; the port has none.
        return src as StreamSource ??
               throw new XPathException("Resource resolver returned non-StreamSource for XQuery module", "XQST0059")
                   .AsStaticError();
    }

    /// <summary>Reads a module from a location hint.</summary>
    /// <param name="baseUri">The base URI for a relative hint.</param>
    /// <param name="locationHint">The hint.</param>
    /// <returns>The source (whose stream is null if the module can't be read), or null.</returns>
    /// <exception cref="XPathException">The hint isn't a valid URI (<c>XQST0059</c>).</exception>
    protected StreamSource? ResolveLocationHint(string? baseUri, string locationHint)
    {
        var rr = new ResourceRequest
        {
            BaseUri = baseUri,
            RelativeUri = locationHint,
            Nature = ResourceRequest.XQueryNature,
        };
        try
        {
            rr.Uri = ResolveUri.MakeAbsolute(rr.RelativeUri, baseUri).ToString();
        }
        catch (FormatException err)
        {
            throw new XPathException("Cannot resolve relative URI " + rr.RelativeUri, err)
                .WithErrorCode("XQST0059").AsStaticError();
        }
        var src = rr.Resolve(_config!.ResourceResolver, new DirectResourceResolver(_config));
        return src is null ? null : ToStreamSource(src);
    }
}
