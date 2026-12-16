// New in the port: checks the sapling API (Sagain.Sapling) against Saxon-HE's own Java.
// tools/reference/SaplingReference.java applied the operations of each line of
// SaplingReference.inputs.txt to Java sapling nodes and wrote what they built (or the
// exception) to SaplingReference.expected.txt (CI's Java job checks that file is still what
// the Java says). This does the same in the port and expects the same answers.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Sapling;
using Sagain.Sapling.Dsl;

namespace Sagain.Tests.Sapling;

public class SaplingReferenceTests
{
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

    private static string Left(string arg)
    {
        var eq = arg.IndexOf('=');
        return eq < 0 ? arg : arg.Substring(0, eq);
    }

    private static string Right(string arg)
    {
        var eq = arg.IndexOf('=');
        return eq < 0 ? "" : arg.Substring(eq + 1);
    }

    // As the Java's dsl: runs operations from ops[pos] on a builder, up to the matching "}".
    private static int Dsl<T>(string[] ops, int pos, CommonBuilder<T> b)
        where T : CommonBuilder<T>
    {
        while (pos < ops.Length)
        {
            var op = ops[pos++];
            if (op == "}")
            {
                return pos;
            }
            var open = op.EndsWith("{", StringComparison.Ordinal);
            if (open)
            {
                op = op.Substring(0, op.Length - 1);
            }
            var colon = op.IndexOf(':');
            var kind = colon < 0 ? op : op.Substring(0, colon);
            var arg = colon < 0 ? "" : op.Substring(colon + 1);
            var start = pos;
            var end = pos;
            switch (kind)
            {
                case "e":
                    if (open)
                    {
                        b.Elem(arg, x => end = Dsl(ops, start, x));
                        pos = end;
                    }
                    else
                    {
                        b.Elem(arg);
                    }
                    break;
                case "q":
                    if (open)
                    {
                        b.Elem(MakeQName(arg), x => end = Dsl(ops, start, x));
                        pos = end;
                    }
                    else
                    {
                        b.Elem(MakeQName(arg));
                    }
                    break;
                case "et": b.Elem(Left(arg), Right(arg)); break;
                case "qt": b.Elem(MakeQName(Left(arg)), Right(arg)); break;
                case "a": ((ElementBuilder)(object)b).Attr(Left(arg), Right(arg)); break;
                case "aq": ((ElementBuilder)(object)b).Attr(MakeQName(Left(arg)), Right(arg)); break;
                case "ns": ((ElementBuilder)(object)b).Ns(Left(arg), Right(arg)); break;
                case "dn": b.DefaultNs(Nul(arg)); break;
                case "t": b.Text(arg); break;
                case "c": b.Comment(arg); break;
                case "pi": b.Pi(Left(arg), Right(arg)); break;
                default: throw new ArgumentException("Unknown operation " + op);
            }
        }
        return pos;
    }

    private static SaplingNode BuildDsl(string[] ops)
    {
        var op = ops[0];
        var body = op.Substring(0, op.Length - 1);
        var colon = body.IndexOf(':');
        var kind = colon < 0 ? body : body.Substring(0, colon);
        var arg = colon < 0 ? null : body.Substring(colon + 1);
        return kind switch
        {
            "D" => arg is null ? Saplings.Doc(b => Dsl(ops, 1, b)) : Saplings.Doc(arg, b => Dsl(ops, 1, b)),
            "E" => Saplings.Elem(arg!, b => Dsl(ops, 1, b)),
            "EQ" => Saplings.Elem(MakeQName(arg!), b => Dsl(ops, 1, b)),
            _ => throw new ArgumentException("Unknown operation " + op),
        };
    }

    private static SaplingNode Build(string[] ops)
    {
        var stack = new List<SaplingNode>();
        SaplingNode Pop()
        {
            var top = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return top;
        }
        foreach (var op in ops)
        {
            var colon = op.IndexOf(':');
            var kind = colon < 0 ? op : op.Substring(0, colon);
            var arg = colon < 0 ? "" : op.Substring(colon + 1);
            switch (kind)
            {
                case "doc": stack.Add(colon < 0 ? Saplings.Doc() : Saplings.Doc(arg)); break;
                case "e": stack.Add(Saplings.Elem(arg)); break;
                case "q": stack.Add(Saplings.Elem(MakeQName(arg))); break;
                case "a": stack.Add(((SaplingElement)Pop()).WithAttr(Left(arg), Right(arg))); break;
                case "aq": stack.Add(((SaplingElement)Pop()).WithAttr(MakeQName(Left(arg)), Right(arg))); break;
                case "ns": stack.Add(((SaplingElement)Pop()).WithNamespace(Left(arg), Right(arg))); break;
                case "wt": stack.Add(((SaplingElement)Pop()).WithText(arg)); break;
                case "t": stack.Add(Add(Pop(), Saplings.Text(arg))); break;
                case "c": stack.Add(Add(Pop(), Saplings.Comment(arg))); break;
                case "pi": stack.Add(Add(Pop(), Saplings.Pi(Left(arg), Right(arg)))); break;
                case "end":
                    var child = Pop();
                    stack.Add(Add(Pop(), child));
                    break;
                default: throw new ArgumentException("Unknown operation " + op);
            }
        }
        return stack[0];
    }

    private static SaplingNode Add(SaplingNode parent, SaplingNode child) =>
        parent is SaplingDocument d ? d.WithChild(child) : ((SaplingElement)parent).WithChild(child);

    private static string Describe(XdmNode node) =>
        typeof(XdmNodeKind).GetFields().First(f => ReferenceEquals(f.GetValue(null), node.NodeKind)).Name.ToUpperInvariant() + " " + (node.BaseUri?.OriginalString ?? "null") + " " + node;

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
            try
            {
                var ops = f.Skip(2).ToArray();
                var tree = ops.Length > 0 && ops[0] == "dsl" ? BuildDsl(ops.Skip(1).ToArray()) : Build(ops);
                switch (f[1])
                {
                    case "ser":
                        var sw = new StringWriter();
                        var s = p.NewSerializer(sw);
                        s.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
                        ((SaplingDocument)tree).Serialize(s);
                        result = sw.ToString();
                        break;
                    case "xdm":
                        result = Describe(tree is SaplingDocument doc ? doc.ToXdmNode(p) : ((SaplingElement)tree).ToXdmNode(p));
                        break;
                    case "src":
                        result = Describe(p.NewDocumentBuilder().Build(((SaplingDocument)tree).AsSource()));
                        break;
                    default:
                        throw new ArgumentException("Unknown output " + f[1]);
                }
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
    public void SaplingsBuildWhatTheJavaBuilds()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Sapling");
        var got = RunAll(File.ReadAllLines(Path.Combine(dir, "SaplingReference.inputs.txt")));
        var expected = File.ReadAllLines(Path.Combine(dir, "SaplingReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            if (got[i] != expected[i])
            {
                failures.Add("expected " + expected[i] + "\n     got " + got[i]);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
