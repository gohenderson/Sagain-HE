// New in the port: the decoding that Saxon gets from Java's Charset.forName and its decoders,
// so that a text resource is read with the same characters, byte order marks and errors.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.Resource;

/// <summary>
/// Java's character sets, by Java's names, as .NET encodings that fail on bytes they can't
/// decode (Java's <c>CodingErrorAction.REPORT</c>) or put U+FFFD in their place
/// (<c>REPLACE</c>).
/// </summary>
/// <remarks>
/// The Unicode encodings and ISO-8859-1 and US-ASCII follow Java's names and aliases, and, as
/// in Java, <c>UTF-16</c> and <c>UTF-32</c> read a byte order mark (and take it away) and are
/// big-endian without one, while the others leave a byte order mark in the text. Any other
/// name is looked up as a .NET encoding name (with the Windows and ISO code pages), which
/// covers the common names Java also accepts.
/// </remarks>
internal static class JavaCharsets
{
    /// <summary>A reader of the stream in the named character set.</summary>
    /// <param name="stream">The bytes.</param>
    /// <param name="charsetName">Java's name for the character set.</param>
    /// <param name="fallback">Whether to put U+FFFD for bytes that can't be decoded, instead of failing.</param>
    /// <exception cref="ArgumentException">The character set isn't known.</exception>
    public static TextReader MakeReader(Stream stream, string charsetName, bool fallback)
    {
        var decoder = fallback ? DecoderFallback.ReplacementFallback : DecoderFallback.ExceptionFallback;
        var name = charsetName.ToUpperInvariant().Replace('_', '-');
        Encoding encoding;
        switch (name)
        {
            case "UTF-8":
            case "UTF8":
                encoding = new UTF8Encoding(false, !fallback);
                break;
            case "UTF-16":
            case "UTF16":
                return MakeBomReader(stream, decoder, 2);
            case "UTF-16BE":
            case "X-UTF-16BE":
            case "UNICODEBIGUNMARKED":
            case "ISO-10646-UCS-2":
                encoding = new UnicodeEncoding(true, false, !fallback);
                break;
            case "UTF-16LE":
            case "X-UTF-16LE":
            case "UNICODELITTLEUNMARKED":
                encoding = new UnicodeEncoding(false, false, !fallback);
                break;
            case "UTF-32":
            case "UTF32":
                return MakeBomReader(stream, decoder, 4);
            case "UTF-32BE":
            case "X-UTF-32BE":
                encoding = new UTF32Encoding(true, false, !fallback);
                break;
            case "UTF-32LE":
            case "X-UTF-32LE":
                encoding = new UTF32Encoding(false, false, !fallback);
                break;
            default:
                encoding = GetOtherEncoding(charsetName, decoder);
                break;
        }
        return new StreamReader(stream, encoding, false);
    }

    /// <summary>
    /// An encoding for writing in the named character set, which throws
    /// <see cref="EncoderFallbackException"/> for a character it can't represent.
    /// </summary>
    /// <param name="charsetName">Java's name for the character set.</param>
    /// <exception cref="ArgumentException">The character set isn't known.</exception>
    public static Encoding GetEncoding(string charsetName)
    {
        var name = (charsetName ?? throw new ArgumentNullException(nameof(charsetName))).ToUpperInvariant().Replace('_', '-');
        switch (name)
        {
            case "UTF-8":
            case "UTF8":
                return new UTF8Encoding(false, true);
            case "UTF-16":
            case "UTF16":
            case "UTF-16BE":
            case "X-UTF-16BE":
            case "UNICODEBIGUNMARKED":
            case "ISO-10646-UCS-2":
                return new UnicodeEncoding(true, false, true);
            case "UTF-16LE":
            case "X-UTF-16LE":
            case "UNICODELITTLEUNMARKED":
                return new UnicodeEncoding(false, false, true);
            case "UTF-32":
            case "UTF32":
            case "UTF-32BE":
            case "X-UTF-32BE":
                return new UTF32Encoding(true, false, true);
            case "UTF-32LE":
            case "X-UTF-32LE":
                return new UTF32Encoding(false, false, true);
            default:
                return GetOtherEncoding(charsetName, DecoderFallback.ExceptionFallback);
        }
    }

