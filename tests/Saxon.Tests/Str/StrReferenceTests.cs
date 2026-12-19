// New in the port: checks Sagain.Str against Saxon-HE's own Java. tools/reference/StrReference.java
// runs the Java net.sf.saxon.str classes on StrReference.inputs.txt and wrote what they answer
// to StrReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same operations on the port, in the same order and format, and expects the
// same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Str;

namespace Sagain.Tests.Str;

public class StrReferenceTests
{
    private readonly List<string> _out = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Str");
        var inputs = File.ReadAllLines(Path.Combine(dir, "StrReference.inputs.txt"), Encoding.UTF8)
            .Where(line => !line.StartsWith("#", StringComparison.Ordinal))
            .Select(Parse)
            .ToList();
        var expected = File.ReadAllLines(Path.Combine(dir, "StrReference.expected.txt"), Encoding.UTF8);

        Generate(inputs);

        var mismatches = new List<string>();
        for (var i = 0; i < Math.Max(expected.Length, _out.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < _out.Count ? _out[i] : "(nothing)";
            if (e != a && mismatches.Count < 30)
            {
                mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
            }
        }
        Assert.True(mismatches.Count == 0, $"{mismatches.Count}+ differences from the Java:\n" + string.Join("\n", mismatches));
        Assert.Equal(expected.Length, _out.Count);
    }

    private void Generate(List<int[]> inputs)
    {
        for (var i = 0; i < inputs.Count; i++)
        {
            var cps = inputs[i];
            foreach (var rep in Reps(cps).Keys)
            {
                Describe($"[{i}] {rep}", cps, () => Reps(cps)[rep]);
            }
            Strings($"[{i}]", cps);
        }

        for (var i = 0; i < inputs.Count; i++)
        {
            for (var j = 0; j < inputs.Count; j++)
            {
                var a = inputs[i];
                var b = inputs[j];
                foreach (var rep in Reps(a).Keys)
                {
                    var p = $"[{i}] {rep} vs [{j}] ";
                    if (Reps(b).ContainsKey(rep))
                    {
                        Pair(p + rep, () => Reps(a)[rep], () => Reps(b)[rep]);
                    }
                    Pair(p + "Twine24", () => Reps(a)[rep], () => new Twine24(b));
                }
            }
        }

        Others();
    }

    // Each way of making a UnicodeString of the given code points, by name (the Java's names).
    private static Dictionary<string, UnicodeString> Reps(int[] cps)
    {
        var m = new Dictionary<string, UnicodeString>();
        var s = DotNetString(cps);
        var max = cps.Length == 0 ? 0 : cps.Max();
        m["StringView.of"] = StringView.Of(s);
        m["StringView.tidy"] = StringView.Tidy(s);
        m["Twine24"] = new Twine24(cps);
        if (max <= 255)
        {
            m["Twine8"] = new Twine8(cps.Select(cp => (byte)cp).ToArray());
            m["Latin1"] = Latin1.Of(s);
        }
        if (max <= 0xFFFF)
        {
            var chars = s.ToCharArray();
            m["Twine16"] = new Twine16(chars, 0, chars.Length);
            m["BMPString"] = BmpString.Of(s);
        }
        var z = ZenoString.Empty;
        foreach (var cp in cps)
        {
            z = z.ConcatZeno(new UnicodeChar(cp));
        }
        m["ZenoString"] = z;
        m["UnicodeBuilder"] = new UnicodeBuilder().Append(s).ToUnicodeString();
        var tb = TwineBuilder.Make(2);
        foreach (var cp in cps)
        {
            tb = tb.Append(cp);
        }
        m["TwineBuilder"] = tb.ToUnicodeString();
        m["Slice"] = StringView.Tidy("<<" + s + ">>").Substring(2, cps.Length + 2);
        if (cps.Length > 0)
        {
            m["SegmentedString"] = SegmentedString.Of(new Twine24(cps));
        }
        return m;
    }

