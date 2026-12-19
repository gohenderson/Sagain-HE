// Ported from net/sf/saxon/query/QueryReader.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Resource;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// Reads the text of a query from a stream, working out its encoding from a byte order mark,
/// the pattern of zero bytes, or the encoding declaration in the query prolog.
/// </summary>
/// <remarks>
/// The Java marks and resets the stream to look at its first 100 bytes; the port reads the
/// whole stream into memory first. As in the Java (whose <c>InputStreamReader</c> replaces
/// bytes it can't decode), bytes that can't be decoded become U+FFFD.
/// </remarks>
internal static class QueryReader
{
    /// <summary>Reads the text of a query from a stream source.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="ss">The source: a stream, a reader, or a system ID to read from.</param>
    /// <param name="charChecker">Which characters are allowed.</param>
    /// <returns>The query text.</returns>
    /// <exception cref="XPathException">The query can't be read or decoded.</exception>
    public static string ReadSourceQuery(Configuration config, StreamSource ss, Func<int, bool> charChecker)
    {
        if (ss is null)
        {
            throw new ArgumentNullException(nameof(ss));
        }
        if (ss.Stream is not null)
        {
            return ReadInputStream(ss.Stream, null, charChecker);
        }
        if (ss.Reader is not null)
        {
            return ReadQueryFromReader(ss.Reader, charChecker);
        }
        if (ss.SystemId is not null)
        {
            try
            {
                var stream = ResourceLoader.UrlStream(config, ss.SystemId);
                return ReadInputStream(stream, null, charChecker);
            }
            catch (IOException e)
            {
                throw new XPathException("I/O Error reading input stream from " + ss.SystemId, e);
            }
        }
        throw new XPathException("Module URI Resolver must supply either an InputStream or a Reader");
    }

