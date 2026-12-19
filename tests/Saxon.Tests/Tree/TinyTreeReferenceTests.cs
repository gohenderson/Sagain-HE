// New in the port: checks the tiny tree against Saxon-HE's own Java.
// tools/reference/TinyTreeReference.java parses the documents in TinyTreeReference.inputs.txt into
// Saxon's Java tiny tree and wrote its arrays and what its nodes answer to
// TinyTreeReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This builds the same trees with the port, from System.Xml.XmlReader, runs the same operations
// in the same order and format, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tests.Tree;

public class TinyTreeReferenceTests
{
    private static readonly string[] PredNames =
        ["null", "any", "element()", "text()", "element(a)", "attribute(*)", "lambda(a)"];

    private readonly Configuration _config = new();
    private readonly List<string> _out = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Tree");
        var expected = File.ReadAllLines(Path.Combine(dir, "TinyTreeReference.expected.txt"), Encoding.UTF8);
        var docs = File.ReadAllLines(Path.Combine(dir, "TinyTreeReference.inputs.txt"), Encoding.UTF8);
        for (var i = 0; i < docs.Length; i++)
        {
            if (docs[i].Length == 0)
            {
                continue;
            }
            var systemId = "http://example.com/dir/doc" + J(i + 1) + ".xml";
            var info = _config.BuildDocumentTree(new StringReader(docs[i]), systemId);
            Document("doc " + J(i + 1), (TinyNodeImpl)info.RootNode);
        }
        Uris();

        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, _out.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < _out.Count ? _out[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 40)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }

    // Java's string conversion of what an operation answers.
    private static string J(object? v) => v switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        short s => s.ToString(CultureInfo.InvariantCulture),
        byte s => s.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "null",
    };

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    private void Line(string op, Func<object?> o)
    {
        string r;
        try
        {
            r = J(o());
        }
        catch (XPathException e)
        {
            r = "!" + e.Message;
        }
        catch (NotSupportedException)
        {
            r = "!unsupported";
        }
        catch (ArgumentException)
        {
            r = "!argument";
        }
        catch (Exception)
        {
            r = "!other";
        }
        _out.Add(op + "\t" + Esc(r));
    }

    // --- The tree's arrays ------------------------------------------------------------------

    private static string Name(TinyTree t, int nameCode) =>
        nameCode <= 0 ? J(nameCode) // none, or a parent pointer's 0
            : J(nameCode >> 20) + ":" + t.NamePool.GetEQName(nameCode & NamePool.FpMask);

    private static string NsMap(NamespaceMap m)
    {
        var sb = new StringBuilder("{");
        foreach (var b in m)
        {
            sb.Append(b.Prefix).Append('=').Append(b.NamespaceUri).Append(';');
        }
        return sb.Append('}').ToString();
    }

    private void Arrays(string p, TinyTree t)
    {
        Line(p + "counts", () => J(t.NumberOfNodes) + " " + J(t.NumberOfAttributes) + " " + J(t.UsesNamespaces));
        for (var i = 0; i < t.NumberOfNodes; i++)
        {
            var n = i;
            Line(p + "node " + J(n), () => J(t.NodeKindArray[n]) + " " + J(t.NodeDepthArray[n]) + " "
                                           + J(t.NextPointerArray[n]) + " " + J(t.AlphaArray[n]) + " "
                                           + J(t.BetaArray[n]) + " " + Name(t, t.NameCodeArray[n]));
        }
        for (var i = 0; i < t.NumberOfAttributes; i++)
        {
            var a = i;
            Line(p + "attribute " + J(a), () => J(t.AttributeParentArray[a]) + " "
                                                + Name(t, t.AttributeNameCodeArray[a]) + " ["
                                                + t.AttributeValueArray[a] + "] "
                                                + (t.attType is null ? "null" : t.attType[a].EQName));
        }
        Line(p + "namespace maps", () =>
        {
            var sb = new StringBuilder();
            for (var k = 0; k < t.NumberOfNamespaces; k++)
            {
                sb.Append(NsMap(t.NamespaceMaps[k])).Append(' ');
            }
            return sb.ToString().Trim();
        });
        Line(p + "text", () => t.CharacterBuffer.Length == 0
            ? ""
            : t.CharacterBuffer.Substring(0, t.CharacterBuffer.Length).ToString());
        Line(p + "comments", () => t.CommentBuffer is null ? "null" : t.CommentBuffer.ToString());
    }

    // --- Nodes ------------------------------------------------------------------------------

    private static string Label(INodeInfo n)
    {
        var parent = (INodeInfo?)n.Parent;
        if (parent is null)
        {
            return "/";
        }
        var pre = Label(parent);
        pre = pre == "/" ? "" : pre;
        switch (n.NodeKind)
        {
            case SaxonType.Attribute:
                return pre + "/@" + n.DisplayName;
            case SaxonType.Namespace:
                return pre + "/ns:" + n.LocalPart;
            default:
                var i = 1;
                using (var iter = parent.IterateChildAxis(null))
                {
                    for (IItem? c; (c = iter.Next()) is not null; i++)
                    {
                        if (c.Equals(n))
                        {
                            break;
                        }
                    }
                }
                return pre + "/" + J(i);
        }
    }

    private static string Labels(ISequenceIterator iter)
    {
        var sb = new StringBuilder();
        using (iter)
        {
            for (IItem? c; (c = iter.Next()) is not null;)
            {
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(Label((INodeInfo)c));
            }
        }
        return sb.ToString();
    }

    private static void Collect(INodeInfo n, List<INodeInfo> all)
    {
        all.Add(n);
        if (n.NodeKind == SaxonType.Element)
        {
            all.AddRange(n.IterateNamespaceAxis(null).AsEnumerable().Cast<INodeInfo>());
            all.AddRange(n.IterateAttributeAxis(null).AsEnumerable().Cast<INodeInfo>());
        }
        foreach (var c in n.IterateChildAxis(null).AsEnumerable().Cast<INodeInfo>().ToList())
        {
            Collect(c, all);
        }
    }

    private List<INodePredicate?> Predicates() =>
    [
        null,
        AnyGNode.Instance,
        NodeKindType.Element,
        NodeKindType.Text,
        new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config),
        new PortableNamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance),
        NodePredicateLambda.Of(n => n is INodeInfo ni && ni.NodeKind == SaxonType.Element && ni.LocalPart == "a"),
    ];

    // The node's own method for an axis, given the predicate as it is (null included).
    private static ISequenceIterator Axis(INodeInfo n, int axis, INodePredicate? p) => axis switch
    {
        AxisInfo.Ancestor => n.IterateAncestorAxis(p),
        AxisInfo.AncestorOrSelf => n.IterateAncestorOrSelfAxis(p),
        AxisInfo.Attribute => n.IterateAttributeAxis(p),
        AxisInfo.Child => n.IterateChildAxis(p),
        AxisInfo.Descendant => n.IterateDescendantAxis(p),
        AxisInfo.DescendantOrSelf => n.IterateDescendantOrSelfAxis(p),
        AxisInfo.Following => n.IterateFollowingAxis(p),
        AxisInfo.FollowingOrSelf => n.IterateFollowingOrSelfAxis(p),
        AxisInfo.FollowingSibling => n.IterateFollowingSiblingAxis(p),
        AxisInfo.FollowingSiblingOrSelf => n.IterateFollowingSiblingOrSelfAxis(p),
        AxisInfo.Namespace => n.IterateNamespaceAxis(p),
        AxisInfo.Parent => n.IterateParentAxis(p),
        AxisInfo.Preceding => n.IteratePrecedingAxis(p),
        AxisInfo.PrecedingOrSelf => n.IteratePrecedingOrSelfAxis(p),
        AxisInfo.PrecedingSibling => n.IteratePrecedingSiblingAxis(p),
        AxisInfo.PrecedingSiblingOrSelf => n.IteratePrecedingSiblingOrSelfAxis(p),
        AxisInfo.Self => n.IterateSelfAxis(p),
        _ => throw new ArgumentException("axis " + J(axis)),
    };

    private static string Atomized(IAtomicSequence seq) =>
        string.Join(" ", seq.Select(v => v.ItemType.PrimitiveItemType + "[" + v.StringValue + "]"));

    private void Document(string name, TinyNodeImpl root)
    {
        var tree = root.Tree;
        var docNr = "d" + J(tree.DocumentNumber);
        Arrays(name + " ", tree);
        var all = new List<INodeInfo>();
        Collect(root, all);
        var preds = Predicates();
        Line(name + " nodes", () => string.Join(" ", all.Select(Label)));
        foreach (var n in all)
        {
            var p = name + " " + Label(n) + " ";
            Line(p + "info", () => J(n.NodeKind) + " [" + n.DisplayName + "] [" + n.LocalPart + "] ["
                                   + n.Prefix + "] [" + n.Uri + "] " + J(n.HasChildNodes) + " " + n.GetType().Name
                                   + " " + (n.HasFingerprint
                                       ? J(n.Fingerprint == _config.NamePool.GetFingerprint(n.NamespaceUri, n.LocalPart))
                                       : "nofp"));
            Line(p + "stringValue", () => n.StringValue);
            Line(p + "atomize", () => Atomized(n.Atomize()));
            Line(p + "baseURI", () => J(n.BaseUri) + " " + J(n.SystemId));
            Line(p + "generateId", () =>
            {
                var sb = new StringBuilder();
                n.GenerateId(sb);
                return sb.ToString().Replace(docNr, "d#");
            });
            Line(p + "flags", () => J(n.IsId) + " " + J(n.IsIdref) + " " + J(n.IsNilled) + " "
                                    + (n.SchemaType is null ? "null" : n.SchemaType.EQName) + " "
                                    + J(n.LineNumber) + " " + J(n.ColumnNumber));
            Line(p + "attributeValue", () => J(n.GetAttributeValue(NamespaceUri.Null, "a")) + " "
                                             + J(n.GetAttributeValue(NamespaceUri.Xml, "id")) + " "
                                             + J(n.GetAttributeValue(NamespaceUri.Of("urn:p"), "x")));
            Line(p + "namespaces", () =>
            {
                var m = n.AllNamespaces;
                var d = n.GetDeclaredNamespaces(null);
                var sb = new StringBuilder(m is null ? "null" : NsMap(m));
                if (d is null)
                {
                    sb.Append(" null");
                }
                else
                {
                    foreach (var b in d)
                    {
                        sb.Append(' ').Append(b.Prefix).Append('=').Append(b.NamespaceUri);
                    }
                }
                return sb.ToString();
            });
            for (var a = 0; a < AxisInfo.PrecedingOrAncestor; a++)
            {
                var axis = a;
                for (var k = 0; k < preds.Count; k++)
                {
                    var pred = preds[k];
                    Line(p + AxisInfo.AxisName[axis] + "::" + PredNames[k], () => Labels(Axis(n, axis, pred)));
                }
            }
            Line(p + "atomized children", () =>
            {
                using var iter = n.IterateChildAxis(null);
                if (iter is not IAtomizedValueIterator av)
                {
                    return "-";
                }
                var sb = new StringBuilder();
                for (IAtomicSequence? v; (v = av.NextAtomizedValue()) is not null;)
                {
                    sb.Append('(').Append(Atomized(v)).Append(')');
                }
                return sb.ToString();
            });
            Line(p + "compareOrder", () => string.Concat(all.Select(m =>
            {
                var c = n.CompareOrder(m);
                return c < 0 ? '<' : c == 0 ? '=' : '>';
            })));
            Line(p + "equals", () => string.Concat(all.Select(m => n.Equals(m) ? '1' : '0')));
        }
        foreach (var id in new[] { "i1", "i2", " i2 ", "nope" })
        {
            Line(name + " selectID " + id, () =>
            {
                var e = tree.SelectId(id, false);
                return e is null ? "null" : Label(e);
            });
        }
        // Copies: the document, and each element child of the document element, into a new tree.
        foreach (var opts in new[] { CopyOptions.AllNamespaces, 0 })
        {
            var p = name + " copy " + J(opts) + " ";
            Line(p + "document", () =>
            {
                var b = new TinyBuilder(new PipelineConfiguration(_config));
                b.Open();
                root.Copy(b, opts, Loc.None);
                b.Close();
                Arrays(p + "document ", b.Tree!);
                return "done";
            });
            var top = (INodeInfo)root.IterateChildAxis(NodeKindType.Element).Next()!;
            foreach (var kid in top.IterateChildAxis(NodeKindType.Element).AsEnumerable().Cast<INodeInfo>().ToList())
            {
                var q = p + Label(kid) + " ";
                Line(q + "element", () =>
                {
                    var b = new TinyBuilder(new PipelineConfiguration(_config));
                    b.Open();
                    b.StartDocument(0);
                    kid.Copy(b, opts, Loc.None);
                    b.EndDocument();
                    b.Close();
                    Arrays(q, b.Tree!);
                    return "done";
                });
            }
        }
    }

    // --- java.net.URI, as JavaUri -----------------------------------------------------------

    private void Uris()
    {
        string[][] cases =
        [
            ["http://a/b/c/d;p?q", "g"], ["http://a/b/c/d;p?q", "./g"], ["http://a/b/c/d;p?q", "g/"],
            ["http://a/b/c/d;p?q", "/g"], ["http://a/b/c/d;p?q", "//g"], ["http://a/b/c/d;p?q", "?y"],
            ["http://a/b/c/d;p?q", "g?y"], ["http://a/b/c/d;p?q", "#s"], ["http://a/b/c/d;p?q", "g#s"],
            ["http://a/b/c/d;p?q", ";x"], ["http://a/b/c/d;p?q", ""], ["http://a/b/c/d;p?q", "."],
            ["http://a/b/c/d;p?q", "./"], ["http://a/b/c/d;p?q", ".."], ["http://a/b/c/d;p?q", "../"],
            ["http://a/b/c/d;p?q", "../g"], ["http://a/b/c/d;p?q", "../.."], ["http://a/b/c/d;p?q", "../../g"],
            ["http://a/b/c/d;p?q", "../../../g"], ["http://a/b/c/d;p?q", "/./g"], ["http://a/b/c/d;p?q", "/../g"],
            ["http://a/b/c/d;p?q", "g."], ["http://a/b/c/d;p?q", "..g"], ["http://a/b/c/d;p?q", "./../g"],
            ["http://a/b/c/d;p?q", "g/./h"], ["http://a/b/c/d;p?q", "g/../h"], ["http://a/b/c/d;p?q", "http:g"],
            ["file:///a/b/c", "d"], ["file:///a/b/c", "../d"], ["file:/a/b/", "c/./d"],
            ["http://example.com/dir/doc.xml", "sub/"], ["http://other.com/x/y.xml", "../up/"],
            ["urn:isbn:123", "x"], ["mailto:a@b", "c"], ["http://a/b", "a:b"], ["http://a/b c", "d"],
            ["http://a/%41b/", "c%20d"], ["http://u@h:80/p", "q"], ["http://[::1]/a/", "b"],
            ["x/y/", "../z"], ["a", "b"], ["", "b"], ["http://a/b/c/", "g:h"],
        ];
        foreach (var c in cases)
        {
            Line("uri [" + c[0] + "] [" + c[1] + "]", () =>
            {
                var b = new JavaUri(c[0]);
                var rel = new JavaUri(c[1]);
                return b.Resolve(rel) + " " + J(b.IsAbsolute) + " " + J(b.IsOpaque);
            });
        }
    }
}
