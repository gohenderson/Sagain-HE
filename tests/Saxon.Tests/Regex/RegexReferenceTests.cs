// New in the port: checks Saxon's regular expression engine (net.sf.saxon.regex) against the
// Java. tools/reference/RegexReference.java compiled the regular expressions in
// RegexReference.inputs.txt with Saxon's Java engine, ran each on its input, and wrote what it
// gave to RegexReference.expected.txt (CI's Java job checks that file is still what the Java
// says). This does the same with the port and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tests.Regex;

public class RegexReferenceTests
{
    private static string Esc(string s)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            var c = char.ConvertToUtf32(s, i);
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                i++;
            }
            switch (c)
            {
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (c < 32 || c > 126)
                    {
                        sb.Append("\\u{").Append(c.ToString("x", CultureInfo.InvariantCulture)).Append('}');
                    }
                    else
                    {
                        sb.Append((char)c);
                    }
                    break;
            }
        }
        return sb.ToString();
    }

    private static UnicodeString Unesc(string s)
    {
        var ub = new UnicodeBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                var d = s[++i];
                switch (d)
                {
                    case 't':
                        ub.Append('\t');
                        break;
                    case 'n':
                        ub.Append('\n');
                        break;
                    case 'r':
                        ub.Append('\r');
                        break;
                    case '\\':
                        ub.Append('\\');
                        break;
                    case 'u':
                        var close = s.IndexOf('}', i);
                        ub.Append(int.Parse(s.Substring(i + 2, close - i - 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i = close;
                        break;
                    default:
                        ub.Append('\\');
                        ub.Append(d);
                        break;
                }
            }
            else
            {
                ub.Append(c);
            }
        }
        return ub.ToUnicodeString();
    }

    private static string Err(XPathException e) =>
        "!" + (e.ErrorCodeQName is null ? "" : e.ErrorCodeQName.LocalPart) + " " + e.Message;

    private static string Run(Func<string> r)
    {
        try
        {
            return r();
        }
        catch (XPathException e)
        {
            return Err(e);
        }
        catch (Exception)
        {
            return "!other";
        }
    }

    private sealed class Handler(StringBuilder sb) : IRegexMatchHandler
    {
        public void Characters(UnicodeString s) => sb.Append(s);

        public void OnGroupStart(int groupNumber) => sb.Append('<').Append(groupNumber).Append('>');

        public void OnGroupEnd(int groupNumber) => sb.Append("</").Append(groupNumber).Append('>');

        public void OnLookaheadGroup(int groupNumber, int position, UnicodeString value) =>
            sb.Append('<').Append(groupNumber).Append('@').Append(position).Append('=').Append(value).Append("/>");
    }

    private static string Analyze(ARegularExpression re, UnicodeString input)
    {
        var sb = new StringBuilder();
        var iter = re.Analyze(input);
        for (StringValue? item; (item = iter.Next()) is not null;)
        {
            if (iter.IsMatching)
            {
                sb.Append("M(");
                iter.ProcessMatchingSubstring(new Handler(sb));
                sb.Append(')');
            }
            else
            {
                sb.Append("N(").Append(item.StringValue).Append(')');
            }
        }
        return sb.ToString();
    }

    private static string Tokenize(ARegularExpression re, UnicodeString input)
    {
        var tokens = new List<string>();
        var iter = re.Tokenize(input);
        for (AtomicValue? s; (s = iter.Next()) is not null;)
        {
            if (tokens.Count == 100)
            {
                tokens.Add("...");
                break;
            }
            tokens.Add(s.StringValue);
        }
        return "[" + string.Join("|", tokens) + "]";
    }

    internal static IEnumerable<string> RunAll(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var f = line.Split('\t');
            var pattern = Unesc(f[0]);
            var flags = f.Length > 1 ? f[1] : "";
            var input = Unesc(f.Length > 2 ? f[2] : "");
            var replacement = Unesc(f.Length > 3 && f[3].Length != 0 ? f[3] : "[$0]");
            var language = f.Length > 4 ? f[4] : "XP31/XSD11";
            ARegularExpression re;
            string? failure = null;
            try
            {
                re = new ARegularExpression(pattern, flags, language, new List<string>(), null);
            }
            catch (XPathException e)
            {
                failure = Esc(Err(e));
                re = null!;
            }
            catch (Exception)
            {
                failure = "!other";
                re = null!;
            }
            if (failure is not null)
            {
                yield return line + "\t" + failure;
                continue;
            }
            var results = new List<string>
            {
                Run(() => re.Matches(input) ? "true" : "false"),
                Run(() => re.ContainsMatch(input) ? "true" : "false"),
                re.Matches(EmptyUnicodeString.Instance) ? "-" : Run(() => Tokenize(re, input)),
                Run(() => re.Replace(input, replacement).ToString()),
                Run(() => Analyze(re, input)),
            };
            yield return line + "\t" + string.Join("\t", results.Select(Esc));
        }
    }

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Regex");
        var expected = File.ReadAllLines(Path.Combine(dir, "RegexReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "RegexReference.inputs.txt"), Encoding.UTF8);
        var actual = RunAll(inputs).ToList();
        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, actual.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < actual.Count ? actual[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 60)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }
}
