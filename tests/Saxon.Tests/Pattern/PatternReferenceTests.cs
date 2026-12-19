// New in the port: checks XSLT patterns against Saxon-HE's own Java.
// tools/reference/PatternReference.java compiled the patterns in PatternReference.inputs.txt
// with Saxon's Java pattern parser, type-checked and optimized each, and wrote its class, text,
// default priority, UType and item type, and the nodes of a document it matches, to
// PatternReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This does the same on the port and expects the same answers. Keep the two in step.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tests.Pattern;

public class PatternReferenceTests
{
    private readonly Configuration _config = new();

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    private static string Err(XPathException e) =>
        "!" + (e.ErrorCodeQName is null ? "" : e.ErrorCodeQName.LocalPart) + " " + e.Message;

    // Saxon lists the parts of a UType, and of a node test that matches several kinds of node,
    // in the order of a HashSet, which can change from run to run: both sides sort them.
    private static readonly System.Text.RegularExpressions.Regex Group =
        new(@"\(((?:[a-z-]+\(\)\|)+[a-z-]+\(\))\)|u=(.*?)(?= t=)");

    private static string Norm(string s) => Group.Replace(s, m =>
    {
        var paren = m.Groups[1].Success;
        var parts = (paren ? m.Groups[1].Value : m.Groups[2].Value).Split('|');
        Array.Sort(parts, StringComparer.Ordinal);
        var joined = string.Join("|", parts);
        return paren ? "(" + joined + ")" : "u=" + joined;
    });

    // Every node of the document, in the order the Java lists them too.
    private static void AllNodes(INodeInfo node, List<INodeInfo> list)
    {
        list.Add(node);
        if (node.NodeKind == SaxonType.Element)
        {
            var ns = node.IterateNamespaceAxis(AnyGNode.Instance);
            for (var n = ns.Next(); n is not null; n = ns.Next())
            {
                list.Add((INodeInfo)n);
            }
            var atts = node.IterateAttributeAxis(AnyGNode.Instance);
            for (var a = atts.Next(); a is not null; a = atts.Next())
            {
                list.Add((INodeInfo)a);
            }
        }
        var kids = node.IterateChildAxis(AnyGNode.Instance);
        for (var k = kids.Next(); k is not null; k = kids.Next())
        {
            AllNodes((INodeInfo)k, list);
        }
    }

    internal static IEnumerable<string> Run(Configuration config, IEnumerable<string> lines)
    {
        var nodes = new List<INodeInfo>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            if (line.StartsWith("doc\t", StringComparison.Ordinal))
            {
                var doc = (INodeInfo)config.BuildDocumentTree(new StringReader(line.Substring(4)), null).RootNode;
                nodes = [];
                AllNodes(doc, nodes);
                yield return Esc(line);
                continue;
            }
            string result;
            try
            {
                var env = new IndependentContext(config) { WarningHandler = (message, code, location) => { } };
                env.DeclareNamespace("p", NamespaceUri.Of("urn:p"));
                env.DeclareNamespace("q", NamespaceUri.Of("urn:q"));
                var pat = MatchPattern.Make(line, env, null);
                var visitor = ExpressionVisitor.Make(env);
                var cisi = config.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
                pat = pat.TypeCheckPattern(visitor, cisi);
                pat = pat.OptimizePattern(visitor, cisi);
                var n = pat.AllocateSlots(new SlotManager(), 0);
                var sb = new StringBuilder();
                sb.Append(pat.GetType().Name)
                    .Append(" {").Append(pat.Reconstruct()).Append('}')
                    .Append(" p=").Append(JavaNumbers.DoubleToString(pat.DefaultPriority))
                    .Append(" u=").Append(pat.UType)
                    .Append(" t=").Append(pat.ItemType)
                    .Append(" [");
                var controller = new Controller(config, null);
                var context = controller.NewXPathContext();
                context.OpenStackFrame(Math.Max(n, 1));
                var first = true;
                foreach (var node in nodes)
                {
                    string? m;
                    try
                    {
                        // As in apply-templates, the item being matched is the context item.
                        context.CurrentIterator = new ManualIterator(node);
                        m = pat.MatchesItem(node, context) ? Navigator.GetPath(node) : null;
                    }
                    catch (XPathException e)
                    {
                        m = Err(e);
                    }
                    if (m is not null)
                    {
                        sb.Append(first ? "" : " ").Append(m);
                        first = false;
                    }
                }
                sb.Append(']');
                result = sb.ToString();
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
            yield return Esc(line) + "\t" + Esc(Norm(result));
        }
    }

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Pattern");
        var expected = File.ReadAllLines(Path.Combine(dir, "PatternReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "PatternReference.inputs.txt"), Encoding.UTF8);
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