    /// <summary>Works out the encoding of a query from its first 100 bytes.</summary>
    /// <param name="start">The first bytes of the query.</param>
    /// <param name="read">How many bytes there are.</param>
    /// <returns>Java's name for the encoding.</returns>
    /// <exception cref="XPathException">The query is empty, or its encoding declaration can't be read.</exception>
    public static string ReadEncoding(byte[] start, int read)
    {
        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }
        if (read <= 0)
        {
            throw new XPathException("Query source file is empty");
        }
        return InferEncoding(start, read);
    }

    /// <summary>Reads a query from a stream in an encoding, or the encoding it declares.</summary>
    /// <param name="stream">The bytes; the stream is closed at the end.</param>
    /// <param name="encoding">Java's name for the encoding, or null to work it out.</param>
    /// <param name="nameChecker">Which characters are allowed.</param>
    /// <returns>The query text.</returns>
    /// <exception cref="XPathException">The query can't be read (<c>XQST0087</c> for an unknown encoding).</exception>
    public static string ReadInputStream(Stream stream, string? encoding, Func<int, bool> nameChecker)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        byte[] bytes;
        try
        {
            using (stream)
            {
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                bytes = buffer.ToArray();
            }
        }
        catch (IOException e)
        {
            throw new XPathException("Failed to read query source file", e);
        }
        if (encoding is null)
        {
            var start = new byte[100];
            var read = Math.Min(100, bytes.Length);
            Array.Copy(bytes, start, read);
            encoding = ReadEncoding(start, read);
        }
        TextReader reader;
        try
        {
            reader = JavaCharsets.MakeReader(new MemoryStream(bytes), encoding, true);
        }
        catch (ArgumentException encErr)
        {
            throw new XPathException("Unknown encoding " + Err.Wrap(encoding), encErr).WithErrorCode("XQST0087");
        }
        return ReadQueryFromReader(reader, nameChecker);
    }

    private static string ReadQueryFromReader(TextReader reader, Func<int, bool> charChecker)
    {
        try
        {
            var content = new UnicodeBuilder();
            UnparsedTextFunction.ReadFile(charChecker, reader, false, content);
            return content.ToString();
        }
        catch (XPathException err)
        {
            err.SetErrorCode("XPST0003");
            err.IsStaticError = true;
            throw;
        }
        catch (IOException ioErr)
        {
            throw new XPathException("Failed to read supplied query file", ioErr);
        }
    }

    private static string InferEncoding(byte[] start, int read)
    {
        if (read >= 2)
        {
            if (start[0] == 0xFE && start[1] == 0xFF)
            {
                return "UTF-16";
            }
            if (start[0] == 0xFF && start[1] == 0xFE)
            {
                return "UTF-16LE";
            }
        }
        if (read >= 3 && start[0] == 0xEF && start[1] == 0xBB && start[2] == 0xBF)
        {
            return "UTF-8";
        }

        // Try to handle a UTF-16 file with no BOM
        if (read >= 8 && start[0] == 0 && start[2] == 0 && start[4] == 0 && start[6] == 0)
        {
            return "UTF-16";
        }
        if (read >= 8 && start[1] == 0 && start[3] == 0 && start[5] == 0 && start[7] == 0)
        {
            return "UTF-16LE";
        }

        // In all other cases, assume an encoding that has ISO646 as a subset. Syntax errors
        // don't matter here: they're reported later.
        var i = 0;
        var tok = ReadToken(start, i, read);
        if (Whitespace.Trim(tok) == "xquery")
        {
            i += tok.Length;
        }
        else
        {
            return "UTF-8";
        }
        tok = ReadToken(start, i, read);
        if (Whitespace.Trim(tok) == "encoding")
        {
            // "version" can be omitted in XQuery 3.0
            i += tok.Length;
        }
        else
        {
            if (Whitespace.Trim(tok) == "version")
            {
                i += tok.Length;
            }
            else
            {
                return "UTF-8";
            }
            tok = ReadToken(start, i, read);
            i += tok.Length;
            tok = ReadToken(start, i, read);
            if (Whitespace.Trim(tok) == "encoding")
            {
                i += tok.Length;
            }
            else
            {
                return "UTF-8";
            }
        }
        tok = Whitespace.Trim(ReadToken(start, i, read));
        if (tok.StartsWith("\"", StringComparison.Ordinal) && tok.EndsWith("\"", StringComparison.Ordinal) && tok.Length > 2)
        {
            return tok.Substring(1, tok.Length - 2);
        }
        if (tok.StartsWith("'", StringComparison.Ordinal) && tok.EndsWith("'", StringComparison.Ordinal) && tok.Length > 2)
        {
            return tok.Substring(1, tok.Length - 2);
        }
        throw new XPathException("Unrecognized encoding " + Err.Wrap(tok) + " in query prolog");
    }

    // A token for reading the encoding declaration: characters delimited by whitespace, or by
    // single or double quotes (which are part of the token).
    private static string ReadToken(byte[] input, int i, int len)
    {
        const string white = " \n\r\t";
        var p = i;
        while (p < len && white.IndexOf((char)input[p]) >= 0)
        {
            p++;
        }
        if (input[p] == '"')
        {
            p++;
            while (p < len && input[p] != '"')
            {
                p++;
            }
        }
        else if (input[p] == '\'')
        {
            p++;
            while (p < len && input[p] != '\'')
            {
                p++;
            }
        }
        else
        {
            while (p < len && white.IndexOf((char)input[p]) < 0)
            {
                p++;
            }
        }
        if (p >= len)
        {
            return FromAscii(input, i, len - i);
        }
        var sb = new StringBuilder(p - i + 1);
        for (var c = i; c <= p; c++)
        {
            sb.Append((char)input[c]);
        }
        return sb.ToString();
    }

    /// <summary>Decodes ASCII bytes (Java <c>fromAsciiByteArray</c>).</summary>
    private static string FromAscii(byte[] input, int start, int length)
    {
        var sb = new StringBuilder(length);
        for (var c = start; c < start + length; c++)
        {
            sb.Append((char)input[c]);
        }
        return sb.ToString();
    }
}
