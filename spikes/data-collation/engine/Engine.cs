// Spike: one table-driven collation engine. Written from UTS #10 and from the behaviour of the
// collators it reproduces as observed on test data (README.md); no code is taken from OpenJDK,
// ICU or glibc.
//
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;

#pragma warning disable // Spike code, outside the port's analyzers and style rules.

using System.Linq;

namespace DataCollation;

internal enum Decomposition { None, Canonical, Full }

/// <summary>The run-time settings a caller can change, as UCA/ICU/Saxon name them.</summary>
/// <param name="Strength">1 primary, 2 secondary, 3 tertiary, 4 quaternary, 5 identical.</param>
internal sealed record Settings(int Strength = 3, Decomposition Decomposition = Decomposition.None, bool Shifted = false, bool? Backwards = null)
{
    /// <summary>java.text.Collator's numbering: 0 primary .. 2 tertiary, 3 identical.</summary>
    public static Settings FromJdk(int strength, int decomposition) =>
        new(strength == 3 ? 5 : strength + 1, (Decomposition)decomposition);
}

internal sealed class Engine(Table table)
{
    public Table Table { get; } = table;

    private static byte[] Ccc => Normalizer.Ccc;

    public static string Normalize(string s, Decomposition d) =>
        d == Decomposition.None ? s : FromCodePoints(Normalizer.Decompose(CodePoints(s), d == Decomposition.Full));

    public static string FromCodePoints(int[] cps)
    {
        var sb = new StringBuilder(cps.Length);
        foreach (var c in cps)
        {
            if (c >= 0x10000)
            {
                sb.Append(char.ConvertFromUtf32(c));
            }
            else
            {
                sb.Append((char)c);
            }
        }
        return sb.ToString();
    }