    private void Describe(string p, int[] cps, Func<UnicodeString> make)
    {
        var len = cps.Length;
        Run(p + " class", () => ClassName(make()));
        Run(p + " length", () => make().Length);
        Run(p + " length32", () => make().Length32);
        Run(p + " isEmpty", () => make().IsEmpty);
        Run(p + " width", () => make().Width);
        Run(p + " toString", () => StringTool.DiagnosticDisplay(make().ToString()));
        Run(p + " codePoints", () => Hex(make().CodePoints()));
        for (var k = -1; k <= len; k++)
        {
            var index = k;
            Run($"{p} codePointAt({k})", () => make().CodePointAt(index));
        }
        Run(p + " hashCode", () => make().GetHashCode());
        Run(p + " longHashCode", () => make().LongHashCode());
        Run(p + " collationKey", () => Convert.ToBase64String(make().GetCodepointCollationKey()));
        Run(p + " tidy", () => ClassName(make().Tidy()));
        Run(p + " economize", () => Show(make().Economize()));

        var sought = cps.Distinct().ToList();
        sought.Add(0x10FFFF);
        sought.Add(-1);
        long[] froms = [-1, 0, 1, len - 1, len, len + 1];
        foreach (var cp in sought)
        {
            Run($"{p} indexOf({cp})", () => make().IndexOf(cp));
            foreach (var from in froms)
            {
                Run($"{p} indexOf({cp},{from})", () => make().IndexOf(cp, from));
            }
        }
        foreach (var from in new long[] { -1, 0, 1, len })
        {
            Run($"{p} indexWhere({from})", () => make().IndexWhere(c => c == ' ' || c > 0xFFFF, from));
        }

        List<int[]> subs = [[], ['z', 'z']];
        if (len >= 1)
        {
            subs.Add(cps.Take(1).ToArray());
            subs.Add(cps.Skip(len - 1).ToArray());
        }
        if (len >= 3)
        {
            subs.Add(cps.Skip(1).Take(2).ToArray());
        }
        foreach (var sub in subs)
        {
            var name = StringTool.DiagnosticDisplay(DotNetString(sub));
            foreach (var from in new long[] { -1, 0, 1, len })
            {
                Run($"{p} indexOf(\"{name}\",{from})", () => make().IndexOf(StringView.Tidy(DotNetString(sub)), from));
            }
            foreach (var offset in new long[] { -1, 0, 1, len, len + 1 })
            {
                Run($"{p} hasSubstring(\"{name}\",{offset})", () => make().HasSubstring(StringView.Tidy(DotNetString(sub)), offset));
            }
        }

        long[][] ranges = [[0, len], [0, 0], [1, len], [0, len - 1], [1, 2], [len, len], [-1, 1], [2, 1], [0, len + 1]];
        foreach (var r in ranges)
        {
            Run($"{p} substring({r[0]},{r[1]})", () => Show(make().Substring(r[0], r[1])));
        }
        Run(p + " substring(1)", () => Show(make().Substring(1)));
        Run(p + " prefix(1)", () => Show(make().Prefix(1)));
    }

    private void Strings(string p, int[] cps)
    {
        var s = DotNetString(cps);
        Run(p + " StringTool.getStringLength", () => StringTool.GetStringLength(s));
        Run(p + " StringTool.getWidth", () => StringTool.GetWidth(s));
        Run(p + " StringTool.containsSurrogates", () => StringTool.ContainsSurrogates(s));
        Run(p + " StringTool.fromCharSequence", () => Show(StringTool.FromCharSequence(s)));
        Run(p + " StringTool.fromCodePoints", () => Show(StringTool.FromCodePoints(cps, cps.Length)));
        Run(p + " StringTool.codePoints", () => Hex(StringTool.CodePoints(s)));
        Run(p + " StringTool.lastCodePoint", () => StringTool.LastCodePoint(new Twine24(cps)));
        Run(p + " StringTool.lastIndexOf(a)", () => StringTool.LastIndexOf(new Twine24(cps), 'a'));
        Run(p + " StringTool.expand", () => Hex(StringTool.Expand(StringView.Tidy(s))));
        var chars = s.ToCharArray();
        Run(p + " StringTool.compress(ws)", () => ShowCompressed(StringTool.Compress(chars, 0, chars.Length, true)));
        Run(p + " StringTool.compress", () => ShowCompressed(StringTool.Compress(chars, 0, chars.Length, false)));
        if (chars.Length >= 2)
        {
            Run(p + " StringTool.compress(1,len-1,ws)", () => ShowCompressed(StringTool.Compress(chars, 1, chars.Length - 1, true)));
        }
    }

    private void Pair(string p, Func<UnicodeString> a, Func<UnicodeString> b)
    {
        Run(p + " compareTo", () => Math.Sign(a().CompareTo(b())));
        Run(p + " equals", () => a().Equals(b()));
        Run(p + " sameHash", () => a().GetHashCode() == b().GetHashCode());
        Run(p + " concat", () => Show(a().Concat(b())));
    }

