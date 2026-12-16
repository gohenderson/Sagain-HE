// Spike: a collation table loaded from data. Written from UTS #10 (Unicode Collation Algorithm)
// and the table format proposed in README.md; no code is taken from OpenJDK, ICU or glibc.
//
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

#pragma warning disable // Spike code, outside the port's analyzers and style rules.

using System.Linq;

namespace DataCollation;

/// <summary>One collation element: a weight per level (0 = ignorable at that level), and
/// UTS #10's variable flag.</summary>
internal readonly record struct CE(uint P, uint S, uint T, uint Q, bool Variable, bool Split = false)
{
    public bool IsZero => P == 0 && S == 0 && T == 0 && Q == 0;

    public override string ToString() => $"[{(Variable ? '*' : '.')}{P:X4}.{S:X2}.{T:X2}{(Q != 0 ? "." + Q.ToString("X") : "")}]";
}

/// <summary>What the engine does with a code point the table doesn't map.</summary>
internal enum Unmapped
{
    /// <summary>UTS #10 section 10.1: implicit weights from the code point, with the Han and
    /// @implicitweights ranges the table lists.</summary>
    Uca,
    /// <summary>OpenJDK's java.text: [7FFF.0.0] then one primary per UTF-16 code unit.</summary>
    Jdk,
    /// <summary>One primary above every mapped one, ordered by code point (glibc's UNDEFINED
    /// placed last; the table gives the base).</summary>
    Last,
}

/// <summary>How two strings are compared.</summary>
internal enum CompareMode
{
    /// <summary>UTS #10: sort keys, level by level.</summary>
    Levels,
    /// <summary>OpenJDK's java.text RuleBasedCollator: one interleaved pass (see README.md,
    /// "The JDK's comparison").</summary>
    Jdk,
}

internal enum Contractions
{
    /// <summary>Longest contiguous match only.</summary>
    Contiguous,
    /// <summary>UTS #10 S2.1.1 to S2.1.3: also unblocked non-starters further on.</summary>
    Discontiguous,
    /// <summary>Go's x/text: a contraction only where the next character is a starter (or the
    /// end), so "dz" isn't taken in "dž"; no discontiguous matches.</summary>
    StarterBoundary,
}

internal sealed class Table
{
    public string Name { get; private set; } = "";
    public int Levels { get; private set; } = 3;
    public Unmapped Unmapped { get; private set; } = Unmapped.Uca;
    public CompareMode Compare { get; private set; } = CompareMode.Levels;
    public bool JdkKey { get; private set; }
    public uint JdkSecondaryOffset { get; private set; }
    public uint JdkTertiaryOffset { get; private set; }
    public bool[] Backwards { get; } = new bool[5];
    /// <summary>glibc: per level, the characters whose weights go backward; each run of
    /// them is reversed, character by character, the rest staying forward.</summary>
    public HashSet<int>?[] BackwardChars { get; } = new HashSet<int>?[5];
    public Contractions ContractionMatching { get; private set; } = Contractions.Contiguous;
    public HashSet<int> PreVowels { get; } = [];
    /// <summary>What a pre-vowel must be followed by to be moved (empty: anything).</summary>
    public HashSet<int> PreVowelFollowers { get; } = [];
    /// <summary>java.text's CollationElementIterator: each element is cut to the strength's
    /// levels, and one that is then all ones ends the string (README.md, "Quirks").</summary>
    public bool MaskJdk { get; private set; }
    /// <summary>UCA implicit weights: (first, last, base) for @implicitweights ranges, and the
    /// two Han classes.</summary>
    public List<(int First, int Last, uint Base)> ImplicitRanges { get; } = [];
    public List<(int First, int Last)> HanCore { get; } = [];
    public List<(int First, int Last)> HanOther { get; } = [];
    public uint UnmappedBase { get; private set; } = 0xFBC0;
    /// <summary>Per-level positional weights (glibc's "position"): level numbers, 1-based.</summary>
    public bool[] Position { get; } = new bool[5];
    public Dictionary<string, string> Options { get; } = [];
    /// <summary>ICU's case bits (the tertiary's top two): null if the table has none, else
    /// "off" (ignored), "lower" or "upper" (which case sorts first).</summary>
    public string? CaseFirst { get; private set; }
    /// <summary>Script reordering: where each primary lead byte moves (ICU's reorder codes).</summary>
    public int[]? ReorderLeads { get; private set; }

