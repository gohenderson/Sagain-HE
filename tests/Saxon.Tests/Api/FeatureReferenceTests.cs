// New in the port: checks the configuration features against Saxon-HE's own Java.
// tools/reference/FeatureReference.java sets each feature of FeatureReference.inputs.txt on a
// new Processor and wrote what getConfigurationProperty then gives (or the exception) to
// FeatureReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This does the same in the port and expects the same answers, apart from the Java bugs the
// port doesn't keep (SAXON-BUGS.md) and the differences named below.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Saxon.Api;
using Saxon.Lib;

namespace Saxon.Tests.Api;

public class FeatureReferenceTests
{
    // Where the port answers differently, and why: the port's answer, or a prefix of it ending
    // in "*" where only the start is compared.
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 104: the Java says false, while attribute defaults are expanded.
        ["expand.get"] = "true",
        // .NET's exception message doesn't start with the exception's class name.
        ["contextType.bad"] = "!IllegalArgumentException Unknown item kind nonsense",
        // The port has no trace listeners yet, so it keeps the class name without loading it.
        ["traceClass.set"] = "x.Y",
        // The port's StaticQueryContext has no XQuery Update; the Java keeps the setting and
        // fails when an updating query is compiled.
        ["xqueryUpdate.true"] = "!UnsupportedOperationException XQuery Update is not available in Saxon-HE",
        // The port has no OutputURIResolver (xsl:result-document uses an IResultDocumentResolver).
        ["outputResolverClass.get"] = "null",
    };

    // Java's names for the exceptions the port throws, so the answers compare.
    private static string JavaName(Exception e) => e switch
    {
        ArgumentException => "IllegalArgumentException",
        NotSupportedException => "UnsupportedOperationException",
        _ => e.GetType().Name,
    };

    // As Java's String.valueOf.
    private static string JavaString(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };

    private static List<string> RunAll(IEnumerable<string> lines)
    {
        var output = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var f = line.Split('\t');
            string result;
            try
            {
                var p = new Processor(false);
                p.UnderlyingConfiguration.Logger = new StandardLogger(TextWriter.Null);
                var feature = f[1].StartsWith("http:", StringComparison.Ordinal) ? f[1] : "http://saxon.sf.net/feature/" + f[1];
                if (f[2] != "#get")
                {
                    object value = f[2].StartsWith("#int:", StringComparison.Ordinal) ? int.Parse(f[2].Substring(5), CultureInfo.InvariantCulture)
                        : f[2] == "#true" ? true
                        : f[2] == "#false" ? false
                        : f[2];
                    p.SetConfigurationProperty(feature, value);
                }
                result = JavaString(p.GetConfigurationProperty(feature));
            }
            catch (Exception e)
            {
                result = "!" + JavaName(e) + " " + e.Message;
            }
            output.Add(f[0] + ": " + result);
        }
        return output;
    }

    [Fact]
    public void FeaturesAnswerAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Api");
        var got = RunAll(File.ReadAllLines(Path.Combine(dir, "FeatureReference.inputs.txt")));
        var expected = File.ReadAllLines(Path.Combine(dir, "FeatureReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = expected[i];
            if (Differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, key + ": " + diff.TrimEnd('*'));
                want = key + ": " + diff;
            }
            var ok = want.EndsWith("*", StringComparison.Ordinal)
                ? got[i].StartsWith(want.TrimEnd('*'), StringComparison.Ordinal)
                : got[i] == want;
            if (!ok)
            {
                failures.Add("expected " + want + "\n     got " + got[i]);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