    private void Others()
    {
        foreach (var v in new[] { 0, 1, -1, 42, -42, 1234567890123L, long.MaxValue, long.MinValue })
        {
            Run($"fromLong({v})", () => Show(UnicodeString.FromLong(v)));
        }

        const string ws = "\n\n    \t\r  ";
        var cw = StringTool.Compress(ws.ToCharArray(), 0, ws.Length, true);
        Run("CompressedWhitespace class", () => ClassName(cw));
        Run("CompressedWhitespace value", () => ((CompressedWhitespace)cw).CompressedValue);
        Run("CompressedWhitespace length", () => cw.Length);
        Run("CompressedWhitespace codePoints", () => Hex(cw.CodePoints()));
        for (var k = -1; k <= ws.Length; k++)
        {
            var index = k;
            Run($"CompressedWhitespace codePointAt({k})", () => cw.CodePointAt(index));
        }
        Run("CompressedWhitespace uncompress", () => Show(((CompressedWhitespace)cw).Uncompress()));
        Run("CompressedWhitespace equals Twine8", () => cw.Equals(StringView.Tidy(ws)));
        Run("CompressedWhitespace equals itself", () => cw.Equals(new CompressedWhitespace(((CompressedWhitespace)cw).CompressedValue)));
        Run("CompressedWhitespace hashCode", () => cw.GetHashCode());
        Run("CompressedWhitespace substring(1,5)", () => Show(cw.Substring(1, 5)));
        Run("CompressedWhitespace indexOf(9)", () => cw.IndexOf(9));
        const string tooMany = " \n \n \n \n \n";
        Run("compress(9 runs)", () => Show(StringTool.Compress(tooMany.ToCharArray(), 0, tooMany.Length, true)));
        var longRun = new string(' ', 70);
        Run("compress(70 spaces)", () => ShowCompressed(StringTool.Compress(longRun.ToCharArray(), 0, 70, true)));

        var iw = IndentWhitespace.Of(2, 3);
        Run("IndentWhitespace length", () => iw.Length);
        Run("IndentWhitespace toString", () => StringTool.DiagnosticDisplay(iw.ToString()));
        Run("IndentWhitespace codePoints", () => Hex(iw.CodePoints()));
        for (var k = 0; k < 5; k++)
        {
            var index = k;
            Run($"IndentWhitespace codePointAt({k})", () => iw.CodePointAt(index));
        }
        Run("IndentWhitespace uncompress", () => Show(iw.Uncompress()));
        Run("IndentWhitespace equals", () => iw.Equals(StringView.Tidy("\n\n   ")));
        Run("IndentWhitespace hashCode", () => iw.GetHashCode());

        var z = ZenoString.Empty;
        for (var k = 0; k < 300; k++)
        {
            z = z.ConcatZeno(new UnicodeChar('a' + (k % 26)));
            if (k % 37 == 0)
            {
                var zz = z;
                Run($"ZenoString chars {k + 1} segments", () => JavaList(zz.DebugSegmentLengths()));
            }
        }
        var words = ZenoString.Empty;
        var text = "In a hole in the ground there lived a hobbit. Not a nasty, dirty, wet hole".Split(' ');
        for (var k = 0; k < 40; k++)
        {
            words = words.ConcatZeno(StringView.Tidy(text[k % text.Length] + " "));
        }
        var w = words;
        Run("ZenoString words segments", () => JavaList(w.DebugSegmentLengths()));
        Run("ZenoString words substring(10,180)", () => Show(w.Substring(10, 180)));
        Run("ZenoString words substring(100,103)", () => Show(w.Substring(100, 103)));
        Run("ZenoString words indexOf(\"hobbit\",0)", () => w.IndexOf(StringView.Tidy("hobbit"), 0));
        Run("ZenoString words indexOf(\"hobbit\",50)", () => w.IndexOf(StringView.Tidy("hobbit"), 50));
        Run("ZenoString words hashCode", () => w.GetHashCode());
        Run("ZenoString words economize", () => ClassName(w.Economize()));
        Run("ZenoString words insert(3)", () => Show(w.Insert(3, StringView.Tidy("\u03A9\U0001F600")).Substring(0, 10)));
        Run("ZenoString words replace(0)", () => Show(w.Replace(0, StringView.Tidy("Out")).Substring(0, 10)));
        var twoZenos = ZenoString.Of(StringView.Tidy("abc")).ConcatZeno(ZenoString.Of(StringView.Tidy("\u00E9\u03A9")));
        Run("ZenoString of Zenos segments", () => JavaList(twoZenos.DebugSegmentLengths()));
        Run("ZenoString of Zenos", () => Show(twoZenos));

        var big = new UnicodeBuilder();
        for (var k = 0; k < 70000; k++)
        {
            big.Append(k == 66000 ? 0x1F600 : 'a' + (k % 26));
        }
        big.Append(StringView.Tidy(new string('\u00E9', 70000)));
        var bs = big.ToUnicodeString();
        Run("UnicodeBuilder big class", () => ClassName(bs));
        Run("UnicodeBuilder big length", () => bs.Length);
        Run("UnicodeBuilder big width", () => bs.Width);
        Run("UnicodeBuilder big hashCode", () => bs.GetHashCode());
        Run("UnicodeBuilder big longHashCode", () => bs.LongHashCode());
        foreach (var k in new long[] { 0, 65535, 65536, 66000, 69999, 70000, 139999 })
        {
            Run($"UnicodeBuilder big codePointAt({k})", () => bs.CodePointAt(k));
        }
        Run("UnicodeBuilder big indexOf(1F600)", () => bs.IndexOf(0x1F600));
        Run("UnicodeBuilder big indexOf(e9,1000)", () => bs.IndexOf(0xe9, 1000));
        Run("UnicodeBuilder big indexOf(e9,80000)", () => bs.IndexOf(0xe9, 80000));
        Run("UnicodeBuilder big substring(65530,65540)", () => Show(bs.Substring(65530, 65540)));
        Run("UnicodeBuilder big substring(65990,66010)", () => Show(bs.Substring(65990, 66010)));
        Run("UnicodeBuilder big substring(1,139999)", () => bs.Substring(1, 139999).Length);
        Run("UnicodeBuilder big economize", () => ClassName(bs.Economize()));
        Run("UnicodeBuilder big equals", () => bs.Equals(SegmentedString.Of(new Twine24(StringTool.Expand(bs)))));
        Run("UnicodeBuilder big concat", () =>
        {
            var c = bs.Concat(StringView.Tidy("xyz"));
            return $"{ClassName(c)} {c.Length} {c.CodePointAt(140001)}";
        });
    }

