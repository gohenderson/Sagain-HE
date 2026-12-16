// New in the port: checks the push API (Processor.NewPush) against Saxon-HE's own Java.
// tools/reference/PushReference.java applied the operations of each line of
// PushReference.inputs.txt to a Push and wrote what it built (or the exception) to
// PushReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This does the same in the port and expects the same answers, apart from the Java bugs the
// port doesn't keep (SAXON-BUGS.md).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Api.Push;

namespace Sagain.Tests.Api;

public class PushReferenceTests
{
    // Where the port answers differently, and why.
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 106: the Java's RegularSequenceChecker has no edges for its Final state, so a
        // second document after the first is closed fails with a NullPointerException.
        ["twoDocs"] = "!IllegalStateException Event OPEN is not permitted in state FINAL",
    };

    // Java's names for the exceptions the port throws, so the answers compare.
    private static string JavaName(Exception e) => e switch
    {
        InvalidOperationException => "IllegalStateException",
        ArgumentException => "IllegalArgumentException",
        _ => e.GetType().Name,
    };

    private static string? Nul(string s) => s == "#null" ? null : s;

    private static QName MakeQName(string s)
    {
        var p = s.Split('|');
        return new QName(p[0], p[1], p[2]);
    }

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
            var p = new Processor(false);
            var sw = new StringWriter();
            var xdm = new XdmDestination();
            IDestination dest;
            if (f[1] == "ser")
            {
                var s = p.NewSerializer(sw);
                s.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
                dest = s;
            }
            else
            {
                dest = xdm;
            }
            try
            {
                var push = p.NewPush(dest);
                var stack = new Stack<IContainer>();
                for (var i = 2; i < f.Length; i++)
                {
                    var op = f[i];
                    var colon = op.IndexOf(':');
                    var kind = colon < 0 ? op : op.Substring(0, colon);
                    var arg = colon < 0 ? "" : op.Substring(colon + 1);
                    var eq = arg.IndexOf('=');
                    var left = eq < 0 ? arg : arg.Substring(0, eq);
                    var right = eq < 0 ? "" : arg.Substring(eq + 1);
                    switch (kind)
                    {
                        case "doc": stack.Push(push.Document(false)); break;
                        case "doc!": stack.Push(push.Document(true)); break;
                        case "e": stack.Push(stack.Peek().Element(arg)); break;
                        case "q": stack.Push(stack.Peek().Element(MakeQName(arg))); break;
                        case "a": ((IElement)stack.Peek()).Attribute(left, Nul(right)); break;
                        case "aq": ((IElement)stack.Peek()).Attribute(MakeQName(left), Nul(right)); break;
                        case "ns": ((IElement)stack.Peek()).Namespace(left, right); break;
                        case "t": stack.Peek().Text(Nul(arg)); break;
                        case "c": stack.Peek().Comment(Nul(arg)); break;
                        case "pi": stack.Peek().ProcessingInstruction(left, Nul(right)); break;
                        case "dn": stack.Peek().SetDefaultNamespace(arg); break;
                        case "close": stack.Pop().Close(); break;
                        case "shut": stack.Peek().Close(); break;
                        case "up": stack.Pop(); break;
                        default: throw new ArgumentException("Unknown operation " + op);
                    }
                }
                result = f[1] == "ser" ? sw.ToString() : xdm.XdmNode?.ToString() ?? "null";
            }
            catch (SaxonApiException e)
            {
                result = "!SaxonApiException " + (e.ErrorCode is null ? "" : e.ErrorCode.EQName + " ") + e.Message;
            }
            catch (Exception e)
            {
                result = "!" + JavaName(e) + " " + e.Message;
            }
            output.Add(f[0] + ": " + result.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n"));
        }
        return output;
    }

    [Fact]
    public void PushBuildsWhatTheJavaBuilds()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Api");
        var got = RunAll(File.ReadAllLines(Path.Combine(dir, "PushReference.inputs.txt")));
        var expected = File.ReadAllLines(Path.Combine(dir, "PushReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = expected[i];
            if (Differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, key + ": " + diff);
                want = key + ": " + diff;
            }
            if (got[i] != want)
            {
                failures.Add("expected " + want + "\n     got " + got[i]);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void PushBuildsATree()
    {
        var p = new Processor(false);
        var dest = new XdmDestination();
        var doc = p.NewPush(dest).Document(true);
        doc.Comment("c");
        var a = doc.Element("a").Attribute("x", "1");
        a.Element(new QName("p", "http://p/", "b")).Text("t");
        a.Text("u");
        doc.Close();
        var ser = p.NewSerializer();
        ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        Assert.Equal("<!--c--><a x=\"1\"><p:b xmlns:p=\"http://p/\">t</p:b>u</a>",
            ser.SerializeNodeToString(dest.XdmNode!));
    }
}