    private readonly CE[]?[] bmp = new CE[0x10000][];
    private readonly Dictionary<int, CE[]> supplementary = [];
    /// <summary>Contractions by first code point: the rest of the code points and the elements,
    /// longest first.</summary>
    private readonly Dictionary<int, List<(int[] Tail, CE[] Ces)>> contractions = [];
    /// <summary>Prefix (context-before) mappings, keyed by the code point they change.</summary>
    private readonly Dictionary<int, List<(int[] Before, CE[] Ces)>> prefixes = [];
    public int MappedCount { get; private set; }
    public int ContractionCount { get; private set; }
    public int MaxContractionLength { get; private set; } = 1;

    public CE[]? Lookup(int cp) => cp < 0x10000 ? bmp[cp] : supplementary.GetValueOrDefault(cp);

    public List<(int[] Tail, CE[] Ces)>? ContractionsFrom(int cp) => contractions.GetValueOrDefault(cp);

    public List<(int[] Before, CE[] Ces)>? PrefixesOf(int cp) => prefixes.GetValueOrDefault(cp);

    public bool HasPrefixes => prefixes.Count > 0;

    public static Table Load(string path)
    {
        var t = new Table { Name = Path.GetFileNameWithoutExtension(path) };
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw;
            var hash = line.IndexOf('#');
            if (hash >= 0)
            {
                line = line[..hash];
            }
            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }
            if (line[0] == '@')
            {
                t.Directive(line);
                continue;
            }
            var semi = line.IndexOf(';');
            var lhs = line[..semi].Trim();
            var ces = ParseCes(line[(semi + 1)..]);
            int[] before = [];
            var bar = lhs.IndexOf('|');
            if (bar >= 0)
            {
                before = Cps(lhs[..bar]);
                lhs = lhs[(bar + 1)..];
            }
            var cps = Cps(lhs);
            if (before.Length > 0)
            {
                if (!t.prefixes.TryGetValue(cps[0], out var pl))
                {
                    t.prefixes[cps[0]] = pl = [];
                }
                pl.Add((before, ces));
                if (cps.Length > 1)
                {
                    throw new FormatException("prefix with a contraction: " + raw);
                }
                continue;
            }
            if (cps.Length == 1)
            {
                t.Set(cps[0], ces);
            }
            else
            {
                if (!t.contractions.TryGetValue(cps[0], out var list))
                {
                    t.contractions[cps[0]] = list = [];
                }
                list.Add((cps[1..], ces));
                t.ContractionCount++;
                t.MaxContractionLength = Math.Max(t.MaxContractionLength, cps.Length);
            }
        }
        foreach (var list in t.contractions.Values)
        {
            list.Sort((a, b) => b.Tail.Length.CompareTo(a.Tail.Length));
        }
        foreach (var list in t.prefixes.Values)
        {
            list.Sort((a, b) => b.Before.Length.CompareTo(a.Before.Length));
        }
        return t;
    }

    private void Set(int cp, CE[] ces)
    {
        if (cp < 0x10000)
        {
            bmp[cp] = ces;
        }
        else
        {
            supplementary[cp] = ces;
        }
        MappedCount++;
    }

    private static int[] Cps(string s) =>
        s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();

    public static CE[] ParseCes(string s)
    {

        var list = new List<CE>();
        var i = 0;
        while ((i = s.IndexOf('[', i)) >= 0)
        {
            var end = s.IndexOf(']', i);
            var body = s[(i + 1)..end];
            var variable = body[0] == '*';
            var split = body[0] == '+'; // glibc: this element begins another collating element
            var f = body[1..].Split('.');
            uint W(int k) => k < f.Length ? uint.Parse(f[k], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : 0;
            list.Add(new CE(W(0), W(1), W(2), W(3), variable, split));
            i = end + 1;
        }
        return list.ToArray();
    }

    private static List<(int, int)> Ranges(string s)
    {
        var r = new List<(int, int)>();
        foreach (var part in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var dots = part.IndexOf("..", StringComparison.Ordinal);
            var a = int.Parse(dots < 0 ? part : part[..dots], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var b = dots < 0 ? a : int.Parse(part[(dots + 2)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            r.Add((a, b));
        }
        return r;
    }

    private void Directive(string line)
    {
        var sp = line.IndexOf(' ');
        var name = sp < 0 ? line[1..] : line[1..sp];
        var arg = sp < 0 ? "" : line[(sp + 1)..].Trim();
        Options[name] = arg;
        switch (name)
        {
            case "levels":
                Levels = int.Parse(arg, CultureInfo.InvariantCulture);
                break;
            case "unmapped":
                var parts = arg.Split(' ');
                Unmapped = parts[0] switch { "jdk" => Unmapped.Jdk, "uca" => Unmapped.Uca, "last" => Unmapped.Last, "explicit" => Unmapped.Uca, _ => throw new FormatException(line) };
                if (parts.Length > 1)
                {
                    UnmappedBase = uint.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }
                break;
            case "compare":
                Compare = arg == "jdk" ? CompareMode.Jdk : CompareMode.Levels;
                break;
            case "key":
                var k = arg.Split(' ');
                JdkKey = k[0] == "jdk";
                if (JdkKey)
                {
                    JdkSecondaryOffset = uint.Parse(k[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    JdkTertiaryOffset = uint.Parse(k[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }
                break;
            case "backwards":
                Backwards[int.Parse(arg, CultureInfo.InvariantCulture)] = true;
                break;
            case "backwards-chars":
                var bsp = arg.IndexOf(' ');
                var set = new HashSet<int>();
                foreach (var (a, b) in Ranges(bsp < 0 ? "" : arg[(bsp + 1)..]))
                {
                    for (var c = a; c <= b; c++)
                    {
                        set.Add(c);
                    }
                }
                BackwardChars[int.Parse(bsp < 0 ? arg : arg[..bsp], CultureInfo.InvariantCulture)] = set;
                break;
            case "position":
                Position[int.Parse(arg, CultureInfo.InvariantCulture)] = true;
                break;
            case "contractions":
                ContractionMatching = arg switch { "discontiguous" => Contractions.Discontiguous, "starter-boundary" => Contractions.StarterBoundary, _ => Contractions.Contiguous };
                break;
            case "reorder-prevowels":
                var sides = arg.Split(';');
                foreach (var (a, b) in Ranges(sides[0]))
                {
                    for (var c = a; c <= b; c++)
                    {
                        PreVowels.Add(c);
                    }
                }
                if (sides.Length > 1)
                {
                    foreach (var (a, b) in Ranges(sides[1]))
                    {
                        for (var c = a; c <= b; c++)
                        {
                            PreVowelFollowers.Add(c);
                        }
                    }
                }
                break;
            case "case-first":
                CaseFirst = arg;
                break;
            case "reorder-leads":
                ReorderLeads = Enumerable.Range(0, 256).ToArray();
                foreach (var pair in arg.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var gt = pair.IndexOf('>');
                    ReorderLeads[int.Parse(pair[..gt], NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = int.Parse(pair[(gt + 1)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }
                break;
            case "mask":
                MaskJdk = arg == "jdk";
                break;
            case "implicitweights": // allkeys.txt: "17000..18AFF; FB00"
                var semi = arg.IndexOf(';');
                var (f, l) = Ranges(arg[..semi].Trim())[0];
                ImplicitRanges.Add((f, l, uint.Parse(arg[(semi + 1)..].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
                break;
            case "han-core":
                HanCore.AddRange(Ranges(arg));
                break;
            case "han-other":
                HanOther.AddRange(Ranges(arg));
                break;
        }
    }
}
