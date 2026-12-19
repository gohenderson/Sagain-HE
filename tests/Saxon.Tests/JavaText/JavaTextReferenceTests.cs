// New in the port: checks the port's stand-ins for java.text.Normalizer and
// java.text.RuleBasedCollator (src/Saxon/JavaText), and the collations Saxon builds on them,
// against the JDK's own and Saxon-HE's own Java. tools/reference/JavaTextReference.java ran them
// on JavaTextReference.inputs.txt and wrote what they answer to JavaTextReference.expected.txt
// (CI's Java job checks that file is still what the Java says). This runs the same operations
// on the port, in the same order and format, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Expr.Sort;
using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Tests.JavaText;

public class JavaTextReferenceTests
{
    private const ulong Seed = 0xcbf29ce484222325UL;

    // Strength and decomposition, as java.text.Collator numbers them.
    private static readonly (int Strength, int Decomposition)[] Modes =
        [(2, 0), (0, 0), (1, 0), (3, 0), (2, 1), (3, 1), (1, 2), (3, 2)];

    private static readonly NormalizationForm[] Forms =
        [NormalizationForm.FormC, NormalizationForm.FormD, NormalizationForm.FormKC, NormalizationForm.FormKD];

    private readonly List<string> _out = [];
    private readonly List<string> _strings = [];
    private readonly List<string> _needles = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/JavaText");
        var expected = File.ReadAllLines(Path.Combine(dir, "JavaTextReference.expected.txt"), Encoding.UTF8);

