// Ported from net/sf/saxon/lib/DirectResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Resource;
using Saxon.Trans;

namespace Saxon.Lib;

/// <summary>
/// The resolver of last resort: reads the resource at the requested URI itself, with
/// <see cref="ResourceLoader"/> (so only <c>file:</c> URIs, SECURITY.md).
/// </summary>
/// <remarks>
/// Text and binary resources are ported; an XML resource (a <c>SAXSource</c> with the
/// configuration's parser in the Java) waits for <c>doc()</c>. Java's protocol restrictor
/// (<c>Feature.ALLOWED_PROTOCOLS</c>, "all" by default) isn't ported: <see cref="ResourceLoader"/>
/// reads <c>file:</c> URIs only.
/// </remarks>
public class DirectResourceResolver(Configuration config) : IResourceResolver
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
        stream?.Dispose();
        throw new NotSupportedException("Reading an XML resource (doc() and its parsers) isn't ported yet");
    }
}
