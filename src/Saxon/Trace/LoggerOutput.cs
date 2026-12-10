// New in the port: what the Java's Logger.asStreamResult gives the trace listeners.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Str;

namespace Saxon.Trace;

/// <summary>
/// Somewhere for a serializer to write a trace listener's report: the logger's own writer for a
/// <see cref="StandardLogger"/>, otherwise its lines as informational messages (the Java's
/// <c>Logger.asStreamResult</c>). Closing it only flushes, so the logger stays usable.
/// </summary>
internal sealed class LoggerOutput : IUnicodeWriter
{
    private readonly UnicodeWriterToWriter _writer;
    private readonly TextWriter _base;

    private LoggerOutput(TextWriter writer)
    {
        _base = writer;
        _writer = new UnicodeWriterToWriter(writer);
    }

    /// <summary>The output for a logger.</summary>
    /// <param name="logger">The logger.</param>
    public static IUnicodeWriter For(Logger logger) =>
        new LoggerOutput(logger is StandardLogger sl ? sl.Writer : logger.AsWriter());

    public void Write(UnicodeString chars) => _writer.Write(chars);

    public void WriteAscii(ReadOnlySpan<byte> content) => _writer.WriteAscii(content);

    public void WriteCodePoint(int codePoint) => _writer.WriteCodePoint(codePoint);

    public void WriteAscii(int codePoint) => _writer.WriteAscii(codePoint);

    public void WriteRepeatedAscii(byte asciiChar, int count) => _writer.WriteRepeatedAscii(asciiChar, count);

    public void Write(string chars) => _writer.Write(chars);

    public void Close() => _base.Flush();

    public void Flush() => _base.Flush();
}