        Generate(File.ReadAllLines(Path.Combine(dir, "JavaTextReference.inputs.txt"), Encoding.UTF8));

        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, _out.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < _out.Count ? _out[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 40)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {Shorten(e)}\n  port: {Shorten(a)}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }

    private static string Shorten(string s) => s.Length <= 400 ? s : s.Substring(0, 400) + "…";

    private void Generate(string[] lines)
    {
        var locales = new List<string[]>();
        var rules = new List<string>();
        var uris = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            var rest = line.Length > 2 ? line.Substring(2) : "";
            switch (line[0])
            {
                case 's':
                    _strings.Add(Unescape(rest));
                    break;
                case 'n':
                    _needles.Add(Unescape(rest));
                    break;
                case 'l':
                    locales.Add(rest.Split(' '));
                    break;
                case 'r':
                    rules.Add(Unescape(rest));
                    break;
                case 'u':
                    uris.Add(rest);
                    break;
                default:
                    throw new ArgumentException(line);
            }
        }
        Normalization();
        foreach (var l in locales)
        {
            var c = CollatorProvider.GetInstance(l[0] == "-" ? "" : l[0], l[1] == "-" ? "" : l[1]);
            Emit("locale", $"{l[0]} {l[1]} {c.Strength} {c.Decomposition} {Hex(Hash(Seed, c.Rules))}");
            foreach (var (strength, decomposition) in Modes)
            {
                c.Strength = strength;
                c.Decomposition = decomposition;
                Collate($"l {l[0]} {l[1]} {strength} {decomposition}", c, strength == 2 && decomposition == 0);
            }
        }
        for (var i = 0; i < rules.Count; i++)
        {
            RuleBasedCollator c;
            try
            {
                c = new RuleBasedCollator(rules[i]);
            }
            catch (CollationRuleException e)
            {
                Emit("rules " + i, e.JavaFailsOtherwise ? "ERR (not a ParseException)" : "ERR " + e.Message);
                continue;
            }
            Emit("rules " + i, c.Strength + " " + c.Decomposition);
            Collate("r " + i + " 2 1", c, true);
            c.Strength = Collator.Identical;
            c.Decomposition = Collator.NoDecomposition;
            Collate("r " + i + " 3 0", c, false);
        }
        var config = new Configuration();
        foreach (var uri in uris)
        {
            SaxonCollation(config, uri);
        }
    }

    private void Emit(string operation, string result) => _out.Add(operation + "\t" + result);

    private static string Unescape(string s)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\')
            {
                sb.Append((char)int.Parse(s.Substring(i + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                i += 5;
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    private static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s)
        {
            if (c > 0x20 && c < 0x7f && c != '\\')
            {
                sb.Append(c);
            }
            else
            {
                sb.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
        }
        return sb.ToString();
    }

    // FNV-1a, 64 bits.
    private static ulong Hash(ulong h, int b) => unchecked((h ^ (uint)(b & 0xff)) * 0x100000001b3UL);

    private static ulong Hash(ulong h, string s)
    {
        foreach (var c in s)
        {
            h = Hash(h, c >> 8);
            h = Hash(h, c);
        }
        return Hash(h, 0xff);
    }

    private static ulong Hash(ulong h, byte[] bytes)
    {
        foreach (var b in bytes)
        {
            h = Hash(h, b);
        }
        return Hash(h, 0xff);
    }

    private static string Hex(ulong h) => h.ToString("x16", CultureInfo.InvariantCulture);

    private static char Sign(int c) => c < 0 ? '<' : c > 0 ? '>' : '=';

    private static string CodePoint(int c) =>
        c is >= 0xD800 and <= 0xDFFF ? ((char)c).ToString() : char.ConvertFromUtf32(c);

    // ---- java.text.Normalizer ----------------------------------------------------------------

    private void Normalization()
    {
        for (var i = 0; i < _strings.Count; i++)
        {
            var sb = new StringBuilder();
            foreach (var form in Forms)
            {
                sb.Append(sb.Length == 0 ? "" : " ").Append(Escape(JavaNormalizer.Normalize(_strings[i], form)));
            }
            Emit("normalize " + i, sb.ToString());
        }

        // Every code point of planes 0 to 2 and 14, 256 to a line: alone, and among combining
        // marks. (The other planes have no characters that normalization changes.)
        for (var block = 0; block < 0xe10; block++)
        {
            if (block == 0x300)
            {
                block = 0xe00;
            }
            var sb = new StringBuilder();
            foreach (var form in Forms)
            {
                var alone = Seed;
                var among = Seed;
                for (var c = block << 8; c < (block + 1) << 8; c++)
                {
                    var s = CodePoint(c);
                    alone = Hash(alone, JavaNormalizer.Normalize(s, form));
                    among = Hash(among, JavaNormalizer.Normalize("ạ" + s + "̧́" + s + "ᆨ", form));
                }
                sb.Append(sb.Length == 0 ? "" : " ").Append(Hex(alone)).Append(' ').Append(Hex(among));
            }
            Emit("block " + block.ToString("x", CultureInfo.InvariantCulture), sb.ToString());
        }
    }

    // ---- java.text.RuleBasedCollator ---------------------------------------------------------

    private void Collate(string name, RuleBasedCollator c, bool eachKey)
    {
        var n = _strings.Count;
        var next = new StringBuilder();
        var far = new StringBuilder();
        var keys = Seed;
        for (var i = 0; i < n; i++)
        {
            var s = _strings[i];
            next.Append(Sign(c.Compare(s, _strings[(i + 1) % n])));
            far.Append(Sign(c.Compare(s, _strings[(i + 37) % n])));
            var key = c.GetCollationKey(s);
            keys = Hash(keys, key);
            if (eachKey && i % 16 == 0)
            {
                Emit("key " + name + " " + i, Hex(Hash(Seed, key)));
            }
        }
        Emit("compare " + name, next + " " + far);
        Emit("keys " + name, Hex(keys));
    }

    // ---- Saxon's collations ------------------------------------------------------------------

    private static bool HasSurrogate(string s)
    {
        foreach (var c in s)
        {
            if (char.IsSurrogate(c))
            {
                return true;
            }
        }
        return false;
    }

    private static bool WellFormed(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(c))
            {
                return false;
            }
        }
        return true;
    }

    private void SaxonCollation(Configuration config, string uri)
    {
        IStringCollator? collator;
        try
        {
            collator = config.GetCollation(uri);
        }
        catch (XPathException e)
        {
            Emit("uri " + uri, "ERR " + (e.ErrorCodeQName?.LocalPart ?? "-") + " " + e.Message);
            return;
        }
        if (collator is null)
        {
            Emit("uri " + uri, "null");
            return;
        }
        var matcher = collator;
        if (matcher is SimpleCollation simple)
        {
            matcher = simple.SubstringMatcher;
        }
        Emit("uri " + uri, matcher is ISubstringMatcher ? "matcher" : "no matcher");

        // Saxon's strings are code points: the strings with unpaired surrogates are left out.
        var strings = _strings.FindAll(WellFormed);
        var n = strings.Count;
        var next = new StringBuilder();
        var far = new StringBuilder();
        var keys = Seed;
        for (var i = 0; i < n; i++)
        {
            var s = StringView.Of(strings[i]);
            next.Append(Sign(collator.CompareStrings(s, StringView.Of(strings[(i + 1) % n]))));
            far.Append(collator.ComparesEqual(s, StringView.Of(strings[(i + 37) % n])) ? '=' : '!');
            var key = collator.GetCollationKey(s);
            keys = Hash(keys, key.AsAtomic().UnicodeStringValue.ToString());
        }
        Emit("compare " + uri, next + " " + far);
        Emit("keys " + uri, Hex(keys));

        // With decomposition (which a collation from rules has unless it says otherwise),
        // Saxon's substring matching can loop for ever (SAXON-BUGS.md), so it's left out for
        // those collations (SubstringMatchingAlwaysEnds, below, covers them).
        var decomposes = uri.Contains("normalization=yes") || uri.Contains("decomposition=standard")
            || uri.Contains("decomposition=full") || (uri.Contains("rules=") && !uri.Contains("decomposition=none"));
        if (matcher is not ISubstringMatcher m || decomposes)
        {
            return;
        }
        for (var i = 0; i < n; i += 9)
        {
            var h = strings[i];
            var s = StringView.Of(h);
            var sb = new StringBuilder();
            foreach (var needle in _needles)
            {
                var t = StringView.Of(needle);
                var flags = (m.Contains(s, t) ? 1 : 0) + (m.StartsWith(s, t) ? 2 : 0) + (m.EndsWith(s, t) ? 4 : 0);
                sb.Append(sb.Length == 0 ? "" : " ").Append(flags);

                // Saxon cuts the string at a UTF-16 offset as if it were a code point offset
                // (SAXON-BUGS.md), so these are compared only where the two are the same.
                if (!HasSurrogate(h))
                {
                    sb.Append(':').Append(m.SubstringBefore(s, t).Length).Append(':').Append(m.SubstringAfter(s, t).Length);
                }
            }
            Emit("match " + i + " " + uri, sb.ToString());
        }
    }
}
