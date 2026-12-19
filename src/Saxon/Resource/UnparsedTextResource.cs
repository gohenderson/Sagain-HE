// Ported from net/sf/saxon/resource/UnparsedTextResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// A resource read as text: its item is a string. (Java <c>UnparsedTextResource</c>.)
/// </summary>
internal class UnparsedTextResource : IResource
{
    private readonly Configuration? _config;
    private readonly string? _contentType;
    private readonly string? _href;
    private string? _unparsedText;

    private UnparsedTextResource(IXPathContext? context, AbstractResourceCollection.InputDetails details)
    {
        _config = context?.Configuration;
        _href = details.ResourceUri;
        _contentType = details.ContentType;
        Encoding = details.Encoding;
        if (details.CharacterContent is not null)
        {
            _unparsedText = details.CharacterContent;
        }
        else if (details.BinaryContent is not null)
        {
            if (details.Encoding is null)
            {
                using var ms = new MemoryStream(details.BinaryContent);
                details.Encoding = EncodingDetector.InferStreamEncoding(ms, "UTF-8", null, out _);
            }
            _unparsedText = MakeString(details.BinaryContent, details.Encoding);
        }
    }

    /// <summary>Makes a resource holding text.</summary>
    /// <param name="uri">The URI.</param>
    /// <param name="content">The text.</param>
    public UnparsedTextResource(string? uri, string content)
    {
        _config = null;
        _href = uri;
        _unparsedText = content;
    }

    // Java's new String(bytes, encoding): bytes that can't be decoded become U+FFFD.
    private static string MakeString(byte[] bytes, string encoding)
    {
        try
        {
            using var reader = JavaCharsets.MakeReader(new MemoryStream(bytes), encoding, true);
            return reader.ReadToEnd();
        }
        catch (ArgumentException e)
        {
            throw new XPathException(e.Message, e);
        }
    }

    /// <summary>Makes text resources (the <see cref="ResourceFactory"/>).</summary>
    public static readonly ResourceFactory Factory = (context, details) => new UnparsedTextResource(context, details);

    /// <inheritdoc/>
    public string? ResourceUri => _href;

    /// <summary>The encoding, if known (the one given; not the one detected).</summary>
    public string? Encoding { get; }

    /// <summary>The text, reading the resource if it isn't yet held.</summary>
    /// <exception cref="XPathException">It can't be read.</exception>
    public string GetContent()
    {
        if (_unparsedText is null)
        {
            try
            {
                var stream = ResourceLoader.UrlStream(_config, _href ?? throw new IOException("The resource has no URI"));
                var enc = Encoding;
                if (enc is null)
                {
                    enc = EncodingDetector.InferStreamEncoding(stream, "UTF-8", null, out stream);
                }
                _unparsedText = CatalogCollection.MakeStringFromStream(stream, enc);
            }
            catch (IOException e)
            {
                throw new XPathException(e.Message, e);
            }
        }
        return _unparsedText;
    }

    /// <inheritdoc/>
    public IItem? GetItem() => new StringValue(GetContent());

    /// <inheritdoc/>
    public string? ContentType => _contentType ?? "text/plain";
}
