// New in the port: not a port of a Saxon file. It stands for java.text.Normalizer.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// Unicode normalization as Java's <c>java.text.Normalizer</c> does it, from the port's own copy
/// of the Unicode data of the JDK the Java reference runs on (<c>Data/normalization.txt</c>,
/// written by <c>tools/reference/JavaTextData.java</c>). .NET's
/// <see cref="string.Normalize(NormalizationForm)"/> isn't used: its Unicode version is the host's
/// (ICU's, or Windows'), and in .NET's invariant-globalization mode it returns non-ASCII strings
/// unchanged.
/// </summary>
internal static class JavaNormalizer
{
    private const int HangulBase = 0xAC00;
    private const int LBase = 0x1100;
    private const int VBase = 0x1161;
    private const int TBase = 0x11A7;
    private const int LCount = 19;
    private const int VCount = 21;
    private const int TCount = 28;
    private const int NCount = VCount * TCount;
    private const int SCount = LCount * NCount;

    private static readonly Lazy<Tables> Data = new(Load);

    private sealed class Tables
    {
        public readonly Dictionary<int, byte> CombiningClass = new();
        public readonly Dictionary<int, string> Canonical = new();
        public readonly Dictionary<int, string> Compatibility = new();
        public readonly Dictionary<long, int> Composites = new();
        public readonly HashSet<int> NoBoundaryCanonical = new();
        public readonly HashSet<int> NoBoundaryCompatibility = new();
        public int[] ComposedChars = Array.Empty<int>();
    }

