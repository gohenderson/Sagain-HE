// New in the port: the XQuery module resolver of SaxonCS's published API, a delegate where the
// Java has the lib.ModuleURIResolver interface (IModuleUriResolver).
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>Finds the source of the XQuery library modules for a module namespace URI.</summary>
/// <param name="moduleUri">The module's namespace URI.</param>
/// <param name="baseUri">The base URI of the importing module, or null.</param>
/// <param name="locationHints">The location hints in the import, made absolute.</param>
/// <returns>The modules' sources, or null to leave the import to the standard resolver.</returns>
public delegate TextResource[]? XQueryResolver(string moduleUri, Uri? baseUri, Uri[] locationHints);

/// <summary>An <see cref="IModuleUriResolver"/> that calls an <see cref="XQueryResolver"/>.</summary>
internal sealed class XQueryResolverWrapper(XQueryResolver resolver) : IModuleUriResolver
{
    public XQueryResolver Resolver { get; } = resolver ?? throw new ArgumentNullException(nameof(resolver));

    public StreamSource[]? Resolve(string? moduleUri, string? baseUri, string[] locations)
    {
        Uri? @base = null;
        if (baseUri is not null)
        {
            Uri.TryCreate(baseUri, UriKind.RelativeOrAbsolute, out @base);
        }
        var hints = new List<Uri>();
        foreach (var location in locations)
        {
            try
            {
                hints.Add(@base is { IsAbsoluteUri: true } ? new Uri(@base, location) : new Uri(location, UriKind.RelativeOrAbsolute));
            }
            catch (UriFormatException e)
            {
                throw new XPathException("Invalid location hint " + location + ": " + e.Message, "XQST0059");
            }
        }
        var resources = Resolver(moduleUri ?? "", @base, [.. hints]);
        if (resources is null)
        {
            return null;
        }
        var sources = new List<StreamSource>();
        foreach (var r in resources)
        {
            sources.Add(r.InputStream is { } s && r.StreamEncoding is null
                ? new StreamSource(s, r.ResourceUri?.ToString())
                : new StreamSource(r.OpenReader(null), r.ResourceUri?.ToString()));
        }
        return [.. sources];
    }
}
