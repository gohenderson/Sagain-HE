// Ported from net/sf/saxon/str/UnicodeWriter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// Somewhere to write strings, as <see cref="UnicodeString"/>s or .NET strings (Java:
/// <c>UnicodeWriter</c>, renamed with the .NET <c>I</c> prefix for interfaces).
/// </summary>
public interface IUnicodeWriter
{
    /// <summary>Writes a string.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void Write(UnicodeString chars);

    /// <summary>
    /// Writes bytes known to be ASCII only. (For UTF-8, Latin-1 and other encodings with ASCII
    /// as a subset, they can be written as they are.)
    /// </summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void WriteAscii(ReadOnlySpan<byte> content);

    /// <summary>Writes one code point, which must not be a surrogate.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void WriteCodePoint(int codePoint);

    /// <summary>Writes one ASCII character (0-127; not necessarily checked).</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void WriteAscii(int codePoint);

    /// <summary>
    /// Writes an ASCII character <paramref name="count"/> times. By default, fills an array
    /// and calls <see cref="WriteAscii(ReadOnlySpan{byte})"/>.
    /// </summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void WriteRepeatedAscii(byte asciiChar, int count)
    {
        System.Diagnostics.Debug.Assert(asciiChar < 128, "Not an ASCII character");
        var array = new byte[count];
        Array.Fill(array, asciiChar);
        WriteAscii(array);
    }

    /// <summary>Writes a .NET string.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void Write(string chars);

    /// <summary>Finishes writing. By default, does nothing.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void Close()
    {
    }

    /// <summary>Flushes any buffers. By default, does nothing.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    void Flush()
    {
    }
}
