// Ported from net/sf/saxon/lib/DirectResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Resource;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The resolver of last resort: reads the resource at the requested URI itself, with
/// <see cref="ResourceLoader"/> (so only <c>file:</c> URIs, SECURITY.md).
/// </summary>
/// <remarks>
/// An XML resource is a <see cref="StreamSource"/>, which <c>doc()</c> parses, where the
/// Java gives a <c>SAXSource</c> with the configuration's parser. A URI whose protocol
/// <see cref="Configuration.ProtocolRestrictor"/> doesn't allow is refused.
/// </remarks>
internal class DirectResourceResolver(Configuration config) : IResourceResolver
{
    private readonly Configuration _config = config ?? throw new ArgumentNullException(nameof(config));

    /// <inheritdoc/>
    public Source? Resolve(ResourceRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (request.UriIsNamespace)
        {
            return null; // Saxon bug 5266
        }
        var uri = request.Uri!;
        var restrictor = _config.ProtocolRestrictor;
        if (!restrictor.AllowsAll)
        {
            JavaUri u;
            try
            {
                u = new JavaUri(uri);
            }
            catch (FormatException)
            {
                throw new XPathException("Unknown URI scheme requested " + uri);
            }
            if (!restrictor.Test(u))
            {
                throw new XPathException("URIs using protocol " + u.Scheme + " are not permitted");
            }
        }
        if (request.Nature == ResourceRequest.BinaryNature)
        {
            // Java: ResourceLoader.typedStreamSource, which gives a content type for network
            // resources; a file has none that matters here.
            try
            {
                return new StreamSource(ResourceLoader.UrlStream(_config, uri), uri);
            }
            catch (IOException e)
            {
                if (e.Message.Contains(uri))
                {
                    throw new XPathException("Cannot read binary resource ", e);
                }
                throw new XPathException("Cannot read " + uri, e);
            }
        }
        Stream? stream;
        try
        {
            stream = ResourceLoader.UrlStream(_config, uri);
        }
        catch (IOException)
        {
            stream = null; // carry on: what comes next may know what to do with it
        }
        if (request.Nature == ResourceRequest.TextNature)
        {
            return new StreamSource(stream, uri);
        }
        // Java: a SAXSource with the configuration's parser and the stream (null if it couldn't
        // be opened, when the parser tries the URI itself). Here doc() parses a StreamSource.
        return new StreamSource(stream, uri);
    }
}