    private static Tables Load()
    {
        var t = new Tables();
        using var input = typeof(JavaNormalizer).Assembly.GetManifestResourceStream("Saxon.Data.JavaText.normalization.txt")
                          ?? throw new InvalidOperationException("The normalization data is missing from the assembly");
        using var reader = new StreamReader(input, Encoding.ASCII);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            var f = line.Split(' ');
            switch (f[0])
            {
                case "C":
                    {
                        var cc = byte.Parse(f[3], CultureInfo.InvariantCulture);
                        for (int c = Hex(f[1]), last = Hex(f[2]); c <= last; c++)
                        {
                            t.CombiningClass[c] = cc;
                        }
                        break;
                    }
                case "D":
                    t.Canonical[Hex(f[1])] = Join(f, 2);
                    break;
                case "K":
                    t.Compatibility[Hex(f[1])] = Join(f, 2);
                    break;
                case "P":
                    t.Composites[Pair(Hex(f[1]), Hex(f[2]))] = Hex(f[3]);
                    break;
                case "B":
                case "E":
                    {
                        var set = f[0] == "B" ? t.NoBoundaryCanonical : t.NoBoundaryCompatibility;
                        for (int c = Hex(f[1]), last = Hex(f[2]); c <= last; c++)
                        {
                            set.Add(c);
                        }
                        break;
                    }
                case "I":
                    {
                        var chars = new int[f.Length - 1];
                        for (var i = 1; i < f.Length; i++)
                        {
                            chars[i - 1] = Hex(f[i]);
                        }
                        t.ComposedChars = chars;
                        break;
                    }
                default:
                    throw new InvalidOperationException("Bad normalization data: " + line);
            }
        }
        return t;
    }

    private static int Hex(string s) => int.Parse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    private static string Join(string[] fields, int from)
    {
        var sb = new StringBuilder();
        for (var i = from; i < fields.Length; i++)
        {
            AppendCodePoint(sb, Hex(fields[i]));
        }
        return sb.ToString();
    }

    private static long Pair(int first, int second) => ((long)first << 21) | (uint)second;

    /// <summary>Appends a code point as UTF-16 (a surrogate code point as itself).</summary>
    internal static void AppendCodePoint(StringBuilder sb, int c)
    {
        if (c >= 0x10000)
        {
            sb.Append((char)(0xD800 + ((c - 0x10000) >> 10))).Append((char)(0xDC00 + ((c - 0x10000) & 0x3FF)));
        }
        else
        {
            sb.Append((char)c);
        }
    }

    /// <summary>The code point at an index of a UTF-16 string (Java's <c>String.codePointAt</c>):
    /// an unpaired surrogate is itself.</summary>
    internal static int CodePointAt(string s, int index)
    {
        var c = s[index];
        if (char.IsHighSurrogate(c) && index + 1 < s.Length && char.IsLowSurrogate(s[index + 1]))
        {
            return char.ConvertToUtf32(c, s[index + 1]);
        }
        return c;
    }

    /// <summary>The code point before an index of a UTF-16 string (Java's
    /// <c>String.codePointBefore</c>).</summary>
    internal static int CodePointBefore(string s, int index)
    {
        var c = s[index - 1];
        if (char.IsLowSurrogate(c) && index >= 2 && char.IsHighSurrogate(s[index - 2]))
        {
            return char.ConvertToUtf32(s[index - 2], c);
        }
        return c;
    }

    /// <summary>The canonical combining class of a code point.</summary>
    public static int GetCombiningClass(int c) =>
        c >= 0x300 && Data.Value.CombiningClass.TryGetValue(c, out var cc) ? cc : 0;

    /// <summary>
    /// The full canonical decomposition of a code point other than a Hangul syllable, or null if
    /// it has none.
    /// </summary>
    public static string? GetCanonicalDecomposition(int c) =>
        c >= 0xC0 && Data.Value.Canonical.TryGetValue(c, out var d) ? d : null;

    /// <summary>
    /// The characters with canonical decompositions that Java's collation table builder looks
    /// at (<c>sun.text.ComposedCharIter</c>), in its order.
    /// </summary>
    public static IReadOnlyList<int> ComposedChars => Data.Value.ComposedChars;

    /// <summary>
    /// Whether a decomposing normalizer can stop before a code point: nothing before it changes
    /// how it, or what follows, is normalized (ICU's <c>Normalizer2.hasBoundaryBefore</c>).
    /// </summary>
    /// <param name="c">The code point.</param>
    /// <param name="compatibility">For NFKD rather than NFD.</param>
    public static bool HasBoundaryBefore(int c, bool compatibility) =>
        c < 0x300 || !(compatibility ? Data.Value.NoBoundaryCompatibility : Data.Value.NoBoundaryCanonical).Contains(c);

    /// <summary>Normalizes a string.</summary>
    /// <param name="s">The string, as UTF-16; unpaired surrogates are kept.</param>
    /// <param name="form">The normalization form.</param>
    public static string Normalize(string s, NormalizationForm form)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var ascii = true;
        foreach (var ch in s)
        {
            if (ch >= 0x80)
            {
                ascii = false;
                break;
            }
        }
        if (ascii)
        {
            return s;
        }
        var t = Data.Value;
        var compatibility = form is NormalizationForm.FormKD or NormalizationForm.FormKC;
        var buffer = new List<int>(s.Length + 8);
        for (var i = 0; i < s.Length;)
        {
            var c = CodePointAt(s, i);
            i += c >= 0x10000 ? 2 : 1;
            Decompose(t, c, compatibility, buffer);
        }
        Reorder(t, buffer);
        if (form is NormalizationForm.FormC or NormalizationForm.FormKC)
        {
            Compose(t, buffer);
        }
        var sb = new StringBuilder(buffer.Count + 8);
        foreach (var c in buffer)
        {
            AppendCodePoint(sb, c);
        }
        return sb.ToString();
    }

    private static void Decompose(Tables t, int c, bool compatibility, List<int> buffer)
    {
        if (c < 0xA0)
        {
            buffer.Add(c);
            return;
        }
        var s = c - HangulBase;
        if (s >= 0 && s < SCount)
        {
            buffer.Add(LBase + (s / NCount));
            buffer.Add(VBase + ((s % NCount) / TCount));
            if (s % TCount != 0)
            {
                buffer.Add(TBase + (s % TCount));
            }
            return;
        }
        if ((compatibility && t.Compatibility.TryGetValue(c, out var d)) || t.Canonical.TryGetValue(c, out d))
        {
            for (var i = 0; i < d.Length;)
            {
                var dc = CodePointAt(d, i);
                i += dc >= 0x10000 ? 2 : 1;
                buffer.Add(dc);
            }
            return;
        }
        buffer.Add(c);
    }

    private static int Class(Tables t, int c) => c >= 0x300 && t.CombiningClass.TryGetValue(c, out var cc) ? cc : 0;

    // Canonical ordering: each run of characters with a combining class is sorted by class,
    // keeping the order of those with the same class.
    private static void Reorder(Tables t, List<int> buffer)
    {
        for (var i = 1; i < buffer.Count; i++)
        {
            var cc = Class(t, buffer[i]);
            if (cc == 0)
            {
                continue;
            }
            var c = buffer[i];
            var j = i;
            while (j > 0 && Class(t, buffer[j - 1]) > cc)
            {
                buffer[j] = buffer[j - 1];
                j--;
            }
            buffer[j] = c;
        }
    }

    private static int ComposePair(Tables t, int first, int second)
    {
        var l = first - LBase;
        if (l >= 0 && l < LCount)
        {
            var v = second - VBase;
            if (v >= 0 && v < VCount)
            {
                return HangulBase + (((l * VCount) + v) * TCount);
            }
        }
        var s = first - HangulBase;
        if (s >= 0 && s < SCount && s % TCount == 0)
        {
            var tt = second - TBase;
            if (tt > 0 && tt < TCount)
            {
                return first + tt;
            }
        }
        return t.Composites.TryGetValue(Pair(first, second), out var c) ? c : -1;
    }

    // Canonical composition of a canonically ordered buffer.
    private static void Compose(Tables t, List<int> buffer)
    {
        var starter = -1;
        var lastClass = -1;
        var length = 0;
        for (var i = 0; i < buffer.Count; i++)
        {
            var c = buffer[i];
            var cc = Class(t, c);
            if (starter >= 0 && (lastClass < cc || lastClass == 0))
            {
                var composite = ComposePair(t, buffer[starter], c);
                if (composite >= 0)
                {
                    buffer[starter] = composite;
                    continue;
                }
            }
            if (cc == 0)
            {
                starter = length;
            }
            lastClass = cc;
            buffer[length++] = c;
        }
        buffer.RemoveRange(length, buffer.Count - length);
    }
}
