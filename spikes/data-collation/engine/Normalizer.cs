// Spike: NFD and NFKD from UnicodeData.txt's decompositions and combining classes (UAX #15),
// so the engine's normalization is pinned to the table's Unicode version, not the host's.
//
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

#pragma warning disable // Spike code, outside the port's analyzers and style rules.

using System.Linq;

namespace DataCollation;

internal static class Normalizer
{
    private static readonly Dictionary<int, (bool Compat, int[] To)> Map = [];
    public static byte[] Ccc { get; } = new byte[0x110000];
    public static bool Loaded { get; private set; }

    private static readonly object Gate = new();

    public static void Load(string path)
    {
        lock (Gate)
        {
            if (!Loaded)
            {
                LoadUnlocked(path);
            }
        }
    }

    private static void LoadUnlocked(string path)
    {
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith('#'))
            {
                continue;
            }
            var p = line.Split(';');
            var cp = int.Parse(p[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Ccc[cp] = byte.Parse(p[1], CultureInfo.InvariantCulture);
            if (p[2].Length > 0)
            {
                var compat = p[2][0] == '<';
                var d = compat ? p[2][(p[2].IndexOf('>') + 1)..] : p[2];
                Map[cp] = (compat, d.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray());
            }
        }
        Loaded = true;
    }

    /// <summary>NFD (or NFKD) of a code point sequence; unpaired surrogates pass through.</summary>
    public static int[] Decompose(int[] cps, bool compat)
    {
        var r = new List<int>(cps.Length + 4);
        foreach (var c in cps)
        {
            Add(c, compat, r);
        }
        // Canonical ordering: a stable sort of each run of non-starters by combining class.
        for (var i = 1; i < r.Count; i++)
        {
            var c = r[i];
            var cc = Ccc[c];
            if (cc == 0)
            {
                continue;
            }
            var j = i;
            while (j > 0 && Ccc[r[j - 1]] > cc)
            {
                r[j] = r[j - 1];
                j--;
            }
            r[j] = c;
        }
        return r.ToArray();
    }

    private static void Add(int c, bool compat, List<int> r)
    {
        if (c >= 0xAC00 && c <= 0xD7A3)
        {
            var s = c - 0xAC00;
            r.Add(0x1100 + s / 588);
            r.Add(0x1161 + s % 588 / 28);
            if (s % 28 != 0)
            {
                r.Add(0x11A7 + s % 28);
            }
            return;
        }
        if (Map.TryGetValue(c, out var d) && (compat || !d.Compat))
        {
            foreach (var x in d.To)
            {
                Add(x, compat, r);
            }
            return;
        }
        r.Add(c);
    }
}
