// New in the port: checks XPath compilation and evaluation against Saxon-HE's own Java.
// tools/reference/XPathReference.java compiled and ran the expressions in
// XPathReference.inputs.txt with Saxon's Java XPath API and wrote what each gave to
// XPathReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same expressions through the port's XPath API, with the same variables and
// context items, and expects the same answers. Keep the two in step.

using System.Text;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Sxpath;

public class XPathReferenceTests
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

    private static string Result(Func<IEnumerable<IItem>> r)
    {
        try
        {
            return "[" + string.Join(" ", r().Select(Item)) + "]";
        }
        catch (XPathException e)
        {
            return Err(e);
        }
        catch (Exception e)
        {
            return "!other " + e.GetType().Name;
        }
    }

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
            var plan = line.StartsWith("plan\t", StringComparison.Ordinal);
            var expression = plan ? line.Substring(5) : line;
            var ev = new XPathEvaluator(config);
            var ic = ev.StaticContext;
            if (plan && doc is not null)
            {
                ic.SetRequiredContextItemType(Sagain.Type.GNode.AnyXNodeType.Instance);
            }
            var vi = ic.DeclareVariable(NamespaceUri.Null, "i");
            var vd = ic.DeclareVariable(NamespaceUri.Null, "d");
            var vs = ic.DeclareVariable(NamespaceUri.Null, "s");
            var vu = ic.DeclareVariable(NamespaceUri.Null, "u");
            var ve = ic.DeclareVariable(NamespaceUri.Null, "e");
            var vn = ic.DeclareVariable(NamespaceUri.Null, "n");
            string first = "";
            string second = "";
            string? planText = null;
            try
            {
                var xpe = ev.CreateExpression(expression);
                if (plan)
                {
                    planText = "plan\t" + expression + "\t" + xpe.InternalExpression;
                }
                else
                {
                    var ctx = new XPathDynamicContext[2];
                    for (var k = 0; k < 2; k++)
                    {
                        ctx[k] = xpe.CreateDynamicContext(doc);
                        ctx[k].SetVariable(vi, Int64Value.MakeIntegerValue(7));
                        ctx[k].SetVariable(vd, new DoubleValue(2.5));
                        ctx[k].SetVariable(vs, new StringValue("abc"));
                        ctx[k].SetVariable(vu, new StringValue("12", BuiltInAtomicType.UntypedAtomic));
                        ctx[k].SetVariable(ve, EmptySequence.Instance);
                        ctx[k].SetVariable(vn, doc is null ? EmptySequence.Instance : doc);
                    }
                    first = Result(() =>
                    {
                        var list = new List<IItem>();
                        var iter = xpe.Iterate(ctx[0]);
                        for (var it = iter.Next(); it is not null; it = iter.Next())
                        {
                            list.Add(it);
                        }
                        return list;
                    });
                    second = Result(() => xpe.Evaluate(ctx[1]));
                }
            }
            catch (XPathException e)
            {
                first = Err(e);
                second = first;
            }
            catch (Exception e)
            {
                first = "!other " + e.GetType().Name;
                second = first;
            }
            yield return planText ?? Esc(expression) + "\t" + Esc(first) + "\t" + (second == first ? "=" : Esc(second));
        }
    }

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Sxpath");
        var expected = File.ReadAllLines(Path.Combine(dir, "XPathReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "XPathReference.inputs.txt"), Encoding.UTF8);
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
