// Spike driver: checks the engine against what each real collator answered.
using System.Diagnostics;
using System.Globalization;
using System.Text;
using DataCollation;

static string Unesc(string s)
{
    var sb = new StringBuilder();
    for (var i = 0; i < s.Length; i++)
    {
        if (s[i] == '\\' && i + 5 < s.Length + 0 && s[i + 1] == 'u')
        {
            sb.Append((char)int.Parse(s.AsSpan(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            i += 5;
        }
        else
        {
            sb.Append(s[i]);
        }
    }
    return sb.ToString();
}
static string Esc(string s) => string.Concat(s.Select(c => c > 0x20 && c < 0x7f && c != '\\' ? c.ToString() : $"\\u{(int)c:X4}"));
static char Sign(int c) => c < 0 ? '<' : c > 0 ? '>' : '=';
var cmd = args[0];
Normalizer.Load(Path.Combine(AppContext.BaseDirectory, "../../../../tables/unicode/ucd-norm.txt"));
if (cmd == "jdk")
{
    // jdk <tables dir> <corpus> <oracle>
    var dir = args[1];
    var corpus = File.ReadAllLines(args[2]).Select(Unesc).ToArray();
    var n = corpus.Length;
    var localeTable = File.ReadLines(Path.Combine(dir, "jdk-locales.tsv")).Where(l => !l.StartsWith('#')).Select(l => l.Split((char)9)).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1]);
    var engines = new Dictionary<string, Engine>();
    using var oracle = new StreamReader(args[3]);
    string? line;
    long totalCmp = 0, badCmp = 0, totalKey = 0, badKey = 0;
    var perTable = new SortedDictionary<string, (long c, long bc, long k, long bk)>();
    var examples = new List<string>();
    var exCount = new Dictionary<string, int>();
    bool Want(string k) { exCount[k] = exCount.GetValueOrDefault(k) + 1; return exCount[k] <= 4; }
    while ((line = oracle.ReadLine()) is not null)
    {
        var mode = line[5..].Split(':');
        var tableName = localeTable[mode[0]];
        if (!engines.TryGetValue(tableName, out var e))
        {
            engines[tableName] = e = new Engine(Table.Load(Path.Combine(dir, "jdk-" + tableName + ".txt")));
        }
        var settings = Settings.FromJdk(int.Parse(mode[1], CultureInfo.InvariantCulture), int.Parse(mode[2], CultureInfo.InvariantCulture));
        var signs = oracle.ReadLine()!;
        var (c0, bc0, k0, bk0) = perTable.GetValueOrDefault(tableName);
        for (var k = 0; k < n; k++)
        {
            foreach (var (off, pos) in new[] { (1, k), (37, n + 1 + k) })
            {
                var got = Sign(e.Compare(corpus[k], corpus[(k + off) % n], settings));
                totalCmp++;
                c0++;
                if (got != signs[pos])
                {
                    badCmp++;
                    bc0++;
                    if (Want("c" + tableName + mode[1]))
                    {
                        examples.Add($"cmp {line[5..]} \"{Esc(corpus[k])}\" vs \"{Esc(corpus[(k + off) % n])}\": java {signs[pos]} engine {got}");
                    }
                }
            }
        }
        for (var k = 0; k < n; k++)
        {
            var want = oracle.ReadLine()!;
            var got = Convert.ToHexStringLower(e.JdkKey(corpus[k], settings));
            totalKey++;
            k0++;
            if (got != want)
            {
                badKey++;
                bk0++;
                if (Want("k" + tableName + mode[1]))
                {
                    examples.Add($"key {line[5..]} \"{Esc(corpus[k])}\": java {want} engine {got}");
                }
            }
        }
        perTable[tableName] = (c0, bc0, k0, bk0);
    }
    foreach (var (name, (c, bc, k, bk)) in perTable)
    {
        Console.WriteLine($"{name,-6} compares {c - bc}/{c}  keys {k - bk}/{k}");
    }
    Console.WriteLine($"TOTAL compares {totalCmp - badCmp}/{totalCmp} ({100.0 * (totalCmp - badCmp) / totalCmp:F4}%)  keys {totalKey - badKey}/{totalKey} ({100.0 * (totalKey - badKey) / totalKey:F4}%)");
    foreach (var ex in examples)
    {
        Console.WriteLine(ex);
    }
}

if (cmd == "ref268")
{
    // ref268 <tables dir> <inputs> <expected> <locale map>: the locale sections of PR 268's
    // JavaTextReference, recomputed with the engine.
    var dir = args[1];
    var strings = File.ReadLines(args[2]).Where(l => l.StartsWith("s ", StringComparison.Ordinal) || l == "s").Select(l => l.Length > 2 ? Unesc(l[2..]) : "").ToList();
    var expected = new Dictionary<string, string>();
    foreach (var l in File.ReadLines(args[3]))
    {
        var tab = l.IndexOf('\t');
        expected[l[..tab]] = l[(tab + 1)..];
    }
    int[][] modes = [[2, 0], [0, 0], [1, 0], [3, 0], [2, 1], [3, 1], [1, 2], [3, 2]];
    int ok = 0, bad = 0;
    var engines = new Dictionary<string, Engine>();
    foreach (var l in File.ReadLines(args[4]))
    {
        var p = l.Split('\t');
        if (!engines.TryGetValue(p[1], out var e))
        {
            engines[p[1]] = e = new Engine(Table.Load(Path.Combine(dir, "jdk-" + p[1] + ".txt")));
        }
        foreach (var m in modes)
        {
            var name = $"l {p[0]} {m[0]} {m[1]}";
            var settings = Settings.FromJdk(m[0], m[1]);
            var n = strings.Count;
            var next = new StringBuilder();
            var far = new StringBuilder();
            var keys = Fnv.Seed;
            var lines = new List<(string, string)>();
            for (var i = 0; i < n; i++)
            {
                next.Append(Sign(e.Compare(strings[i], strings[(i + 1) % n], settings)));
                far.Append(Sign(e.Compare(strings[i], strings[(i + 37) % n], settings)));
                var key = e.JdkKey(strings[i], settings);
                keys = Fnv.Hash(keys, key);
                if (m[0] == 2 && m[1] == 0 && i % 16 == 0)
                {
                    lines.Add(($"key {name} {i}", Fnv.Hash(Fnv.Seed, key).ToString("x16", CultureInfo.InvariantCulture)));
                }
            }
            lines.Add(($"compare {name}", next + " " + far));
            lines.Add(($"keys {name}", keys.ToString("x16", CultureInfo.InvariantCulture)));
            foreach (var (op, got) in lines)
            {
                if (expected.TryGetValue(op, out var want) && want == got)
                {
                    ok++;
                }
                else
                {
                    bad++;
                    Console.WriteLine($"MISMATCH {op}: want {want} got {got}");
                }
            }
        }
    }
    Console.WriteLine($"PR 268 locale answers: {ok} match, {bad} differ");
}


if (cmd == "uca-conformance")
{
    // uca-conformance <table> <CollationTest file> <non-ignorable|shifted> [none|nfd]: UTS #10's
    // conformance test: each line must not sort before the line above it.
    var e = new Engine(Table.Load(args[1]));
    var shifted = args[3] == "shifted";
    var decomposition = args.Length > 4 && args[4] == "none" ? Decomposition.None : Decomposition.Canonical;
    var settings = new Settings(shifted ? 4 : 3, decomposition, shifted);
    string? prev = null;
    int lines = 0, bad = 0;
    var sw = Stopwatch.StartNew();
    foreach (var raw in File.ReadLines(args[2]))
    {
        var l = raw;
        var semi = l.IndexOf(';');
        if (semi >= 0)
        {
            l = l[..semi];
        }
        if (l.Length == 0 || l[0] == '#' || l.Trim().Length == 0)
        {
            continue;
        }
        var s = Engine.FromCodePoints(l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray());
        lines++;
        if (prev is not null)
        {
            var c = e.Compare(prev, s, settings);
            if (c == 0)
            {
                // Ties are broken by the code points of the NFD form (the identical level).
                var a = Normalizer.Decompose(Engine.CodePoints(prev), false);
                var b = Normalizer.Decompose(Engine.CodePoints(s), false);
                c = 0;
                for (var i = 0; i < Math.Min(a.Length, b.Length) && c == 0; i++)
                {
                    c = a[i].CompareTo(b[i]);
                }
                if (c == 0)
                {
                    c = a.Length.CompareTo(b.Length);
                }
            }
            if (c > 0)
            {
                bad++;
                if (bad <= 15)
                {
                    Console.WriteLine($"ORDER {string.Join(' ', Engine.CodePoints(prev).Select(x => x.ToString("X4", CultureInfo.InvariantCulture)))} > {string.Join(' ', Engine.CodePoints(s).Select(x => x.ToString("X4", CultureInfo.InvariantCulture)))}");
                }
            }
        }
        prev = s;
    }
    Console.WriteLine($"{Path.GetFileName(args[2])} {args[3]}: {lines - 1 - bad}/{lines - 1} ordered pairs right ({sw.ElapsedMilliseconds} ms)");
}

if (cmd == "icu")
{
    // icu <tables dir> <corpus> <oracle>: the engine with ICU's exported tables against ucol_strcoll.
    var dir = args[1];
    var corpus = File.ReadAllLines(args[2]).Select(Unesc).ToArray();
    var n = corpus.Length;
    var engines = new Dictionary<string, Engine>();
    using var oracle = new StreamReader(args[3]);
    string? line;
    var perMode = new List<string>();
    long total = 0, bad = 0;
    var shown = new Dictionary<string, int>();
    while ((line = oracle.ReadLine()) is not null)
    {
        var mode = line[5..].Split(':');
        if (!engines.TryGetValue(mode[0], out var e))
        {
            engines[mode[0]] = e = new Engine(Table.Load(Path.Combine(dir, "icu-" + mode[0] + ".txt")));
        }
        var settings = new Settings(int.Parse(mode[1], CultureInfo.InvariantCulture), Decomposition.Canonical, mode[2] == "s");
        var signs = oracle.ReadLine()!;
        long mt = 0, mb = 0;
        for (var k = 0; k < n; k++)
        {
            foreach (var (off, pos) in new[] { (1, k), (37, n + 1 + k) })
            {
                var got = Sign(e.Compare(corpus[k], corpus[(k + off) % n], settings));
                mt++;
                if (got != signs[pos])
                {
                    mb++;
                    var key = mode[0] + ":" + mode[1] + mode[2];
                    shown[key] = shown.GetValueOrDefault(key) + 1;
                    if (shown[key] <= 3)
                    {
                        Console.WriteLine($"cmp {line[5..]} \"{Esc(corpus[k])}\" vs \"{Esc(corpus[(k + off) % n])}\": icu {signs[pos]} engine {got}");
                    }
                }
            }
        }
        total += mt;
        bad += mb;
        perMode.Add($"{line[5..],-22} {mt - mb}/{mt}");
    }
    foreach (var m in perMode)
    {
        Console.WriteLine(m);
    }
    Console.WriteLine($"TOTAL {total - bad}/{total} ({100.0 * (total - bad) / total:F4}%)");
}

if (cmd == "glibc")
{
    // glibc <tables dir> <UTF-8 corpus> <oracle>: the engine with strxfrm-exported tables against
    // strcoll and against strcmp of strxfrm (which glibc doesn't always keep in step).
    var dir = args[1];
    var corpus = File.ReadAllLines(args[2], Encoding.UTF8);
    var n = corpus.Length;
    using var oracle = new StreamReader(args[3]);
    string? line;
    long total = 0, badColl = 0, badXfrm = 0;
    while ((line = oracle.ReadLine()) is not null)
    {
        var loc = line[5..].Replace(".UTF-8", "", StringComparison.Ordinal);
        var e = new Engine(Table.Load(Path.Combine(dir, "glibc-" + loc + ".txt")));
        var settings = new Settings(4, Decomposition.None);
        var coll = oracle.ReadLine()!;
        var xfrm = oracle.ReadLine()!;
        long mt = 0, mc = 0, mx = 0;
        var shown = 0;
        for (var k = 0; k < n; k++)
        {
            foreach (var (off, pos) in new[] { (1, k), (37, n + 1 + k) })
            {
                var got = Sign(e.Compare(corpus[k], corpus[(k + off) % n], settings));
                mt++;
                if (got != coll[pos])
                {
                    mc++;
                }
                if (got != xfrm[pos])
                {
                    mx++;
                    if (shown++ < 3)
                    {
                        Console.WriteLine($"cmp {loc} \"{Esc(corpus[k])}\" vs \"{Esc(corpus[(k + off) % n])}\": strxfrm {xfrm[pos]} strcoll {coll[pos]} engine {got}");
                    }
                }
            }
        }
        total += mt;
        badColl += mc;
        badXfrm += mx;
        Console.WriteLine($"{loc,-8} strcoll {mt - mc}/{mt}  strxfrm {mt - mx}/{mt}");
    }
    Console.WriteLine($"TOTAL strcoll {total - badColl}/{total} ({100.0 * (total - badColl) / total:F4}%)  strxfrm {total - badXfrm}/{total} ({100.0 * (total - badXfrm) / total:F4}%)");
}

if (cmd == "sortkey")
{
    // sortkey <table> <strength> <escaped string>...: the engine's sort key, level by level.
    var e = new Engine(Table.Load(args[1]));
    var settings = new Settings(int.Parse(args[2], CultureInfo.InvariantCulture), Decomposition.None);
    foreach (var a in args[3..])
    {
        var key = e.SortKey(Unesc(a), settings);
        Console.WriteLine(a + "  " + string.Join(" | ", key.Select(l => string.Join(" ", l.Select(w => w.ToString("X", CultureInfo.InvariantCulture))))));
    }
}

if (cmd == "check")
{
    // check <table prefix path> <UTF-8 corpus> <oracle> <strength> <none|nfd> [shifted]: one sign line per mode.
    var corpus = File.ReadAllLines(args[2], Encoding.UTF8);
    var n = corpus.Length;
    var settings = new Settings(int.Parse(args[4], CultureInfo.InvariantCulture), args[5] == "nfd" ? Decomposition.Canonical : Decomposition.None, args.Length > 6 && args[6] == "shifted");
    using var oracle = new StreamReader(args[3]);
    string? line;
    long total = 0, bad = 0;
    while ((line = oracle.ReadLine()) is not null)
    {
        var loc = line[5..];
        var e = new Engine(Table.Load(args[1] + loc + ".txt"));
        var signs = oracle.ReadLine()!;
        long mt = 0, mb = 0;
        var shown = 0;
        for (var k = 0; k < n; k++)
        {
            foreach (var (off, pos) in new[] { (1, k), (37, n + 1 + k) })
            {
                var got = Sign(e.Compare(corpus[k], corpus[(k + off) % n], settings));
                mt++;
                if (got != signs[pos])
                {
                    mb++;
                    if (shown++ < 3)
                    {
                        Console.WriteLine($"cmp {loc} \"{Esc(corpus[k])}\" vs \"{Esc(corpus[(k + off) % n])}\": oracle {signs[pos]} engine {got}");
                    }
                }
            }
        }
        total += mt;
        bad += mb;
        Console.WriteLine($"{loc,-8} {mt - mb}/{mt}");
    }
    Console.WriteLine($"TOTAL {total - bad}/{total} ({100.0 * (total - bad) / total:F4}%)");
}
