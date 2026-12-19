// Ported from net/sf/saxon/resource/DataURIScheme.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// Reads a <c>data:</c> URI (RFC 2397) as a resource: base64 content as binary, other content as
/// text. (Java <c>DataURIScheme</c>.)
/// </summary>
internal static class DataURIScheme
{
    /// <summary>Makes the resource that a <c>data:</c> URI holds.</summary>
    /// <param name="uri">The URI.</param>
    /// <returns>A <see cref="BinaryResource"/> for base64 content, otherwise an
    /// <see cref="UnparsedTextResource"/>.</returns>
    /// <exception cref="ArgumentException">The URI has no comma, or its base64 is invalid.</exception>
    internal static IResource Decode(JavaUri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        var path = Unescape(uri.SchemeSpecificPart ?? "");
        var comma = path.IndexOf(',');
        if (comma < 0)
        {
            throw new ArgumentException("Missing comma in data URI");
        }
        var header = path.Substring(0, comma);
        var content = path.Substring(comma + 1);
        var isBase64 = header.EndsWith(";base64", StringComparison.Ordinal);
        var contentType = header.Substring(0, isBase64 ? comma - 7 : comma);
        if (isBase64)
        {
            try
            {
                var octets = Base64BinaryValue.Decode(StringView.Tidy(content));
                var resource = new BinaryResource(uri.ToString(), contentType, octets);
                resource.Data = octets;
                return resource;
            }
            catch (XPathException e)
            {
                throw new ArgumentException(e.Message);
            }
        }
        var encoding = GetEncoding(contentType) ?? "US-ASCII";
        var utf8content = Encoding.UTF8.GetBytes(content);
        var details = new AbstractResourceCollection.InputDetails
        {
            ResourceUri = uri.ToString(),
            ContentType = GetMediaType(contentType),
            Encoding = encoding,
            BinaryContent = utf8content,
            OnError = URIQueryParameters.OnErrorFail,
            ParseOptions = new ParseOptions(),
        };
        return UnparsedTextResource.Factory(null, details);
    }

    // java.net.URI.getSchemeSpecificPart(): the part decoded.
    private static string Unescape(string s) => JavaUri.Decode(s) ?? s;

    private static string GetMediaType(string contentType)
    {
        var semicolon = contentType.IndexOf(';');
        return semicolon < 0 ? contentType : contentType.Substring(0, semicolon);
    }

    private static string? GetEncoding(string contentType)
    {
        foreach (var part in contentType.Split(';'))
        {
            if (part.StartsWith("charset=", StringComparison.Ordinal))
            {
                return part.Substring(8);
            }
        }
        return null;
    }
}
