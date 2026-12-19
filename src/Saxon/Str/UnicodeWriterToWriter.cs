// Ported from net/sf/saxon/str/UnicodeWriterToWriter.java (Saxon-HE 13.1).
// Copyright (c) 2020 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Serialize.CharCode;

namespace Sagain.Str;

/// <summary>
/// An <see cref="IUnicodeWriter"/> that writes strings as UTF-16 to a <see cref="TextWriter"/>
/// (Java: a <c>java.io.Writer</c>).
/// </summary>
internal class UnicodeWriterToWriter : IUnicodeWriter
{
    private readonly TextWriter _writer;

    /// <summary>Creates a writer that writes to the given text writer.</summary>
    public UnicodeWriterToWriter(TextWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    /// <inheritdoc/>
    public void Write(UnicodeString chars) =>
        _writer.Write((chars ?? throw new ArgumentNullException(nameof(chars))).ToString());

    /// <inheritdoc/>
    public void WriteCodePoint(int codePoint)
    {
        if (codePoint > 65535)
        {
            _writer.Write(Utf16CharacterSet.HighSurrogate(codePoint));
            _writer.Write(Utf16CharacterSet.LowSurrogate(codePoint));
        }
        else
        {
            _writer.Write((char)codePoint);
        }
    }

    /// <inheritdoc/>
    public void WriteAscii(int codePoint) => _writer.Write((char)codePoint);

    /// <inheritdoc/>
    public void Write(string chars) => _writer.Write(chars);

    /// <inheritdoc/>
    public void WriteAscii(ReadOnlySpan<byte> content)
    {
        var chars = new char[content.Length];
        for (var i = 0; i < content.Length; i++)
        {
            chars[i] = (char)content[i];
        }
        _writer.Write(chars);
    }

    /// <summary>Writes an ASCII character <paramref name="count"/> times (the Java interface's default).</summary>
    public void WriteRepeatedAscii(byte asciiChar, int count) => _writer.Write(new string((char)asciiChar, count));

    /// <summary>Closes the text writer.</summary>
    public void Close() => _writer.Close();

    /// <inheritdoc/>
    public void Flush() => _writer.Flush();
}
