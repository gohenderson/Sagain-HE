// Spike: the port's java.text collator against the table-driven engine, on the same strings.
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

static string Unesc(string s)
{
    var sb = new StringBuilder();
    for (var i = 0; i < s.Length; i++)
    {
        if (s[i] == '\\') { sb.Append((char)int.Parse(s.AsSpan(i + 2, 4), NumberStyles.HexNumber)); i += 5; }
        else sb.Append(s[i]);
    }
    return sb.ToString();
}
var strings = File.ReadAllLines(args[0]).Select(Unesc).ToArray();
var asm = typeof(Saxon.Api.Processor).Assembly;
const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
var provider = asm.GetType("Saxon.JavaText.CollatorProvider")!;
var rbcType = asm.GetType("Saxon.JavaText.RuleBasedCollator")!;
var tableType = asm.GetType("DataCollation.Table")!;
var engineType = asm.GetType("DataCollation.Engine")!;
var settingsType = asm.GetType("DataCollation.Settings")!;
asm.GetType("DataCollation.Normalizer")!.GetMethod("Load", All)!.Invoke(null, [args[1] + "/unicode/ucd-norm.txt"]);
foreach (var (lang, table) in new[] { ("", "root"), ("de", "root"), ("sv", "sv"), ("ja", "ja"), ("th", "th") })
{
    foreach (var (strength, decomp) in new[] { (2, 0), (2, 1), (3, 1) })
    {
        var rbc = provider.GetMethod("GetInstance", All)!.Invoke(null, [lang, ""])!;
        rbcType.GetProperty("Strength", All)!.SetValue(rbc, strength);
        rbcType.GetProperty("Decomposition", All)!.SetValue(rbc, decomp);
        var portCmp = rbcType.GetMethod("Compare", All, [typeof(string), typeof(string)])!.CreateDelegate<Func<string?, string?, int>>(rbc);
        var portKey = rbcType.GetMethod("GetCollationKey", All, [typeof(string)])!.CreateDelegate<Func<string, byte[]>>(rbc);
        var tbl = tableType.GetMethod("Load", All)!.Invoke(null, [args[1] + "/jdk/jdk-" + table + ".txt"]);
        var eng = Activator.CreateInstance(engineType, All, null, [tbl], null)!;
        var settings = settingsType.GetMethod("FromJdk", All)!.Invoke(null, [strength, decomp])!;
        var cmpM = engineType.GetMethod("Compare", All)!;
        var keyM = engineType.GetMethod("JdkKey", All)!;
        // A typed delegate over the engine's Compare(string, string, Settings).
        var engCmpRaw = (Delegate)cmpM.CreateDelegate(typeof(Func<,,,>).MakeGenericType(typeof(string), typeof(string), settingsType, typeof(int)), eng);
        var engKeyRaw = (Delegate)keyM.CreateDelegate(typeof(Func<,,>).MakeGenericType(typeof(string), settingsType, typeof(byte[])), eng);
        Func<string, string, int> engCmp = (a, b) => (int)engCmpRaw.DynamicInvoke(a, b, settings)!;
        Func<string, byte[]> engKey = a => (byte[])engKeyRaw.DynamicInvoke(a, settings)!;
        // DynamicInvoke is slow: build closed delegates with expression trees instead.
        var pa = System.Linq.Expressions.Expression.Parameter(typeof(string));
        var pb = System.Linq.Expressions.Expression.Parameter(typeof(string));
        engCmp = System.Linq.Expressions.Expression.Lambda<Func<string, string, int>>(System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Constant(eng), cmpM, pa, pb, System.Linq.Expressions.Expression.Constant(settings)), pa, pb).Compile();
        engKey = System.Linq.Expressions.Expression.Lambda<Func<string, byte[]>>(System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Constant(eng), keyM, pa, System.Linq.Expressions.Expression.Constant(settings)), pa).Compile();
        var n = strings.Length;
        double Time(Action a) { a(); var best = double.MaxValue; for (var r = 0; r < 5; r++) { var sw = Stopwatch.StartNew(); a(); best = Math.Min(best, sw.Elapsed.TotalMilliseconds); } return best; }
        var pairs = 4 * n;
        int sink = 0;
        var pc = Time(() => { for (var k = 0; k < pairs; k++) sink += portCmp(strings[k % n], strings[(k * 7 + 1) % n]); });
        var ec = Time(() => { for (var k = 0; k < pairs; k++) sink += engCmp(strings[k % n], strings[(k * 7 + 1) % n]); });
        var pk = Time(() => { foreach (var s in strings) sink += portKey(s).Length; });
        var ek = Time(() => { foreach (var s in strings) sink += engKey(s).Length; });
        var ps = Time(() => { var c = (string[])strings.Clone(); Array.Sort(c, (a, b) => portCmp(a, b)); });
        var es = Time(() => { var c = (string[])strings.Clone(); Array.Sort(c, (a, b) => engCmp(a, b)); });
        Console.WriteLine($"{(lang == "" ? "root" : lang),-4} s{strength} d{decomp}: compare {pairs / pc * 1000 / 1e6:F2} vs {pairs / ec * 1000 / 1e6:F2} M/s ({ec / pc:F2}x time)  key {n / pk * 1000 / 1e6:F2} vs {n / ek * 1000 / 1e6:F2} M/s ({ek / pk:F2}x)  sort {ps:F0} vs {es:F0} ms ({es / ps:F2}x)   [port vs engine]");
    }
}
