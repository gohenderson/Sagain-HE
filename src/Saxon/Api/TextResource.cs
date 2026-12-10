// New in the port: a resource that is text, as SaxonCS's published API has it.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Api;

/// <summary>
/// A resource that is text: a string, or a reader or stream to read it from. As a document it
/// is parsed as XML; for <c>unparsed-text()</c> it is the text.
/// </summary>
public class TextResource : IResource
{
    private readonly string? _content;
    private readonly TextReader? _reader;
    private readonly Stream? _stream;
    private readonly Encoding? _encoding;

    /// <summary>A text resource holding a string.</summary>
    /// <param name="content">The text.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    public TextResource(string content, Uri? systemId)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        ResourceUri = systemId;
    }

    /// <summary>A text resource read from a reader.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    public TextResource(TextReader reader, Uri? systemId)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        ResourceUri = systemId;
    }

    /// <summary>A text resource read from a stream, in an encoding.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="encoding">The encoding, or null to detect it.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    public TextResource(Stream stream, Encoding? encoding, Uri? systemId)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _encoding = encoding;
        ResourceUri = systemId;
    }

    /// <summary>A text resource read from a stream, its encoding detected.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    public TextResource(Stream stream, Uri? systemId)
        : this(stream, null, systemId)
    {
    }

    /// <summary>A text resource read from a stream, in an encoding.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    /// <param name="encoding">The encoding, or null to detect it.</param>
    public TextResource(Stream stream, Uri? systemId, Encoding? encoding)
        : this(stream, encoding, systemId)
    {
    }

    /// <summary>The resource's URI, or null.</summary>
    public Uri? ResourceUri { get; }

    /// <summary><c>text/plain</c>.</summary>
    public string ContentType => "text/plain";

    /// <summary>The text, if the resource was made from a string; otherwise null.</summary>
    public string? Content => _content;

    /// <summary>The reader the resource was made from, or null.</summary>
    public TextReader? TextReader => _reader;

    /// <summary>The stream the resource was made from, or null.</summary>
    public Stream? InputStream => _stream;

    /// <summary>The encoding given for the stream, or null.</summary>
    internal Encoding? StreamEncoding => _encoding;

    /// <summary>Whether the resource was made from a reader.</summary>
#pragma warning disable IDE1006 // Named as in SaxonCS
    public bool hasReader() => _reader is not null;

    /// <summary>Whether the resource was made from a stream.</summary>
    public bool hasStream() => _stream is not null;
#pragma warning restore IDE1006

    /// <summary>The text, read from the reader or stream if need be (which can be done once).</summary>
    internal string ReadText()
    {
        if (_content is not null)
        {
            return _content;
        }
        using var reader = OpenReader(null);
        return reader.ReadToEnd();
    }

    /// <summary>A reader for the text: the supplied one, or one over the string or stream.</summary>
    internal TextReader OpenReader(string? requestedEncoding)
    {
        if (_reader is not null)
        {
            return _reader;
        }
        if (_stream is not null)
        {
            var enc = _encoding ?? (requestedEncoding is not null ? Encoding.GetEncoding(requestedEncoding) : null);
            return enc is null ? new StreamReader(_stream, true) : new StreamReader(_stream, enc);
        }
        return new StringReader(_content!);
    }

    /// <summary>The text, as an <c>xs:string</c>.</summary>
    public XdmItem GetXdmItem() => new XdmAtomicValue(ReadText());
}
