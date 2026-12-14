// Ported from net/sf/saxon/str/IndentWhitespace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// Indentation held compactly: a number of newlines followed by a number of spaces. Cheaper
/// than <see cref="CompressedWhitespace"/>, and recognized by the UTF-8 writer; unlike it, it
/// can only hold newlines followed by spaces.
/// </summary>
internal sealed class IndentWhitespace : WhitespaceString
{
    private IndentWhitespace(int newlines, int spaces)
    {
        Newlines = newlines;
        Spaces = spaces;
    }

    /// <summary>Indentation of <paramref name="newlines"/> newlines then <paramref name="spaces"/> spaces.</summary>
    public static IndentWhitespace Of(int newlines, int spaces) =>
        new(newlines, spaces); // a factory, so instances could be pooled (they aren't yet)

    /// <summary>The number of newlines at the start (Java: <c>getNewlines()</c>).</summary>
    public int Newlines { get; }

    /// <summary>The number of spaces after the newlines (Java: <c>getSpaces()</c>).</summary>
    public int Spaces { get; }

    /// <inheritdoc/>
    public override UnicodeString Uncompress()
    {
        var bytes = new byte[Newlines + Spaces];
        bytes.AsSpan(0, Newlines).Fill(0x0a);
        bytes.AsSpan(Newlines, Spaces).Fill(0x20);
        return new Twine8(bytes);
    }

    /// <inheritdoc/>
    public override long Length => Newlines + Spaces;

    /// <inheritdoc/>
    public override int Length32 => Newlines + Spaces;

    /// <summary>
    /// The code point at a position. (The Java gives a space for the position just past the
    /// end; this throws, as other strings do: ARCHITECTURE.md, Differences.)
    /// </summary>
    public override int CodePointAt(long index)
    {
        if (index >= 0 && index < Newlines)
        {
            return 0x0A;
        }
        if (index >= 0 && index < Newlines + Spaces)
        {
            return 0x20;
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        // The Java's newlines then spaces (ConcatenatingIntIterator of two IntRepeatIterators).
        for (var i = 0; i < Newlines; i++)
        {
            yield return 10;
        }
        for (var i = 0; i < Spaces; i++)
        {
            yield return 32;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => new string('\n', Newlines) + new string(' ', Spaces);

    /// <inheritdoc/>
    public override void Write(IUnicodeWriter writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        if (Newlines > 0)
        {
            writer.WriteRepeatedAscii(0x0A, Newlines);
        }
        if (Spaces > 0)
        {
            writer.WriteRepeatedAscii(0x20, Spaces);
        }
    }

    /// <inheritdoc/>
    public override void WriteEscape(IReadOnlyList<bool> specialChars, IUnicodeWriter writer)
    {
        if (specialChars is null)
        {
            throw new ArgumentNullException(nameof(specialChars));
        }
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        if (specialChars[0x0A])
        {
            for (var i = 0; i < Newlines; i++)
            {
                writer.WriteAscii(StringConstants.EscapeNl);
            }
        }
        else
        {
            writer.WriteRepeatedAscii(0x0A, Newlines);
        }
        writer.WriteRepeatedAscii(0x20, Spaces);
    }
}
