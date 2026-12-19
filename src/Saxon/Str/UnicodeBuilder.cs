// Ported from net/sf/saxon/str/UnicodeBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;

namespace Sagain.Str;

/// <summary>Builds a <see cref="UnicodeString"/> by appending text.</summary>
/// <remarks>
/// <para>The content has two parts: an archive of any length, held as segments of
/// <see cref="SegmentedString.SegmentLength"/> code points, and an active part of up to that
/// many, held in a <see cref="TwineBuilder"/>. Short strings never use the archive. The active
/// part widens from 8 to 16 or 24 bits per code point as wider code points arrive, so each
/// segment uses the narrowest width its own code points allow. <see cref="ToUnicodeString"/>
/// copies the structure into a <see cref="SegmentedString"/>.</para>
/// <para>The Java class is also a <c>java.io.Writer</c>, which .NET hasn't got.</para>
/// </remarks>
internal sealed class UnicodeBuilder : IUnicodeWriter, IUniStringConsumer
{
    private const int SegmentLength = SegmentedString.SegmentLength;

    private TwineBuilder _activePart;
    private List<UnicodeString> _archive = [];

    /// <summary>A builder with room for 16 code points to start with.</summary>
    public UnicodeBuilder()
        : this(16)
    {
    }

    /// <summary>A builder with room for <paramref name="allocate"/> code points to start with.</summary>
    public UnicodeBuilder(int allocate)
    {
        _activePart = TwineBuilder.Make(allocate);
    }

    /// <summary>Appends a character, which must not be a surrogate.</summary>
    public UnicodeBuilder Append(char ch) => Append((int)ch);

    /// <summary>
    /// Appends a code point. The caller makes sure it isn't a surrogate (though some, such as
    /// the JSON parser, append unpaired surrogates and sort them out later).
    /// </summary>
    public UnicodeBuilder Append(int codePoint) => Append(new UnicodeChar(codePoint));

    /// <summary>Appends code points.</summary>
    public UnicodeBuilder Append(IEnumerable<int> codePoints)
    {
        if (codePoints is null)
        {
            throw new ArgumentNullException(nameof(codePoints));
        }
        foreach (var cp in codePoints)
        {
            Append(cp);
        }
        return this;
    }

    /// <summary>Appends a .NET string, which may hold surrogate pairs.</summary>
    public UnicodeBuilder Append(string str) => Append(StringTool.FromCharSequence(str));

    /// <summary>Appends a string (of at most 2^31 - 1 code points).</summary>
    public UnicodeBuilder Append(UnicodeString str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        var len = str.Length32;
        if (len == 0)
        {
            return this;
        }
        if (_activePart.Length + len > SegmentLength)
        {
            var available = SegmentLength - _activePart.Length;
            _activePart = _activePart.Append(str.Substring(0, available));
            _archive.Add(_activePart.ToUnicodeString());
            _activePart = TwineBuilder.Make(SegmentLength);
            var offset = available;
            while (offset + SegmentLength <= len)
            {
                _archive.Add(str.Substring(offset, offset + SegmentLength));
                offset += SegmentLength;
            }
            var finalSegmentLen = len - offset;
            if (finalSegmentLen > _activePart.Length)
            {
                _activePart = TwineBuilder.Make(finalSegmentLen);
            }
            _activePart = _activePart.Append(str.Substring(offset));
        }
        else
        {
            _activePart = _activePart.Append(str);
        }
        return this;
    }

    /// <summary>The number of code points so far.</summary>
    public long Length => (_archive.Count * (long)SegmentLength) + _activePart.Length;

    /// <summary>Whether nothing has been appended.</summary>
    public bool IsEmpty => _archive.Count == 0 && _activePart.IsEmpty;

    /// <summary>The string built.</summary>
    public UnicodeString ToUnicodeString()
    {
        if (_archive.Count == 0)
        {
            return _activePart.ToUnicodeString();
        }
        return new SegmentedString([.. _archive, _activePart.ToUnicodeString()]);
    }

    /// <summary>
    /// A string value of the given type holding the string built. The caller warrants that it's
    /// a valid instance of the type: it isn't validated or whitespace-normalized.
    /// </summary>
    /// <param name="type">The type, such as xs:string or xs:untypedAtomic.</param>
    /// <returns>The string value.</returns>
    public Value.StringValue ToStringItem(Type.IAtomicType type) => new(ToUnicodeString(), type);

    /// <summary>The string built, as a .NET string.</summary>
    public override string ToString() => ToUnicodeString().ToString();

    /// <summary>Empties the builder.</summary>
    public void Clear()
    {
        _archive = [];
        _activePart = TwineBuilder.Make(16);
    }

