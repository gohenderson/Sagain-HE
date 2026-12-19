// Ported from net/sf/saxon/resource/EncodingDetector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Lib;

namespace Sagain.Resource;

/// <summary>Infers the encoding of a text resource from its first bytes.</summary>
internal static class EncodingDetector
{
    /// <summary>
    /// Infers the encoding from the first 100 bytes of a stream: a byte order mark, an XML
    /// declaration's encoding, or zero bytes that show UTF-16.
    /// </summary>
    /// <param name="stream">The stream; it's read, so use the stream returned in <paramref name="rest"/>.</param>
    /// <param name="defaultEncoding">The encoding to give when nothing shows another.</param>
    /// <param name="logger">Where to explain the decision, or null.</param>
    /// <param name="rest">The whole stream again, from the start (Java's <c>mark</c> and <c>reset</c>).</param>
    /// <exception cref="IOException">The stream can't be read.</exception>
    public static string InferStreamEncoding(Stream stream, string defaultEncoding, Logger? logger, out Stream rest)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        var start = JavaCharsets.ReadUpTo(stream, 100);
        rest = new PrefixedStream(start, stream);
        return InferEncoding(start, defaultEncoding, logger);
    }

    private static string InferEncoding(byte[] read, string defaultEncoding, Logger? logger)
    {
        // The Java reads into a buffer of 100 bytes and then looks at bytes past those read,
        // which are zero; so does the port.
        var start = new byte[Math.Max(100, read.Length)];
        Array.Copy(read, start, read.Length);
        var n = read.Length;
        var debug = logger is not null;
        if (n >= 2)
        {
            if (start[0] == 0xFE && start[1] == 0xFF)
            {
                if (debug)
                {
                    logger!.LogInfo("unparsed-text(): found UTF-16 byte order mark");
                }
                return "UTF-16";
            }
            else if (start[0] == 0xFF && start[1] == 0xFE)
            {
                if (debug)
                {
                    logger!.LogInfo("unparsed-text(): found UTF-16LE byte order mark");
                }
                return "UTF-16LE";
            }
        }
        if (n >= 3 && start[0] == 0xEF && start[1] == 0xBB && start[2] == 0xBF)
        {
            if (debug)
            {
                logger!.LogInfo("unparsed-text(): found UTF-8 byte order mark");
            }
            return "UTF-8";
        }
        if (n >= 4)
        {
            if (start[0] == '<' && start[1] == '?' && start[2] == 'x' && start[3] == 'm' && start[4] == 'l')
            {
                if (debug)
                {
                    logger!.LogInfo("unparsed-text(): found XML declaration");
                }
                var sb = new StringBuilder(n);
                for (var b = 0; b < n; b++)
                {
                    // Java's (char) of a signed byte: bytes from 0x80 become U+FF80 to U+FFFF
                    sb.Append((char)(sbyte)start[b]);
                }
                var p = sb.ToString();
                var v = p.IndexOf("encoding", StringComparison.Ordinal);
                if (v >= 0)
                {
                    v += 8;
                    while (v < p.Length && " \n\r\t=\"'".IndexOf(p[v]) >= 0)
                    {
                        v++;
                    }
                    sb.Length = 0;
                    while (v < p.Length && p[v] != '"' && p[v] != '\'')
                    {
                        sb.Append(p[v++]);
                    }
                    if (debug)
                    {
                        logger!.LogInfo("unparsed-text(): encoding in XML declaration = " + sb);
                    }
                    return sb.ToString();
                }
                if (debug)
                {
                    logger!.LogInfo("unparsed-text(): no encoding found in XML declaration");
                }
            }
        }
        // Java bug not kept: the Java tests for zero bytes only when fewer than four bytes were
        // read (and then looks at bytes that weren't), so a UTF-16 file without a byte order
        // mark is read as UTF-8, and a file of one zero byte as UTF-16 (SAXON-BUGS.md 57).
        // The port tests them whenever there are at least eight bytes.
        if (n >= 8 && start[0] == 0 && start[2] == 0 && start[4] == 0 && start[6] == 0)
        {
            if (debug)
            {
                logger!.LogInfo("unparsed-text(): even-numbered bytes are zero, inferring UTF-16");
            }
            return "UTF-16";
        }
        else if (n >= 8 && start[1] == 0 && start[3] == 0 && start[5] == 0 && start[7] == 0)
        {
            if (debug)
            {
                logger!.LogInfo("unparsed-text(): odd-numbered bytes are zero, inferring UTF-16LE");
            }
            return "UTF-16LE";
        }
        if (debug)
        {
            logger!.LogInfo("unparsed-text(): assuming fallback encoding (UTF-8)");
        }
        return defaultEncoding;
    }
}
