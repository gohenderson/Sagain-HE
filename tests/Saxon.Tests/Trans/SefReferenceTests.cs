// New in the port: checks the port's loading of exported (SEF) packages against Saxon-HE's own Java.
// tools/reference/SefReference.java compiled the stylesheets in SefReference.inputs.txt, exported
// each with Saxon-HE's own export code to SefReference/NAME.sef, loaded that file with the Java's
// XsltCompiler.loadExecutablePackage, ran it, and wrote the result to SefReference.expected.txt
// (CI's Java job checks that file is still what the Java says). This loads the same SEF files
// with the port, runs them the same way, and expects the same answers, except where
// SefReference.differences.txt says the port answers differently (a Java bug not kept).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Lib;

namespace Sagain.Tests.Trans;

public class SefReferenceTests
{
    private static string Dir => Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Trans");

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");

    private static string Error(SaxonApiException e) =>
        "!" + (e.ErrorCode is null ? "" : e.ErrorCode.LocalName) + " " + Esc(e.Message);

    // The inputs: for each stylesheet's name, the source document it runs on (null: it starts
    // at its xsl:initial-template).
    private static List<(string Name, string? Doc)> Inputs()
    {
        var list = new List<(string, string?)>();
        string? doc = null;
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "SefReference.inputs.txt"), Encoding.UTF8))
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var f = line.Split(['\t'], 3);
            if (f[0] == "doc")
            {
                doc = f[1] == "-" ? null : f[1];
                continue;
            }
            list.Add((f[1], doc));
        }
        return list;
    }

    // Where the port answers differently, and why: SefReference.differences.txt holds the
    // port's answer, "NAME<TAB>RESULT", after the comment lines that say why.
    private static Dictionary<string, string> Differences()
    {
        var d = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "SefReference.differences.txt"), Encoding.UTF8))
        {
            if (line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal))
            {
                var tab = line.IndexOf('\t');
                d.Add(line.Substring(0, tab), line.Substring(tab + 1));
            }
        }
        return d;
    }

    private static string Run(Processor processor, XsltExecutable exec, string? doc)
    {
        try
        {
            var t = exec.Load30();
            t.MessageListener = _ => { };
            var sw = new StringWriter();
            var ser = t.NewSerializer(sw);
            if (doc is null)
            {
                t.CallTemplate(null, ser);
            }
            else
            {
                var node = processor.NewDocumentBuilder().Build(new StreamSource(new StringReader(doc), "file:/sef/in.xml"));
                t.GlobalContextItem = node;
                t.ApplyTemplates(node, ser);
            }
            return Esc(sw.ToString());
        }
        catch (SaxonApiException e)
        {
            return Error(e);
        }
    }

    private static string LoadAndRun(string name, string? doc)
    {
        var processor = new Processor(false);
        XsltExecutable exec;
        try
        {
            exec = processor.NewXsltCompiler().LoadExecutablePackage(new Uri(Path.Combine(Dir, "SefReference", name + ".sef")));
        }
        catch (SaxonApiException e)
        {
            return "!load " + Error(e);
        }
        return Run(processor, exec, doc);
    }

    [Fact]
    public void LoadsAndRunsSefFilesAsTheJavaDoes()
    {
        var expected = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "SefReference.expected.txt"), Encoding.UTF8))
        {
            var f = line.Split(['\t'], 2);
            if (!f[1].StartsWith("#source: ", StringComparison.Ordinal))
            {
                expected.Add(f[0], f[1]);
            }
        }
        var differences = Differences();
        var failures = new List<string>();
        var inputs = Inputs();
        Assert.Equal(expected.Count, inputs.Count);
        foreach (var (name, doc) in inputs)
        {
            var want = expected[name];
            if (differences.TryGetValue(name, out var diff))
            {
                Assert.NotEqual(want, diff);
                want = diff;
            }
            string have;
            try
            {
                have = LoadAndRun(name, doc);
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException)
            {
                have = "!crash " + e.GetType().Name + " " + Esc(e.Message) + " " + Esc(e.StackTrace ?? "").Substring(0, 600);
            }
            if (have != want)
            {
                failures.Add(name + ": expected " + want + "\n     got " + have);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void DifferencesGiveTheSourceStylesheetsResult()
    {
        // Each difference is a Java bug not kept: the port's answer is what the stylesheet
        // itself gives, which the Java records as "#source".
        var sources = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "SefReference.expected.txt"), Encoding.UTF8))
        {
            var f = line.Split(['\t'], 2);
            if (f[1].StartsWith("#source: ", StringComparison.Ordinal))
            {
                sources.Add(f[0], f[1].Substring("#source: ".Length));
            }
        }
        foreach (var kv in Differences())
        {
            Assert.Equal(sources[kv.Key], kv.Value);
        }
    }
}
