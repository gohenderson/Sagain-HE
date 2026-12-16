// Ported from net/sf/saxon/functions/UnparsedTextFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Resource;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>What <c>unparsed-text()</c>, <c>unparsed-text-lines()</c> and <c>unparsed-text-available()</c> share.</summary>
/// <remarks>
/// Java's <c>Feature.STABLE_UNPARSED_TEXT</c> (false by default), which caches each text for
/// the rest of the transformation, isn't ported: a text is read each time it's asked for, as
/// in Saxon by default.
/// </remarks>
internal abstract class UnparsedTextFunction : SystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        // The text isn't stable (Feature.STABLE_UNPARSED_TEXT is false), so a call can't be
        // treated as making no new nodes, which would let it be moved or shared.
        base.GetSpecialProperties(arguments) & ~StaticProperty.NoNodesNewlyCreated;

    /// <summary>Reads a text resource into a builder, checking that each character is allowed in XML.</summary>
    /// <param name="absoluteUri">The resource's absolute URI.</param>
    /// <param name="encoding">The encoding asked for, or null to infer it.</param>
    /// <param name="output">Where the text goes.</param>
    /// <param name="fallback">Whether characters that can't be decoded or aren't allowed become U+FFFD.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">It can't be read (FOUT1170), decoded (FOUT1200), or has a
    /// character that isn't allowed, or the encoding isn't known (FOUT1190).</exception>
    public static void ReadFile(string absoluteUri, string? encoding, IUniStringConsumer output, bool fallback,
        IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var config = context.Configuration;
        var checker = config.ValidCharacterChecker;
        TextReader? reader;
        try
        {
            reader = context.Controller!.UnparsedTextUriResolver.Resolve(absoluteUri, encoding, config, fallback);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithErrorCode("FOUT1170")))
        {
            throw;
        }
        if (reader is null)
        {
            var request = new ResourceRequest { Uri = absoluteUri, Nature = ResourceRequest.TextNature };
            var src = request.Resolve(config.ResourceResolver, new DirectResourceResolver(config));
            if (src is StreamSource ss)
            {
                reader = StandardUnparsedTextResolver.GetReaderFromStreamSource(ss, encoding, config, false, false);
            }
            else
            {
                throw new XPathException("unparsed-text(): resolver returned non-StreamSource");
            }
        }
        try
        {
            ReadFile(checker, reader, fallback, output);
        }
        catch (UnsupportedEncodingException encErr)
        {
            throw new XPathException("Unknown encoding " + Err.Wrap(encoding), encErr).WithErrorCode("FOUT1190");
        }
        catch (Exception ioErr) when (ioErr is IOException or DecoderFallbackException)
        {
            throw HandleIOError(absoluteUri, ioErr);
        }
    }

    /// <summary>
    /// Resolves the URI against the base, and checks it has no fragment and its escapes are
    /// well-formed UTF-8.
    /// </summary>
    /// <param name="href">The URI as given.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">It can't be resolved, or has a fragment (FOUT1170).</exception>
    public static string GetAbsoluteUri(string href, string? baseUri, IXPathContext context)
    {
        JavaUri absoluteUri;
        try
        {
            absoluteUri = ResolveUri.MakeAbsolute(href, baseUri);
        }
        catch (FormatException err)
        {
            // Java: the URISyntaxException's reason and input, which make its message
            throw new XPathException(err.Message, err).WithErrorCode("FOUT1170");
        }
        if (absoluteUri.DecodedFragment is not null)
        {
            throw new XPathException("URI for unparsed-text() must not contain a fragment identifier", "FOUT1170");
        }
        var s = absoluteUri.ToString();
        EncodeForUri.CheckPercentEncoding(s);
        return s;
    }

    /// <summary>The error for a failure to read a resource: FOUT1200 for bytes that can't be decoded, otherwise FOUT1170.</summary>
    /// <param name="absoluteUri">The resource's URI, or null.</param>
    /// <param name="ioErr">The failure.</param>
    public static XPathException HandleIOError(string? absoluteUri, Exception ioErr)
    {
        if (ioErr is null)
        {
            throw new ArgumentNullException(nameof(ioErr));
        }
        var message = "Failed to read input file";
        if (absoluteUri is not null && ioErr.Message != absoluteUri)
        {
            message += ' ' + absoluteUri;
        }
        message += " (" + JavaExceptionName(ioErr) + ')';
        return new XPathException(message, ioErr).WithErrorCode(GetErrorCode(ioErr));
    }

    /// <summary>FOUT1200 for bytes that can't be decoded (Java's <c>CharacterCodingException</c>), otherwise FOUT1170.</summary>
    /// <param name="ioErr">The failure.</param>
    public static string GetErrorCode(Exception ioErr) => ioErr is DecoderFallbackException ? "FOUT1200" : "FOUT1170";

    // The Java class name Saxon puts in the message, for the .NET exceptions that stand for them.
    private static string JavaExceptionName(Exception e) => e switch
    {
        DecoderFallbackException => "java.nio.charset.MalformedInputException",
        FileNotFoundException or DirectoryNotFoundException => "java.io.FileNotFoundException",
        UnsupportedEncodingException => "java.io.UnsupportedEncodingException",
        IOException => "java.io.IOException",
        _ => e.GetType().FullName!,
    };

    /// <summary>
    /// Reads all the text from a reader into a builder, dropping a byte order mark at the
    /// start, and checking that each character is allowed in XML.
    /// </summary>
    /// <param name="checker">Which characters are allowed.</param>
    /// <param name="reader">The text; it's closed at the end.</param>
    /// <param name="fallback">Whether a character that isn't allowed becomes U+FFFD.</param>
    /// <param name="output">Where the text goes.</param>
    /// <exception cref="XPathException">A character isn't allowed (FOUT1190).</exception>
    /// <exception cref="IOException">The text can't be read.</exception>
    /// <exception cref="DecoderFallbackException">The bytes can't be decoded.</exception>
    public static void ReadFile(Func<int, bool> checker, TextReader reader, bool fallback, IUniStringConsumer output)
    {
        if (checker is null)
        {
            throw new ArgumentNullException(nameof(checker));
        }
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        using (reader)
        {
            var buffer = new char[2048];
            var first = true;
            var line = 1;
            var column = 1;
            while (true)
            {
                var actual = reader.Read(buffer, 0, buffer.Length);
                if (actual <= 0)
                {
                    break;
                }
                for (var c = 0; c < actual;)
                {
                    int ch32 = buffer[c++];
                    if (ch32 == '\n')
                    {
                        line++;
                        column = 0;
                    }
                    column++;
                    if (char.IsHighSurrogate((char)ch32))
                    {
                        if (c == actual)
                        {
                            // A pair split between two reads (Saxon bug 3785, test case
                            // fn-unparsed-text-055)
                            var buffer2 = new char[2048];
                            var actual2 = Math.Max(0, reader.Read(buffer2, 0, 2048));
                            var buffer3 = new char[actual + actual2];
                            Array.Copy(buffer, 0, buffer3, 0, actual);
                            Array.Copy(buffer2, 0, buffer3, actual, actual2);
                            buffer = buffer3;
                            actual += actual2;
                        }
                        if (c < actual && char.IsLowSurrogate(buffer[c]))
                        {
                            ch32 = char.ConvertToUtf32((char)ch32, buffer[c++]);
                        }
                    }
                    if (!checker(ch32))
                    {
                        if (fallback)
                        {
                            buffer[c - 1] = '�';
                        }
                        else
                        {
                            throw new XPathException("The text file contains a character that is illegal in XML (line=" +
                                line.ToString(CultureInfo.InvariantCulture) + " column=" +
                                column.ToString(CultureInfo.InvariantCulture) + " value=hex " +
                                ch32.ToString("x", CultureInfo.InvariantCulture) + ')')
                                .WithErrorCode("FOUT1190");
                        }
                    }
                }
                var start = 0;
                if (first)
                {
                    if (buffer[0] == '﻿')
                    {
                        start = 1;
                        actual--;
                    }
                    first = false;
                }
                output.Accept(StringTool.FromCharSequence(new string(buffer, start, actual)));
                if (buffer.Length != 2048)
                {
                    buffer = new char[2048];
                }
            }
        }
    }

    /// <summary>
    /// The code points of a text, read as they're wanted, each checked; the reader is closed
    /// at the end.
    /// </summary>
    /// <param name="checker">Which characters are allowed.</param>
    /// <param name="reader">The text.</param>
    /// <exception cref="XPathException">While reading: the text can't be read or decoded
    /// (FOUT1200), or a character isn't allowed (FOUT1190).</exception>
    public static IEnumerable<int> Codepoints(Func<int, bool> checker, TextReader reader)
    {
        if (checker is null)
        {
            throw new ArgumentNullException(nameof(checker));
        }
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }
        return Iterate();

        IEnumerable<int> Iterate()
        {
            using (reader)
            {
                var buffer = new char[2048];
                var used = 0;
                var pos = 0;
                bool HasNext()
                {
                    if (pos < used)
                    {
                        return true;
                    }
                    try
                    {
                        used = reader.Read(buffer, 0, buffer.Length);
                    }
                    catch (Exception e) when (e is IOException or DecoderFallbackException)
                    {
                        // Java's XPathException(Throwable) takes the cause's toString() as its message
                        throw new XPathException(JavaExceptionName(e) + ": " + e.Message, e).WithErrorCode("FOUT1200");
                    }
                    pos = 0;
                    return used > 0;
                }
                int Check(int ch32)
                {
                    if (!checker(ch32))
                    {
                        throw new XPathException("The text file contains a character that is illegal in XML (" +
                            " value=hex " + ch32.ToString("x", CultureInfo.InvariantCulture) + ')')
                            .WithErrorCode("FOUT1190");
                    }
                    return ch32;
                }
                while (HasNext())
                {
                    var ch = buffer[pos++];
                    if (char.IsHighSurrogate(ch))
                    {
                        if (HasNext())
                        {
                            var ch2 = buffer[pos++];
                            if (char.IsLowSurrogate(ch2))
                            {
                                yield return Check(char.ConvertToUtf32(ch, ch2));
                                continue;
                            }
                        }
                        // Java: an UncheckedXPathException wrapping an IOException, which has no error code
                        throw new XPathException("java.io.IOException: Unpaired high surrogate");
                    }
                    yield return Check(ch);
                }
            }
        }
    }
}