    public static int[] CodePoints(string s)
    {
        var r = new int[s.Length];
        var n = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                r[n++] = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }
            else
            {
                r[n++] = s[i];
            }
        }
        return r[..n];
    }

    /// <summary>The collation elements of a string: UTS #10 steps S1 and S2, with the table's
    /// switches.</summary>
    public List<CE> Elements(string s, Settings settings) => Elements(s, settings, null);

    /// <summary>The elements, and where each character's (or contraction's) elements start,
    /// with its first code point.</summary>
    public List<CE> Elements(string s, Settings settings, List<(int Start, int Cp)>? units)
    {
        var cps = settings.Decomposition == Decomposition.None ? CodePoints(s) : Normalizer.Decompose(CodePoints(s), settings.Decomposition == Decomposition.Full);
        var t = Table;
        if (t.PreVowels.Count > 0)
        {
            // Thai and Lao: a pre-vowel is weighed after the character that follows it, unless
            // that is another pre-vowel.
            for (var i = 0; i + 1 < cps.Length; i++)
            {
                if (t.PreVowels.Contains(cps[i]) && (t.PreVowelFollowers.Count == 0 ? !t.PreVowels.Contains(cps[i + 1]) : t.PreVowelFollowers.Contains(cps[i + 1])))
                {
                    (cps[i], cps[i + 1]) = (cps[i + 1], cps[i]);
                    i++;
                }
            }
        }
        var output = new List<CE>(cps.Length + 4);
        bool[]? consumed = null;
        for (var i = 0; i < cps.Length; i++)
        {
            if (consumed is not null && consumed[i])
            {
                continue;
            }
            var cp = cps[i];
            units?.Add((output.Count, cp));
            if (t.HasPrefixes && t.PrefixesOf(cp) is { } pre && MatchPrefix(cps, i, pre) is { } pce)
            {
                output.AddRange(pce);
                continue;
            }
            CE[]? ces = t.Lookup(cp);
            var end = i + 1;
            if (t.ContractionsFrom(cp) is { } list)
            {
                foreach (var (rest, rc) in list)
                {
                    if (Matches(cps, i + 1, rest, consumed)
                        && (t.ContractionMatching != Contractions.StarterBoundary || i + 1 + rest.Length >= cps.Length || Ccc[cps[i + 1 + rest.Length]] == 0))
                    {
                        ces = rc;
                        end = Skip(i + 1, rest.Length, consumed);
                        break;
                    }
                }
                if (t.ContractionMatching == Contractions.Discontiguous)
                {
                    ces = Discontiguous(cps, i, end, ces, ref consumed);
                }
            }
            if (ces is null)
            {
                Implicit(cp, output);
            }
            else
            {
                if (units is not null)
                {
                    for (var k = 1; k < ces.Length; k++)
                    {
                        if (ces[k].Split)
                        {
                            units.Add((output.Count + k, cp));
                        }
                    }
                }
                output.AddRange(ces);
            }
            i = end - 1;
        }
        return output;
    }

    private static int Skip(int from, int count, bool[]? consumed)
    {
        var i = from;
        while (count > 0)
        {
            if (consumed is null || !consumed[i])
            {
                count--;
            }
            i++;
        }
        return i;
    }

    private static bool Matches(int[] cps, int from, int[] rest, bool[]? consumed)
    {
        var j = from;
        foreach (var c in rest)
        {
            while (consumed is not null && j < cps.Length && consumed[j])
            {
                j++;
            }
            if (j >= cps.Length || cps[j] != c)
            {
                return false;
            }
            j++;
        }
        return true;
    }

    private CE[]? MatchPrefix(int[] cps, int i, List<(int[] Before, CE[] Ces)> pre)
    {
        foreach (var (before, ces) in pre)
        {
            if (before.Length > i)
            {
                continue;
            }
            var ok = true;
            for (var k = 0; k < before.Length && ok; k++)
            {
                ok = cps[i - before.Length + k] == before[k];
            }
            if (ok)
            {
                return ces;
            }
        }
        return null;
    }

    // UTS #10 S2.1.1-S2.1.3: unblocked non-starters after the match may extend it.
    private CE[]? Discontiguous(int[] cps, int start, int end, CE[]? ces, ref bool[]? consumed)
    {
        var matched = new List<int>();
        for (var k = start; k < end; k++)
        {
            if (consumed is null || !consumed[k])
            {
                matched.Add(cps[k]);
            }
        }
        var maxSkipped = 0;
        for (var k = end; k < cps.Length; k++)
        {
            if (consumed is not null && consumed[k])
            {
                continue;
            }
            var c = Ccc[cps[k]];
            if (c == 0)
            {
                break;
            }
            if (c > maxSkipped && FindFull(matched, cps[k]) is { } full)
            {
                matched.Add(cps[k]);
                consumed ??= new bool[cps.Length];
                consumed[k] = true;
                ces = full;
            }
            else
            {
                maxSkipped = Math.Max(maxSkipped, c);
            }
        }
        return ces;
    }

    private CE[]? FindFull(List<int> matched, int next)
    {
        if (Table.ContractionsFrom(matched[0]) is not { } list)
        {
            return null;
        }
        foreach (var (rest, ces) in list)
        {
            if (rest.Length != matched.Count)
            {
                continue;
            }
            var ok = rest[^1] == next;
            for (var k = 1; k < matched.Count && ok; k++)
            {
                ok = rest[k - 1] == matched[k];
            }
            if (ok)
            {
                return ces;
            }
        }
        return null;
    }

    private void Implicit(int cp, List<CE> output)
    {
        var t = Table;
        switch (t.Unmapped)
        {
            case Unmapped.Jdk:
                output.Add(new CE(0x7FFF, 0, 0, 0, false));
                if (cp >= 0x10000)
                {
                    output.Add(new CE((uint)char.ConvertFromUtf32(cp)[0], 0, 0, 0, false));
                    output.Add(new CE((uint)char.ConvertFromUtf32(cp)[1], 0, 0, 0, false));
                }
                else
                {
                    output.Add(new CE((uint)cp, 0, 0, 0, false));
                }
                return;
            case Unmapped.Last:
                output.Add(new CE(t.UnmappedBase + (uint)cp, 0, 0, 0, false));
                return;
        }
        foreach (var (f, l, b) in t.ImplicitRanges)
        {
            if (cp >= f && cp <= l)
            {
                // UTS #10 10.1.3: counted from the first code point of the script, which may
                // be in an earlier range with the same base (Tangut and its supplement).
                var origin = t.ImplicitRanges.Where(r => r.Base == b).Min(r => r.First);
                output.Add(new CE(b, 0x20, 2, 0, false));
                output.Add(new CE((uint)(cp - origin) | 0x8000, 0, 0, 0, false));
                return;
            }
        }
        uint bas = In(t.HanCore, cp) ? 0xFB40u : In(t.HanOther, cp) ? 0xFB80u : t.UnmappedBase;
        output.Add(new CE(bas + (uint)(cp >> 15), 0x20, 2, 0, false));
        output.Add(new CE((uint)(cp & 0x7FFF) | 0x8000, 0, 0, 0, false));
    }

    private static bool In(List<(int First, int Last)> ranges, int cp)
    {
        foreach (var (f, l) in ranges)
        {
            if (cp >= f && cp <= l)
            {
                return true;
            }
        }
        return false;
    }

    // ---- Comparison ----------------------------------------------------------------------

    public int Compare(string a, string b, Settings settings) =>
        Table.Compare == CompareMode.Jdk ? CompareJdk(a, b, settings) : CompareLevels(a, b, settings);

    /// <summary>UTS #10 S3: a sort key as one weight list per level.</summary>
    public List<uint>[] SortKey(string s, Settings settings)
    {
        var t = Table;
        var units = t.BackwardChars.Any(b => b is not null) || t.Position.Any(x => x) ? new List<(int Start, int Cp)>() : null;
        var ces = Elements(s, settings, units);
        var levels = Math.Min(settings.Strength, settings.Shifted ? Math.Max(t.Levels, 3) + 1 : t.Levels);
        var key = new List<uint>[levels];
        for (var l = 0; l < levels; l++)
        {
            key[l] = new List<uint>(ces.Count);
        }
        var afterVariable = false;
        var unit = 0;
        var owners = new List<int>?[4];
        for (var idx = 0; idx < ces.Count; idx++)
        {
            var ce = ces[idx];
            uint p = ce.P, s2 = ce.S, s3 = ce.T, q = ce.Q;
            if (settings.Shifted)
            {
                if (ce.IsZero)
                {
                    q = 0;
                }
                else if (ce.Variable)
                {
                    q = p;
                    p = s2 = s3 = 0;
                    afterVariable = true;
                }
                else if (p == 0 && afterVariable)
                {
                    s2 = s3 = q = 0;
                }
                else
                {
                    q = uint.MaxValue;
                    if (p != 0)
                    {
                        afterVariable = false;
                    }
                }
            }
            if (t.ReorderLeads is { } leads && p != 0)
            {
                p = ((uint)leads[p >> 24] << 24) | (p & 0xFFFFFF);
            }
            if (t.CaseFirst is { } cf && s3 != 0)
            {
                s3 = cf switch { "off" => s3 & 0x3FFF, "upper" => s3 ^ 0xC000, _ => s3 };
            }
            if (settings.Shifted && q != 0 && q != uint.MaxValue && t.ReorderLeads is { } l4)
            {
                q = ((uint)l4[q >> 24] << 24) | (q & 0xFFFFFF);
            }
            uint[] w = [p, s2, s3, q];
            if (units is not null)
            {
                while (unit + 1 < units.Count && units[unit + 1].Start <= idx)
                {
                    unit++;
                }
            }
            for (var l = 0; l < levels && l < 4; l++)
            {
                if (w[l] != 0)
                {
                    key[l].Add(w[l]);
                    if (units is not null)
                    {
                        (owners[l] ??= []).Add(unit);
                    }
                }
            }
        }
        for (var l = 0; l < levels && l < 4 && units is not null; l++)
        {
            var own = owners[l] ?? [];
            if (t.Position[l + 1])
            {
                key[l] = PositionCounts(key[l], own, units.Count);
            }
            else if (t.BackwardChars[l + 1] is { } back)
            {
                key[l] = ReverseBackwardRuns(key[l], own, units, back);
            }
        }
        var backwards = settings.Backwards ?? t.Backwards[2];
        if (backwards && levels >= 2)
        {
            key[1].Reverse();
        }
        if (settings.Strength >= 5)
        {
            var id = new List<uint>();
            foreach (var cp in CodePoints(Normalize(s, Decomposition.Canonical)))
            {
                id.Add((uint)cp);
            }
            key = [.. key, id];
        }
        return key;
    }

    // glibc's "position": before each element's weights, 1 + the number of elements just
    // before it with no weight at this level.
    private static List<uint> PositionCounts(List<uint> weights, List<int> owner, int unitCount)
    {
        var r = new List<uint>(weights.Count * 2);
        var i = 0;
        uint ignored = 0;
        for (var u = 0; u < unitCount; u++)
        {
            if (i >= weights.Count || owner[i] != u)
            {
                ignored++;
                continue;
            }
            var first = true;
            while (i < weights.Count && owner[i] == u)
            {
                if (first)
                {
                    r.Add(1 + ignored);
                }
                r.Add(weights[i]);
                first = false;
                i++;
            }
            ignored = 0;
        }
        return r;
    }

    // Each maximal run of characters that go backward is reversed, a character's own weights
    // keeping their order.
    private static List<uint> ReverseBackwardRuns(List<uint> weights, List<int> owner, List<(int Start, int Cp)> units, HashSet<int> back)
    {
        // Every character is a group, even one with no weight here: it still ends a run.
        var groups = new List<uint>[units.Count];
        for (var u = 0; u < units.Count; u++)
        {
            groups[u] = [];
        }
        for (var i = 0; i < weights.Count; i++)
        {
            groups[owner[i]].Add(weights[i]);
        }
        var r = new List<uint>(weights.Count);
        for (var g = 0; g < groups.Length;)
        {
            if (!back.Contains(units[g].Cp))
            {
                r.AddRange(groups[g]);
                g++;
                continue;
            }
            var end = g;
            while (end < groups.Length && back.Contains(units[end].Cp))
            {
                end++;
            }
            for (var k = end - 1; k >= g; k--)
            {
                r.AddRange(groups[k]);
            }
            g = end;
        }
        return r;
    }

    public int CompareLevels(string a, string b, Settings settings)
    {
        var ka = SortKey(a, settings);
        var kb = SortKey(b, settings);
        for (var l = 0; l < ka.Length; l++)
        {
            var x = ka[l];
            var y = kb[l];
            var n = Math.Min(x.Count, y.Count);
            for (var i = 0; i < n; i++)
            {
                if (x[i] != y[i])
                {
                    return x[i] < y[i] ? -1 : 1;
                }
            }
            if (x.Count != y.Count)
            {
                return x.Count < y.Count ? -1 : 1;
            }
        }
        return 0;
    }

    /// <summary>The elements as java.text's iterator gives them: cut to the strength, the
    /// string ending at an all-ones element.</summary>
    private List<CE> JdkElements(string s, Settings settings)
    {
        var ces = Elements(s, settings);
        var r = new List<CE>(ces.Count);
        foreach (var c in ces)
        {
            var m = !Table.MaskJdk ? c : settings.Strength switch
            {
                1 => c with { S = 0, T = 0 },
                2 => c with { T = 0 },
                _ => c,
            };
            if (Table.MaskJdk && settings.Strength >= 3 && m.P == 0xFFFF && m.S == 0xFF && m.T == 0xFF)
            {
                break;
            }
            r.Add(m);
        }
        return r;
    }

    /// <summary>java.text.RuleBasedCollator's comparison (README.md, "The JDK's comparison"):
    /// one pass over both element lists. Primaries decide at once; the first secondary or
    /// tertiary difference among elements whose primaries match is kept, a secondary one
    /// replacing a tertiary one; an extra primary-ignorable element counts as a secondary
    /// difference; with backwards secondaries, each matching non-ignorable element rearms the
    /// secondary check and turns off the tertiary one.</summary>
    public int CompareJdk(string a, string b, Settings settings)
    {
        var x = JdkElements(a, settings);
        var y = JdkElements(b, settings);
        var initialSec = settings.Strength >= 2;
        var sec = initialSec;
        var ter = settings.Strength >= 3;
        var french = settings.Backwards ?? Table.Backwards[2];
        var result = 0;
        int i = 0, j = 0;
        while (i < x.Count && j < y.Count)
        {
            var p = x[i];
            var q = y[j];
            if (p == q)
            {
                i++;
                j++;
                if (french && p.P != 0 && !sec)
                {
                    sec = initialSec;
                    ter = false;
                }
                continue;
            }
            if (p.P != q.P)
            {
                // A completely ignorable element is passed over only against an element with a
                // primary; against a primary-ignorable one it is compared (as secondary 0).
                if (p.IsZero)
                {
                    i++;
                    continue;
                }
                if (q.IsZero)
                {
                    j++;
                    continue;
                }
                if (p.P == 0)
                {
                    if (sec)
                    {
                        result = 1;
                        sec = false;
                    }
                    i++;
                }
                else if (q.P == 0)
                {
                    if (sec)
                    {
                        result = -1;
                        sec = false;
                    }
                    j++;
                }
                else
                {
                    return p.P < q.P ? -1 : 1;
                }
                continue;
            }
            if (sec)
            {
                if (p.S != q.S)
                {
                    result = p.S < q.S ? -1 : 1;
                    sec = false;
                }
                else if (ter && p.T != q.T)
                {
                    result = p.T < q.T ? -1 : 1;
                    ter = false;
                }
            }
            i++;
            j++;
        }
        for (; i < x.Count; i++)
        {
            if (x[i].P != 0)
            {
                return 1;
            }
            if (x[i].S != 0 && sec)
            {
                result = 1;
                sec = false;
            }
        }
        for (; j < y.Count; j++)
        {
            if (y[j].P != 0)
            {
                return -1;
            }
            if (y[j].S != 0 && sec)
            {
                result = -1;
                sec = false;
            }
        }
        if (result == 0 && settings.Strength >= 5)
        {
            result = Math.Sign(string.CompareOrdinal(Normalize(a, settings.Decomposition), Normalize(b, settings.Decomposition)));
        }
        return result;
    }

    /// <summary>java.text.CollationKey's bytes (README.md, "The JDK's key"): primaries + 1,
    /// 0000, secondaries, 0000, tertiaries, then 0000 and the string at identical strength.
    /// Each weight is a big-endian UTF-16 unit.</summary>
    public byte[] JdkKey(string s, Settings settings)
    {
        var t = Table;
        var ces = JdkElements(s, settings);
        var p = new List<uint>();
        var sec = new List<uint>();
        var ter = new List<uint>();
        var french = settings.Backwards ?? t.Backwards[2];
        var runStart = -1; // start of the current run of primary-ignorable secondaries
        foreach (var ce in ces)
        {
            if (ce.IsZero)
            {
                continue;
            }
            if (ce.P != 0)
            {
                if (french && runStart >= 0)
                {
                    sec.Reverse(runStart, sec.Count - runStart);
                    runStart = -1;
                }
                p.Add(ce.P + 1);
                if (settings.Strength >= 2)
                {
                    sec.Add(ce.S + 1);
                }
                if (settings.Strength >= 3)
                {
                    ter.Add(ce.T + 1);
                }
            }
            else
            {
                if (settings.Strength >= 2 && ce.S != 0)
                {
                    if (runStart < 0)
                    {
                        runStart = sec.Count;
                    }
                    sec.Add(ce.S + t.JdkSecondaryOffset);
                }
                if (settings.Strength >= 3 && ce.T != 0)
                {
                    ter.Add(ce.T + t.JdkTertiaryOffset);
                }
            }
        }
        if (french)
        {
            if (runStart >= 0)
            {
                sec.Reverse(runStart, sec.Count - runStart);
            }
            sec.Reverse();
        }
        var units = new List<uint>(p.Count + sec.Count + ter.Count + 8);
        units.AddRange(p);
        units.Add(0);
        units.AddRange(sec);
        units.Add(0);
        units.AddRange(ter);
        if (settings.Strength >= 5)
        {
            units.Add(0);
            foreach (var c in Normalize(s, settings.Decomposition))
            {
                units.Add(c);
            }
        }
        var bytes = new byte[units.Count * 2];
        for (var k = 0; k < units.Count; k++)
        {
            bytes[2 * k] = (byte)(units[k] >> 8);
            bytes[2 * k + 1] = (byte)units[k];
        }
        return bytes;
    }
}
