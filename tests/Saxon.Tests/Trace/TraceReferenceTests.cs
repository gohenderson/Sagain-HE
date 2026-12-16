// New in the port: checks the trace listeners against Saxon-HE's own Java.
// tools/reference/CommandLineReference.java ran each command of TraceReference.inputs.txt
// (net.sf.saxon.Transform or net.sf.saxon.Query with -T, -TC and the like, in the directory
// TraceReference) and wrote its exit code, standard output, standard error and output file to
// TraceReference.expected.txt. This runs the same commands in the port and expects the same,
// apart from the columns (below) and the Java bugs the port doesn't keep (SAXON-BUGS.md).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Cmd;
using Sagain.Tests.Cmd;

namespace Sagain.Tests.Trace;

[Collection(nameof(CurrentDirectoryTests))]
public class TraceReferenceTests
{
    // The port's parser puts an element at its name, not the end of its start tag, and a text
    // node where it starts, not where it ends (ARCHITECTURE.md, tree.tiny), so columns, and the
    // lines of text nodes in the source, aren't compared.
    private static readonly System.Text.RegularExpressions.Regex Column =
        new("column=\"-?\\d+\"|column -?\\d+", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly System.Text.RegularExpressions.Regex TextLine =
        new("(node=\"[^\"]*text\\(\\)\\[\\d+\\]\") line=\"\\d+\"", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static string Normalize(string s) => TextLine.Replace(Column.Replace(s, "column=?"), "$1 line=?");

    // Where the port answers differently, and why: TraceReference.differences.txt holds the
    // port's answer (normalized as above), each after the comment lines that say why.
    private static Dictionary<string, string> Differences()
    {
        var d = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "TraceReference.differences.txt")))
        {
            if (line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal))
            {
                d.Add(line.Substring(0, line.IndexOf(": ", StringComparison.Ordinal)), line);
            }
        }
        return d;
    }

    private static string Dir => Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Trace");

    [Fact]
    public void TraceListenersDoAsTheJavaDoes()
    {
        var got = CommandLineReferenceTests.RunAll(
            File.ReadAllLines(Path.Combine(Dir, "TraceReference.inputs.txt")), Path.Combine(Dir, "TraceReference"));
        var expected = File.ReadAllLines(Path.Combine(Dir, "TraceReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var differences = Differences();
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = Normalize(expected[i]);
            if (differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, diff);
                want = diff;
            }
            var have = Normalize(got[i]);
            if (have != want)
            {
                failures.Add("expected " + want + "\n     got " + have);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // -TP's report holds timings, so it can't be compared with the Java's: check its start.
    [Theory]
    [InlineData("transform", "-s:a.xml", "-xsl:t.xsl", "Analysis of Stylesheet + Execution Time")]
    [InlineData("query", "-s:a.xml", "-q:t.xq", "Analysis of Query + Execution Time")]
    public void ProfileWritesAnHtmlReport(string command, string source, string code, string title)
    {
        var got = CommandLineReferenceTests.RunAll(
            new[] { "p\t" + command + "\t" + source + "\t" + code + "\t-TP:out.xml" }, Path.Combine(Dir, "TraceReference"));
        var line = Assert.Single(got);
        Assert.StartsWith("p: exit=0|out=<?xml", line, StringComparison.Ordinal);
        Assert.Contains("|err=|file=<!DOCTYPE HTML>\\n<html xmlns:f=\"http://saxonica.com/ns/profile-functions\">", line, StringComparison.Ordinal);
        Assert.Contains("<title>" + title + "</title>", line, StringComparison.Ordinal);
        Assert.Contains("f:double", line, StringComparison.Ordinal);
    }
}
