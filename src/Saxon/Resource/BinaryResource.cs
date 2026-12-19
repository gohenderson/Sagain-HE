// Ported from net/sf/saxon/resource/BinaryResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// A resource read as bytes: its item is an <c>xs:base64Binary</c> value. (Java
/// <c>BinaryResource</c>.)
/// </summary>
/// <remarks>
/// The Java reads a resource it doesn't yet hold through a <c>URLConnection</c>; the port reads
/// <c>file:</c> URIs only (<see cref="ResourceLoader"/>).
/// </remarks>
internal class BinaryResource : IResource
{
    private readonly string? _href;
    private readonly string? _contentType;

    /// <summary>Makes binary resources (the <see cref="ResourceFactory"/>).</summary>
    public static readonly ResourceFactory Factory = (context, details) => new BinaryResource(details);

    /// <summary>Makes a resource from its details.</summary>
    /// <param name="in">The details.</param>
    public BinaryResource(AbstractResourceCollection.InputDetails @in)
    {
        if (@in is null)
        {
            throw new ArgumentNullException(nameof(@in));
        }
        _contentType = @in.ContentType;
        _href = @in.ResourceUri;
        Data = @in.BinaryContent;
    }

    /// <summary>Makes a resource holding bytes.</summary>
    /// <param name="href">The URI.</param>
    /// <param name="contentType">The media type.</param>
    /// <param name="content">The bytes.</param>
    public BinaryResource(string? href, string? contentType, byte[]? content)
    {
        _contentType = contentType;
        _href = href;
        Data = content;
    }

    /// <summary>Encodes a string in a named encoding, failing on characters it can't represent.</summary>
    /// <param name="s">The string.</param>
    /// <param name="encoding">Java's name for the encoding.</param>
    /// <exception cref="XPathException">The encoding isn't supported, or can't represent the string.</exception>
    public static byte[] Encode(string s, string encoding)
    {
        Encoding encoder;
        try
        {
            encoder = JavaCharsets.GetEncoding(encoding);
        }
        catch (ArgumentException)
        {
            throw new XPathException("Unsupported encoding " + encoding);
        }
        try
        {
            return encoder.GetBytes(s);
        }
        catch (EncoderFallbackException e)
        {
            throw new XPathException("Unmappable input in encoding:" + e.Message);
        }
    }

    /// <summary>Decodes bytes in a named encoding, failing on bytes that aren't valid.</summary>
    /// <param name="value">The bytes.</param>
    /// <param name="encoding">Java's name for the encoding.</param>
    /// <exception cref="XPathException">The encoding isn't supported, or the bytes aren't valid in it.</exception>
    public static string Decode(byte[] value, string encoding) =>
        Decode(value ?? throw new ArgumentNullException(nameof(value)), 0, value.Length, encoding);

    /// <summary>Decodes some bytes in a named encoding, failing on bytes that aren't valid.</summary>
    /// <param name="value">The bytes.</param>
    /// <param name="offset">Where to start.</param>
    /// <param name="len">How many bytes.</param>
    /// <param name="encoding">Java's name for the encoding.</param>
    /// <exception cref="XPathException">The encoding isn't supported, or the bytes aren't valid in it.</exception>
    public static string Decode(byte[] value, int offset, int len, string encoding)
    {
        Encoding decoder;
        try
        {
            decoder = JavaCharsets.GetEncoding(encoding);
        }
        catch (ArgumentException)
        {
            throw new XPathException("Unsupported encoding " + encoding);
        }
        try
        {
            return decoder.GetString(value, offset, len);
        }
        catch (DecoderFallbackException)
        {
            throw new XPathException("Malformed input found when decoding binary resource");
        }
    }

    /// <summary>The bytes, if read.</summary>
#pragma warning disable CA1819 // A byte array, as in the Java
    public byte[]? Data { get; set; }
#pragma warning restore CA1819

    /// <inheritdoc/>
    public string? ResourceUri => _href;

    /// <summary>Reads all of a stream.</summary>
    /// <param name="in">The stream.</param>
    /// <param name="path">The resource's path or URI, for the message.</param>
    /// <exception cref="XPathException">The stream can't be read.</exception>
    public static byte[] ReadBinaryFromStream(Stream @in, string? path)
    {
        if (@in is null)
        {
            throw new ArgumentNullException(nameof(@in));
        }
        try
        {
            using var buffer = new MemoryStream();
            @in.CopyTo(buffer, 16384);
            return buffer.ToArray();
        }
        catch (IOException e)
        {
            throw new XPathException("Failed to read: " + path + " " + e);
        }
    }

    /// <inheritdoc/>
    public IItem? GetItem()
    {
        if (Data is not null)
        {
            return new Base64BinaryValue(Data);
        }
        try
        {
            using var stream = ResourceLoader.UrlStream(null, _href ?? throw new IOException("The resource has no URI"));
            Data = ReadBinaryFromStream(stream, _href);
            return new Base64BinaryValue(Data);
        }
        catch (IOException e)
        {
            throw new XPathException(e.Message, e);
        }
    }

    /// <inheritdoc/>
    public string? ContentType => _contentType;
}
