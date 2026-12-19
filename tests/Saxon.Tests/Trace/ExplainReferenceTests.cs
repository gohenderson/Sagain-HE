// New in the port: compiles each query and stylesheet in ExplainReference.inputs.txt and expects
// what tools/reference/ExplainReference.java says Saxon-HE's Java writes for explain
// (ExplainReference.expected.txt), apart from the differences named in Normalize below.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Lib;

namespace Sagain.Tests.Trace;

public class ExplainReferenceTests
{
    // As tools/reference/ExplainReference.java does: the numbers of anonymous functions' names
    // and the order of a UType choice's members come from Java identity hash codes.
    private static readonly System.Text.RegularExpressions.Regex Anon =
        new("\\}f_-?\\d+", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly System.Text.RegularExpressions.Regex Members =
        new("m\\[([^\\[\\]]*)\\]", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly string[] Sorted = ["      <template ", "      <function ", "      <accumulator ", "   <declareFunction "];

    // Sorts runs of the stylesheet's named templates, functions and accumulators and the query's
    // functions, whose order in the Java rests on identity hash codes.
    private static string SortBlocks(string s)
    {
        var lines = s.Split('\n');
        var result = new List<string>();
        var i = 0;
        while (i < lines.Length)
        {
            var start = Sorted.LastOrDefault(t => lines[i].StartsWith(t, StringComparison.Ordinal));
            if (start is null)
            {
                result.Add(lines[i++]);
                continue;
            }
            var blocks = new List<string>();
            while (i < lines.Length && lines[i].StartsWith(start, StringComparison.Ordinal))
            {
                var j = i;
                while (!lines[j].EndsWith(">", StringComparison.Ordinal))
                {
                    j++;
                }
                if (!lines[j].EndsWith("/>", StringComparison.Ordinal))
                {
                    var end = start.Substring(0, start.IndexOf('<')) + "</" + start.Trim().Substring(1) + ">";
                    while (lines[j] != end)
                    {
                        j++;
                    }
                }
                blocks.Add(string.Join("\n", lines.Skip(i).Take(j + 1 - i)));
                i = j + 1;
            }
            blocks.Sort(StringComparer.Ordinal);
            result.AddRange(blocks);
        }
        return string.Join("\n", result);
    }

    private static string Normalize(string s) =>
        Members.Replace(SortBlocks(Anon.Replace(s, "}f_#")), m =>
        {
            var parts = m.Groups[1].Value.Split(',');
            Array.Sort(parts, StringComparer.Ordinal);
            return "m[" + string.Join(",", parts) + "]";
        });

    // The Java bugs the port doesn't keep (SAXON-BUGS.md), put back into the port's output so
    // that the rest can be compared: 144, ErrorExpression.export writes isTypeErr the wrong way
    // round; 145, EvaluateInstr.copy drops the default XPath namespace, so dxns never shows.
    private static readonly System.Text.RegularExpressions.Regex IsTypeErr =
        new("isTypeErr=\"([01])\"", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly System.Text.RegularExpressions.Regex Dxns =
        new("<evaluate dxns=\"[^\"]*\"", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static string WithJavaBugs(string s) =>
        Dxns.Replace(IsTypeErr.Replace(s, m => m.Groups[1].Value == "1" ? "isTypeErr=\"0\"" : "isTypeErr=\"1\""), "<evaluate");

    private static string Dir => Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Trace");

    private static List<string> RunAll()
    {
        var output = new List<string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "ExplainReference.inputs.txt")))
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var parts = line.Split(new[] { '\t' }, 3);
            var (kind, name, text) = (parts[0], parts[1], parts[2]);
            var processor = new Processor(false);
            var sw = new StringWriter();
            var ser = processor.NewSerializer(sw);
            ser.SetOutputProperty(Serializer.Property.Method, "xml");
            ser.SetOutputProperty(Serializer.Property.Indent, "yes");
            ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
            output.Add("== " + name);
            var savedError = Console.Error;
            Console.SetError(TextWriter.Null); // compile-time warnings aren't compared
            try
            {
                if (kind == "xq")
                {
                    var c = processor.NewXQueryCompiler();
                    c.UnderlyingStaticContext.BaseUri = "file:/explain/" + name;
                    c.Compile(text).Explain(ser);
                }
                else
                {
                    var c = processor.NewXsltCompiler();
                    c.Compile(new StreamSource(new StringReader(text), "file:/explain/" + name)).Explain(ser);
                }
                output.AddRange(WithJavaBugs(Normalize(sw.ToString().Replace("\r\n", "\n").TrimEnd())).Split('\n'));
            }
            catch (SaxonApiException e)
            {
                output.Add("!" + (e.ErrorCode?.LocalName ?? "null") + " " + e.Message);
            }
            finally
            {
                Console.SetError(savedError);
            }
        }
        return output;
    }

    [Fact]
    public void ExplainMatchesTheJava()
    {
        var expected = File.ReadAllLines(Path.Combine(Dir, "ExplainReference.expected.txt"));
        var actual = RunAll();
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "ExplainReference.actual.txt"), actual);
        Assert.Equal(expected, actual);
    }
}
