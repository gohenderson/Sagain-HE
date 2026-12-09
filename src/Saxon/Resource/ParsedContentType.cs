// Ported from net/sf/saxon/resource/ParsedContentType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Resource;

/// <summary>
/// A content type (such as <c>text/xml; charset=utf-8</c>) taken apart: whether it is an XML
/// media type, and its character set. (Java <c>ParsedContentType</c>.)
/// </summary>
public class ParsedContentType
{
    /// <summary>Parses a content type.</summary>
    /// <param name="contentType">The content type.</param>
    public ParsedContentType(string contentType)
    {
        if (contentType is null)
        {
            throw new ArgumentNullException(nameof(contentType));
        }
        var pos = contentType.IndexOf(';');
        var mediaType = pos >= 0 ? contentType.Substring(0, pos) : contentType;
        mediaType = mediaType.Trim();
        IsXmlMediaType = (mediaType.StartsWith("application/", StringComparison.Ordinal) || mediaType.StartsWith("text/", StringComparison.Ordinal)) &&
                         (mediaType.EndsWith("/xml", StringComparison.Ordinal) || mediaType.EndsWith("+xml", StringComparison.Ordinal));
        var charset = "";
        pos = contentType.ToLowerInvariant().IndexOf("charset", StringComparison.Ordinal);
        if (pos >= 0)
        {
            pos = contentType.IndexOf('=', pos + 7);
            if (pos >= 0)
            {
                charset = contentType.Substring(pos + 1);
            }
            if ((pos = charset.IndexOf(';')) > 0)
            {
                charset = charset.Substring(0, pos);
            }
            if ((pos = charset.IndexOf('(')) > 0)
            {
                charset = charset.Substring(0, pos);
            }
            if ((pos = charset.IndexOf('"')) > 0)
            {
                charset = charset.Substring(pos + 1, charset.IndexOf('"', pos + 2) - (pos + 1));
            }
            Encoding = charset.Trim();
        }
    }

    /// <summary>Whether the media type is an XML one (<c>application/</c> or <c>text/</c>, ending
    /// <c>/xml</c> or <c>+xml</c>).</summary>
    public bool IsXmlMediaType { get; }

    /// <summary>The character set, or null if none is given.</summary>
    public string? Encoding { get; }
}
