// New in the port: checks XQuery compilation and evaluation against Saxon-HE's own Java.
// tools/reference/QueryReference.java compiled and ran the queries in
// QueryReference.inputs.txt with Saxon's Java XQuery API and wrote what each gave to
// QueryReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same queries through the port's XQuery API, with the same context items and
// external variable, and expects the same answers. Keep the two in step.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Value;

namespace Sagain.Tests.Query;

public class QueryReferenceTests
{
    private readonly Configuration _config = new();

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    private static string Err(XPathException e) =>
        "!" + (e.ErrorCodeQName is null ? "" : e.ErrorCodeQName.LocalPart) + " " + e.Message;

    private static string Item(IItem it) => it switch
    {
        AtomicValue av => av.ItemType.DisplayName + "(" + av.StringValue + ")",
        INodeInfo n => Navigator.GetPath(n),
        _ => it.GetType().Name,
    };

    internal static IEnumerable<string> Run(Configuration config, IEnumerable<string> lines)
    {
        INodeInfo? doc = null;
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            if (line.StartsWith("doc\t", StringComparison.Ordinal))
            {
                doc = (INodeInfo)config.BuildDocumentTree(new StringReader(line.Substring(4)), null).RootNode;
                continue;
            }
            if (line == "nodoc")
            {
                doc = null;
                continue;
            }
            var query = line.Replace("\\n", "\n");
            string result;
            try
            {
                var sqc = new StaticQueryContext(config) { WarningHandler = (message, code, location) => { } };
                var exp = sqc.CompileQuery(query);
                var dqc = new DynamicQueryContext(config);
                if (doc is not null)
                {
                    dqc.SetContextItem(doc);
                }
                dqc.SetParameter(new StructuredQName("", NamespaceUri.Null, "p"), Int64Value.MakeIntegerValue(42));
                var parts = new List<string>();
                var iter = exp.Iterator(dqc);
                for (var it = iter.Next(); it is not null; it = iter.Next())
                {
                    parts.Add(Item(it));
                }
                result = "[" + string.Join(" ", parts) + "]";
            }
            catch (XPathException e)
            {
                result = Err(e);
            }
#pragma warning disable CA1031 // Any other exception is "!other" on both sides.
            catch (Exception)
            {
                result = "!other";
            }
#pragma warning restore CA1031
            yield return Esc(line) + "\t" + Esc(result);
        }
    }

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Query");
        var expected = File.ReadAllLines(Path.Combine(dir, "QueryReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "QueryReference.inputs.txt"), Encoding.UTF8);
        var actual = Run(_config, inputs).ToList();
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