    // Helpers: formatting as the Java's String.valueOf and friends do.

    private void Run(string label, Func<object> op)
    {
        string result;
        try
        {
            result = op() switch
            {
                bool b => b ? "true" : "false",
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                var o => o.ToString() ?? "null",
            };
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException
                                      or IndexOutOfRangeException or NullReferenceException)
        {
            result = "error";
        }
        _out.Add(label + "\t" + result);
    }

    private static string ClassName(UnicodeString s) => s.GetType().Name switch
    {
        "BmpString" => "BMPString", // renamed in the port
        var name => name,
    };

    private static string Show(UnicodeString s) => ClassName(s) + ":" + StringTool.DiagnosticDisplay(s.ToString());

    private static string ShowCompressed(UnicodeString s) =>
        s is CompressedWhitespace cw ? "CompressedWhitespace:" + cw.CompressedValue.ToString("x", CultureInfo.InvariantCulture) : Show(s);

    private static string Hex(IEnumerable<int> cps) => string.Join(" ", cps.Select(cp => cp.ToString("x", CultureInfo.InvariantCulture)));

    private static string JavaList(IEnumerable<long> values) => "[" + string.Join(", ", values) + "]";

    private static string DotNetString(int[] cps)
    {
        var sb = new StringBuilder();
        foreach (var cp in cps)
        {
            sb.Append(char.ConvertFromUtf32(cp));
        }
        return sb.ToString();
    }

    // An input line: characters as they are, except \u{hex} for any code point.
    private static int[] Parse(string line)
    {
        var cps = new List<int>();
        for (var k = 0; k < line.Length;)
        {
            if (string.CompareOrdinal(line, k, "\\u{", 0, 3) == 0)
            {
                var close = line.IndexOf('}', k);
                cps.Add(int.Parse(line.Substring(k + 3, close - k - 3), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                k = close + 1;
            }
            else
            {
                var cp = char.ConvertToUtf32(line, k);
                cps.Add(cp);
                k += cp > 0xFFFF ? 2 : 1;
            }
        }
        return [.. cps];
    }
}
