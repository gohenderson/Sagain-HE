// Ported from net/sf/saxon/str/CompressedWhitespace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// A run of whitespace in eight bytes: in each byte the top two bits say which character
/// (tab, newline, carriage return or space) and the low six bits how many times (1-63). A
/// zero byte ends it. Strings that need more than eight bytes aren't compressed, because eight
/// is the room there is in the tiny tree's arrays.
/// </summary>
/// <param name="compressedValue">The compressed form (Java: <c>value</c>).</param>
public sealed class CompressedWhitespace(long compressedValue) : WhitespaceString
{
    private static readonly char[] WhiteChars = ['\t', '\n', '\r', ' '];

    private static readonly int[] Codes =
    [
        -1, -1, -1, -1, -1, -1, -1, -1, -1, 0, 1, -1, -1, 2, -1, -1,
        -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
        3,
    ];

    /// <summary>The compressed form (Java: <c>getCompressedValue()</c>).</summary>
    public long CompressedValue { get; } = compressedValue;

    /// <summary>
    /// The characters <paramref name="input"/>[<paramref name="start"/>..+<paramref name="len"/>]
    /// as a <see cref="CompressedWhitespace"/> if they're whitespace that fits in eight bytes,
    /// otherwise as <see cref="StringTool.Compress"/> gives them.
    /// </summary>
    public static UnicodeString CompressWS(char[] input, int start, int len)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var runLength = 1;
        var outLength = 0;
        var end = start + len;
        for (var i = start; i < end; i++)
        {
            var c = input[i];
            if (c <= 32 && Codes[c] >= 0)
            {
                if (i == end - 1 || c != input[i + 1] || runLength == 63)
                {
                    runLength = 1;
                    outLength++;
                    if (outLength > 8)
                    {
                        return StringTool.Compress(input, start, len, false);
                    }
                }
                else
                {
                    runLength++;
                }
            }
            else
            {
                return StringTool.Compress(input, start, len, false);
            }
        }
        var ix = 0;
        runLength = 1;
        var output = new int[outLength];
        for (var i = start; i < end; i++)
        {
            var c = input[i];
            if (i == end - 1 || c != input[i + 1] || runLength == 63)
            {
                output[ix++] = (Codes[c] << 6) | runLength;
                runLength = 1;
            }
            else
            {
                runLength++;
            }
        }
        long value = 0;
        for (var i = 0; i < outLength; i++)
        {
            value = (value << 8) | (long)output[i];
        }
        value <<= 8 * (8 - outLength);
        return new CompressedWhitespace(value);
    }

    /// <inheritdoc/>
    public override UnicodeString Uncompress() => Uncompress(CompressedValue);

    /// <summary>The whitespace a compressed form stands for.</summary>
    public static UnicodeString Uncompress(long value)
    {
        var bytes = new List<byte>();
        foreach (var (c, len) in Runs(value))
        {
            for (var j = 0; j < len; j++)
            {
                bytes.Add((byte)c);
            }
        }
        return new Twine8([.. bytes]);
    }

    // The runs in a compressed form: each character and how many times.
    private static IEnumerable<(char Char, int Count)> Runs(long value)
    {
        for (var s = 56; s >= 0; s -= 8)
        {
            var b = (byte)((value >> s) & 0xff);
            if (b == 0)
            {
                yield break;
            }
            yield return (WhiteChars[(b >> 6) & 0x3], b & 0x3f);
        }
    }

    /// <inheritdoc/>
    public override long Length => GetLength(CompressedValue);

    /// <inheritdoc/>
    public override int Length32 => GetLength(CompressedValue);

    /// <summary>The length of the whitespace a compressed form stands for (Java: the static <c>length(long)</c>).</summary>
    public static int GetLength(long value)
    {
        var count = 0;
        for (var s = 56; s >= 0; s -= 8)
        {
            var c = (int)((value >> s) & 0x3f);
            if (c == 0)
            {
                break;
            }
            count += c;
        }
        return count;
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var count = 0;
        foreach (var (c, len) in Runs(CompressedValue))
        {
            count += len;
            if (count > index)
            {
                return c;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(index), index, null);
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints() => Uncompress().CodePoints();

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) =>
        other is CompressedWhitespace cw ? CompressedValue == cw.CompressedValue : Uncompress().Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();

    /// <inheritdoc/>
    public override void Write(IUnicodeWriter writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        foreach (var (c, len) in Runs(CompressedValue))
        {
            writer.WriteRepeatedAscii((byte)c, len);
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
        foreach (var (c, len) in Runs(CompressedValue))
        {
            if (specialChars[c])
            {
                var e = c switch
                {
                    '\n' => StringConstants.EscapeNl,
                    '\r' => StringConstants.EscapeCr,
                    '\t' => StringConstants.EscapeTab,
                    _ => throw new InvalidOperationException($"Can't escape U+{(int)c:X4} in whitespace"),
                };
                for (var j = 0; j < len; j++)
                {
                    writer.WriteAscii(e);
                }
            }
            else
            {
                writer.WriteRepeatedAscii((byte)c, len);
            }
        }
    }
}