    /// <summary>Java's canonical name (<c>Charset.name()</c>) for an encoding.</summary>
    /// <param name="encoding">The encoding.</param>
    /// <returns>
    /// The name: Java writes the ISO, EUC and most other names in capitals, but
    /// <c>windows-125x</c>, <c>Shift_JIS</c> and <c>Big5</c> its own way; .NET's web names
    /// are in lower case.
    /// </returns>
    public static string JavaName(Encoding encoding)
    {
        var web = (encoding ?? throw new ArgumentNullException(nameof(encoding))).WebName;
        switch (web.ToLowerInvariant())
        {
            case "utf-16be":
            case "unicodefffe":
                return "UTF-16BE";
            case "utf-16":
                return "UTF-16LE";
            case "utf-32be":
                return "UTF-32BE";
            case "utf-32":
                return "UTF-32LE";
            case "shift_jis":
                return "Shift_JIS";
            case "big5":
                return "Big5";
            default:
                // .NET Framework writes Windows-1252
                return web.StartsWith("windows-", StringComparison.OrdinalIgnoreCase) || web.StartsWith("x-", StringComparison.OrdinalIgnoreCase)
                    ? web.ToLowerInvariant()
                    : web.ToUpperInvariant();
        }
    }

    /// <summary>
    /// Makes the Windows and ISO code pages (windows-1252, ISO-8859-2, Shift_JIS, ...) known to
    /// <see cref="Encoding.GetEncoding(string)"/>, so that <see cref="System.Xml.XmlReader"/>
    /// reads a document whose XML declaration names one, as Java's XML parser does.
    /// </summary>
    /// <remarks>
    /// .NET Framework has them already. On .NET 6 and later this registers
    /// <c>CodePagesEncodingProvider</c> for the whole process, once; registering it again would
    /// do nothing.
    /// </remarks>
    public static void RegisterCodePages()
    {
#if NET
        if (Interlocked.Exchange(ref _codePagesRegistered, 1) == 0)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
#endif
    }

#if NET
    private static int _codePagesRegistered;
#endif

    private static Encoding GetOtherEncoding(string name, DecoderFallback decoder)
    {
#if NET
        var e = CodePagesEncodingProvider.Instance.GetEncoding(name, EncoderFallback.ExceptionFallback, decoder);
        if (e is not null)
        {
            return e;
        }
#endif
        return Encoding.GetEncoding(name, EncoderFallback.ExceptionFallback, decoder);
    }

    // UTF-16 or UTF-32 that takes a byte order mark away and is big-endian without one.
    private static StreamReader MakeBomReader(Stream stream, DecoderFallback decoder, int width)
    {
        var start = ReadUpTo(stream, width);
        var bigEndian = true;
        var skip = 0;
        if (width == 2 && start.Length == 2)
        {
            if (start[0] == 0xFE && start[1] == 0xFF)
            {
                skip = 2;
            }
            else if (start[0] == 0xFF && start[1] == 0xFE)
            {
                bigEndian = false;
                skip = 2;
            }
        }
        else if (width == 4 && start.Length == 4)
        {
            if (start[0] == 0 && start[1] == 0 && start[2] == 0xFE && start[3] == 0xFF)
            {
                skip = 4;
            }
            else if (start[0] == 0xFF && start[1] == 0xFE && start[2] == 0 && start[3] == 0)
            {
                bigEndian = false;
                skip = 4;
            }
        }
        Encoding encoding = width == 2
            ? new UnicodeEncoding(bigEndian, false)
            : new UTF32Encoding(bigEndian, false);
        encoding = (Encoding)encoding.Clone();
        encoding.DecoderFallback = decoder;
        var rest = new PrefixedStream(start.AsSpan(skip).ToArray(), stream);
        return new StreamReader(rest, encoding, false);
    }

    /// <summary>Reads up to the given number of bytes (fewer at the end of the stream).</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="count">How many bytes.</param>
    public static byte[] ReadUpTo(Stream stream, int count)
    {
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = stream.Read(buffer, read, count - read);
            if (n <= 0)
            {
                break;
            }
            read += n;
        }
        return read == count ? buffer : buffer.AsSpan(0, read).ToArray();
    }
}

/// <summary>A stream that gives some bytes already read, and then the rest of another stream
/// (what Java gets with <c>mark</c> and <c>reset</c>).</summary>
internal sealed class PrefixedStream(byte[] prefix, Stream rest) : Stream
{
    private int _position;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_position < prefix.Length)
        {
            var n = Math.Min(count, prefix.Length - _position);
            Array.Copy(prefix, _position, buffer, offset, n);
            _position += n;
            return n;
        }
        return rest.Read(buffer, offset, count);
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            rest.Dispose();
        }
        base.Dispose(disposing);
    }
}