    /// <summary>
    /// Widens bytes from one per code point to two, in an array with room for
    /// <paramref name="allocate"/> code points.
    /// </summary>
    public static byte[] Expand1To2(byte[] input, int start, int used, int allocate)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var result = new byte[allocate * 2];
        for (int i = start, j = 0; i < used;)
        {
            result[j++] = 0;
            result[j++] = input[i++];
        }
        return result;
    }

    /// <summary>Widens bytes (Latin-1 code points) to characters.</summary>
    public static char[] ExpandBytesToChars(byte[] input, int start, int end)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var result = new char[end - start];
        for (int i = start, j = 0; i < end;)
        {
            // The Java casts a signed byte to char, which turns 128-255 into U+FF80-U+FFFF;
            // .NET bytes are unsigned (ARCHITECTURE.md, Differences).
            result[j++] = (char)input[i++];
        }
        return result;
    }

    /// <summary>
    /// Widens bytes from one per code point to three, in an array with room for
    /// <paramref name="allocate"/> code points.
    /// </summary>
    public static byte[] Expand1To3(byte[] input, int start, int used, int allocate)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var result = new byte[allocate * 3];
        for (int i = start, j = 0; i < used;)
        {
            result[j++] = 0;
            result[j++] = 0;
            result[j++] = input[i++];
        }
        return result;
    }

    /// <summary>
    /// Widens bytes from two per code point to three, in an array with room for
    /// <paramref name="allocate"/> code points.
    /// </summary>
    public static byte[] Expand2To3(byte[] input, int start, int used, int allocate)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var result = new byte[allocate * 3];
        for (int i = start, j = 0; i < used;)
        {
            result[j++] = 0;
            result[j++] = input[i++];
            result[j++] = input[i++];
        }
        return result;
    }

    /// <summary>
    /// Widens code points from <paramref name="oldWidth"/> to <paramref name="newWidth"/> bytes
    /// each (never narrows: if <paramref name="newWidth"/> isn't wider, the bytes are copied),
    /// in an array with room for at least <paramref name="allocate"/> code points.
    /// </summary>
    /// <exception cref="ArgumentException">The widths aren't 1 to 2, 1 to 3 or 2 to 3.</exception>
    public static byte[] Expand(byte[] input, int start, int end, int oldWidth, int newWidth, int allocate)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (allocate <= (end - start) / oldWidth)
        {
            allocate = (end - start) / oldWidth;
        }
        if (newWidth <= oldWidth)
        {
            // Leave the width as it is: it's never narrowed. (The Java copies end * oldWidth
            // bytes here, which overruns unless start is 0 and oldWidth is 1; this copies the
            // bytes from start to end: ARCHITECTURE.md, Differences.)
            var output = new byte[allocate * newWidth];
            Array.Copy(input, start, output, 0, end - start);
            return output;
        }
        return (oldWidth, newWidth) switch
        {
            (1, 2) => Expand1To2(input, start, end, allocate),
            (1, 3) => Expand1To3(input, start, end, allocate),
            (2, 3) => Expand2To3(input, start, end, allocate),
            _ => throw new ArgumentException($"Can't widen from {oldWidth} to {newWidth} bytes", nameof(newWidth)),
        };
    }

    /// <summary>Appends a string (Java: <c>UniStringConsumer.accept</c>).</summary>
    public UnicodeBuilder Accept(UnicodeString chars) => Append(chars);

    IUniStringConsumer IUniStringConsumer.Accept(UnicodeString chars) => Append(chars);

    void IUniStringConsumer.Open()
    {
        // no action
    }

    /// <inheritdoc/>
    public void Write(UnicodeString chars) => Append(chars);

    /// <inheritdoc/>
    public void WriteAscii(ReadOnlySpan<byte> content) => Append(new Twine8(content.ToArray()));

    /// <inheritdoc/>
    public void WriteCodePoint(int codePoint) => Append(codePoint);

    /// <inheritdoc/>
    public void WriteAscii(int codePoint) => Append(codePoint);

    /// <inheritdoc/>
    public void Write(string chars) => Append(chars);

    /// <inheritdoc/>
    public void WriteRepeatedAscii(byte asciiChar, int count) => Append(new Twine8(Enumerable.Repeat(asciiChar, count).ToArray()));

    /// <summary>Does nothing: there's nothing to finish.</summary>
    public void Close()
    {
        // nothing to finish
    }

    /// <summary>Does nothing: there's nothing to flush.</summary>
    public void Flush()
    {
        // nothing to flush
    }
}
