// New in the port: checks the node model against Saxon-HE's own Java.
// tools/reference/NodeReference.java runs the Java node model (axes, node tests, QName tests,
// document order, paths) on the documents in NodeReference.inputs.txt and wrote what it answers
// to NodeReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same operations on the port, in the same order and format, on the same test
// tree (TestNode, the Java's SimpleNode), and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tests.Om;

public class NodeReferenceTests
{
    private static readonly NamespaceUri U1 = NamespaceUri.Of("urn:u1");
    private static readonly NamespaceUri U2 = NamespaceUri.Of("urn:u2");
    private static readonly NamespaceUri U3 = NamespaceUri.Of("urn:u3");

    private readonly Configuration _config = new();
    private readonly List<string> _out = [];

    // True while answering for the tiny tree: questions only the test tree can answer are left out.
    private bool _tiny;

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Om");
        var expected = File.ReadAllLines(Path.Combine(dir, "NodeReference.expected.txt"), Encoding.UTF8);

        Axes();
        QNameTests();
        NodeTypes();
        var docs = File.ReadAllLines(Path.Combine(dir, "NodeReference.inputs.txt"), Encoding.UTF8);
        for (var i = 0; i < docs.Length; i++)
        {
            if (docs[i].Length > 0)
            {
                Document("doc " + (i + 1), TestNode.Parse(docs[i], _config));
            }
        }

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

    [Fact]
    public void TheTinyTreeAnswersAsTheJavaDoes()
    {
        // The Java checks its own tiny tree gives the same answers as the test tree, so the
        // expected file, without the questions only the test tree answers, is also what the
        // port's tiny tree must say.
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Om");
        var expected = File.ReadAllLines(Path.Combine(dir, "NodeReference.expected.txt"), Encoding.UTF8)
            .Where(l => l.StartsWith("doc ", StringComparison.Ordinal) && !l.Contains("[test tree] ", StringComparison.Ordinal))
            .ToList();
        _tiny = true;
        var docs = File.ReadAllLines(Path.Combine(dir, "NodeReference.inputs.txt"), Encoding.UTF8);
        for (var i = 0; i < docs.Length; i++)
        {
            if (docs[i].Length > 0)
            {
                var root = _config.BuildDocumentTree(new StringReader(docs[i]), null).RootNode;
                Document("doc " + (i + 1), root);
            }
        }

        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Count, _out.Count); i++)
        {
            var e = i < expected.Count ? expected[i] : "(nothing)";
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
        long l => l.ToString(CultureInfo.InvariantCulture),
        double d => JavaNumbers.DoubleToString(d),
        Genre g => g.ToString().ToUpperInvariant(),
        _ => v.ToString() ?? "null",
    };

    // A UType with its kinds sorted, as the Java prints it.
    private static string U(UType t) => string.Join("|", t.ToString().Split('|').OrderBy(x => x, StringComparer.Ordinal));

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
        catch (ArgumentOutOfRangeException)
        {
            r = "!index";
        }
        catch (IndexOutOfRangeException)
        {
            r = "!index";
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

    // --- AxisInfo ---------------------------------------------------------------------------

    private static readonly UType[] Origins =
    [
        UType.Document, UType.Element, UType.Attribute, UType.Text, UType.Comment, UType.Pi,
        UType.Namespace, UType.ChildNodeKinds, UType.ParentNodeKinds, UType.XNode, UType.JNode,
        UType.GNode, UType.Void,
    ];

    private static readonly int[] Kinds =
    [
        SaxonType.Document, SaxonType.Element, SaxonType.Attribute, SaxonType.Text, SaxonType.Comment,
        SaxonType.ProcessingInstruction, SaxonType.Namespace,
    ];

    private void Axes()
    {
        string[] names =
        [
            "ancestor", "ancestor-or-self", "attribute", "child", "descendant",
            "descendant-or-self", "following", "following-or-self", "following-sibling",
            "following-sibling-or-self", "namespace", "parent", "preceding", "preceding-or-self",
            "preceding-sibling", "preceding-sibling-or-self", "self", "preceding-or-ancestor", "up", "",
        ];
        foreach (var n in names)
        {
            Line("getAxisNumber " + n, () => AxisInfo.GetAxisNumber(n));
        }
        for (var axis = 0; axis <= AxisInfo.PrecedingOrAncestor; axis++)
        {
            var a = axis;
            var p = "axis " + a + " ";
            Line(p + "info", () => AxisInfo.AxisName[a] + " " + J(AxisInfo.PrincipalNodeType[a]) + " "
                                   + U(AxisInfo.PrincipalNodeUType[a]) + " " + J(AxisInfo.IsForwards[a]) + " "
                                   + J(AxisInfo.IsPeerAxis[a]) + " " + J(AxisInfo.IsSubtreeAxis[a]));
            Line(p + "isAlwaysEmpty", () => string.Concat(Kinds.Select(k => AxisInfo.IsAlwaysEmpty(a, k) ? '1' : '0')));
            if (a < AxisInfo.PrecedingOrAncestor)
            {
                int[] kinds =
                [
                    SaxonType.Document, SaxonType.Element, SaxonType.Attribute, SaxonType.Text, SaxonType.Comment,
                    SaxonType.ProcessingInstruction, SaxonType.Namespace, SaxonType.XNode, SaxonType.GNode, SaxonType.Item,
                ];
                Line(p + "containsNodeKind", () => string.Concat(kinds.Select(k => AxisInfo.ContainsNodeKind(a, k) ? '1' : '0')));
                Line(p + "inverse", () => J(AxisInfo.InverseAxis[a]) + " " + J(AxisInfo.ExcludeSelfAxis[a]));
                foreach (var u in Origins)
                {
                    Line(p + "getTargetUType " + U(u), () => U(AxisInfo.GetTargetUType(u, a)));
                }
            }
        }
        foreach (var v in new[] { -5, 0, 1, 9, 10, 99, 100, 12345, 999999999, 1000000000, int.MaxValue })
        {
            Line("alphaKey " + J(v), () => Navigator.AlphaKey(v));
        }
    }

    // NoQNameTest has no toString of its own in the Java (it prints an identity hash), so both
    // sides print its class name.
    private static string Name(IQNameTest t) => t is NoQNameTest ? "NoQNameTest" : t.ToString()!;

    // --- QName tests ------------------------------------------------------------------------

    private List<IQNameTest> QNameTestList()
    {
        var pool = _config.NamePool;
        return
        [
            AnyQNameTest.Instance,
            NoQNameTest.Instance,
            new LocalQNameTest("a"),
            new LocalQNameTest("b"),
            new NamespaceQNameTest(U1),
            new NamespaceQNameTest(NamespaceUri.Null),
            new SpecificQNameTest(new StructuredQName("p", U1, "a"), pool),
            new SpecificQNameTest(new StructuredQName("", NamespaceUri.Null, "a"), pool),
            new PortableQNameTest(new StructuredQName("q", U1, "a")),
            new PortableQNameTest(new StructuredQName("", NamespaceUri.Null, "b")),
            new UnionQNameTest(new LocalQNameTest("a"), new NamespaceQNameTest(U2)),
            new UnionQNameTest(new SpecificQNameTest(new StructuredQName("", U1, "a"), pool),
                new SpecificQNameTest(new StructuredQName("", NamespaceUri.Null, "a"), pool)),
            new UnionQNameTest(new LocalQNameTest("a")),
            new UnionQNameTest(new NamespaceQNameTest(U3), new LocalQNameTest("zz")),
        ];
    }

    private void QNameTests()
    {
        var tests = QNameTestList();
        StructuredQName[] names =
        [
            new("", NamespaceUri.Null, "a"), new("", NamespaceUri.Null, "b"),
            new("x", U1, "a"), new("p", U1, "b"),
            new("", U2, "a"), new("y", U2, "c"),
            new("", U3, "zz"),
        ];
        for (var i = 0; i < tests.Count; i++)
        {
            var t = tests[i];
            var p = "qnameTest " + i + " ";
            if (t is not UnionQNameTest)
            {
                Line(p + "toString", () => Name(t));
                Line(p + "export", t.ExportQNameTest);
            }
            Line(p + "matches", () => string.Concat(names.Select(n => t.Matches(n) ? '1' : '0')));
            var rel = new StringBuilder();
            var eq = new StringBuilder();
            foreach (var u in tests)
            {
                try
                {
                    rel.Append(Affinity(t.Relationship(u)));
                }
                catch (ArgumentException)
                {
                    rel.Append('!');
                }
                eq.Append(t.Equals(u) ? '1' : '0');
            }
            Line(p + "relationship", rel.ToString);
            Line(p + "equals", eq.ToString);
        }
    }

    private static char Affinity(Affinity a) => a switch
    {
        Type.Affinity.SameType => '=',
        Type.Affinity.Subsumes => '>',
        Type.Affinity.SubsumedBy => '<',
        Type.Affinity.Disjoint => '0',
        _ => '~',
    };

    // --- Node types -------------------------------------------------------------------------

    private List<GNodeType> NodeTypeList()
    {
        var pool = _config.NamePool;
        return
        [
            AnyXNodeType.Instance,
            AnyGNodeType.Instance,
            NodeKindType.Document,
            NodeKindType.Element,
            NodeKindType.Attribute,
            NodeKindType.Text,
            NodeKindType.Comment,
            NodeKindType.ProcessingInstruction,
            NodeKindType.Namespace,
            NodeKindType.Of(SaxonType.Element),
            NodeKindType.MakeNodeKindTest(SaxonType.XNode),
            new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config),
            new NamedXNodeType(SaxonType.Element, new LocalQNameTest("b"), _config),
            new NamedXNodeType(SaxonType.Attribute, new NamespaceQNameTest(U1), _config),
            new NamedXNodeType(SaxonType.ProcessingInstruction, new StructuredQName("", NamespaceUri.Null, "target"), _config),
            new NamedXNodeType(SaxonType.Element, AnyQNameTest.Instance, Untyped.Instance, true, _config),
            new NamedXNodeType(SaxonType.Element, null, AnyType.Instance, true, _config),
            new NamedXNodeType(SaxonType.Element, new SpecificQNameTest(new StructuredQName("", NamespaceUri.Null, "a"), pool),
                BuiltInAtomicType.String, false, _config),
            new NamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance, BuiltInAtomicType.UntypedAtomic, true, _config),
            new NamedXNodeType(SaxonType.Attribute, new LocalQNameTest("x"), BuiltInAtomicType.Decimal, true, _config),
            new NamedXNodeType(SaxonType.Namespace, new LocalQNameTest("p"), _config),
            new NamedXNodeType(SaxonType.Element, new NamespaceQNameTest(U2), AnyType.Instance, false, _config),
            new PortableNamedXNodeType(SaxonType.Element, new StructuredQName("", U1, "a")),
            new PortableNamedXNodeType(SaxonType.Attribute, new LocalQNameTest("x")),
            new PortableNamedXNodeType(SaxonType.ProcessingInstruction, new StructuredQName("", NamespaceUri.Null, "target")),
            new PortableNamedXNodeType(SaxonType.Namespace, new StructuredQName("", NamespaceUri.Null, "q")),
            new DocumentNodeType(NodeKindType.Element),
            new DocumentNodeType(new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config)),
            new DocumentNodeType(new NamedXNodeType(SaxonType.Element, null, AnyType.Instance, true, _config)),
        ];
    }

    private void NodeTypes()
    {
        var types = NodeTypeList();
        for (var i = 0; i < types.Count; i++)
        {
            var t = types[i];
            var p = "nodeType " + i + " ";
            Line(p + "toString", t.ToString);
            Line(p + "toShortString", t.ToShortString);
            Line(p + "priority", () => J(t.DefaultPriority) + " " + J(t.NormalizedDefaultPriority));
            Line(p + "uType", () => U(t.UType));
            Line(p + "primitive", () => J(t.PrimitiveType) + " " + t.PrimitiveItemType);
            if (!(t is PortableNamedXNodeType pt && pt.NodeKind != SaxonType.Element))
            {
                // Java bug: PortableNamedXNodeType says "NA" for every kind but elements (SAXON-BUGS.md).
                Line(p + "alphaCode", () => t.BasicAlphaCode);
            }
            Line(p + "atomizedItemType", () => t.AtomizedItemType);
            Line(p + "isAtomizable", () => t.IsAtomizable);
            Line(p + "isNillable", () => t.IsNillable);
            Line(p + "genre", () => t.Genre);
            Line(p + "normalize", () => t.NormalizeItemType().ToString());
            Line(p + "qnameTest", () => t.QNameTest.ToString());
            Line(p + "asXNodeTest", () => t.AsXNodeTest(_config).ToString());
            Line(p + "contentType", () => t.ContentType.EQName);
            if (t is XNodeType x)
            {
                Line(p + "allowedNodeNames", () => Name(x.AllowedNodeNames));
            }
            if (t is NamedXNodeType n)
            {
                Line(p + "export", n.ToExportString);
                Line(p + "named", () => (n.RequiredFingerprint == -1 ? "-1" : "fp") + " " + J(n.MatchingNodeName)
                                        + " " + J(n.IsFingerprintSufficient) + " " + J(n.NodeKind));
            }
            if (!(t is NamedXNodeType or DocumentNodeType))
            {
                // Java bug: NamedXNodeType's and DocumentNodeType's explainMismatch cast any item to
                // NodeInfo (SAXON-BUGS.md).
                Line(p + "explainMismatch string", () => t.ExplainMismatch(new StringValue("s")));
            }
            Line(p + "matches string", () => t.Matches(new StringValue("s")));
            Line(p + "equals", () => string.Concat(types.Select(u => t.Equals(u) ? '1' : '0')));
        }
    }

    // --- Documents --------------------------------------------------------------------------

    private static string Label(IGNode g)
    {
        var n = (INodeInfo)g;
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
                sb.Append(Label((IGNode)c));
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

    private List<INodePredicate?> AxisPredicates() =>
    [
        null,
        AnyGNode.Instance,
        NodeKindType.Element,
        NodeKindType.Text,
        new NamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Null, "a"), _config),
        new PortableNamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance),
    ];

    private void Document(string name, INodeInfo root)
    {
        var all = new List<INodeInfo>();
        Collect(root, all);
        var types = NodeTypeList();
        var preds = AxisPredicates();
        string[] predNames = ["null", "any", "element()", "text()", "element(a)", "attribute(*)"];
        Line(name + " nodes", () => string.Join(" ", all.Select(Label)));
        foreach (var n in all)
        {
            var p = name + " " + Label(n) + " ";
            var isNs = n.NodeKind == SaxonType.Namespace;
            Line(p + "info", () => J(n.NodeKind) + " [" + n.DisplayName + "] [" + n.LocalPart + "] ["
                                   + n.Prefix + "] [" + n.Uri + "] " + J(n.HasChildNodes) + " " + J(n.Genre));
            Line(p + "stringValue", () => n.StringValue);
            Line(p + "toShortString", n.ToShortString);
            Line(p + "qName", () => n.QName.EQName + " " + Navigator.GetNodeName(n)!.EQName);
            Line(p + "schemaType", () => n.SchemaType is null ? "null" : n.SchemaType.EQName);
            if (!(isNs && n.LocalPart.Length == 0))
            {
                // Java bug: the default namespace's path misses a parenthesis (SAXON-BUGS.md).
                Line(p + "getPath", () => Navigator.GetPath(n));
            }
            Line(p + "absolutePath", () =>
            {
                var a = Navigator.GetAbsolutePath(n);
                return a.GetPathUsingUris() + " " + a.GetPathUsingPrefixes() + " " + a.GetPathUsingAbbreviatedUris()
                       + " " + J(AbsolutePath.PathToNode(n).Equals(a));
            });
            Line(p + "getNumberSimple", () => Navigator.GetNumberSimple(n));
            Line(p + "siblingPosition", () => Navigator.GetSiblingPosition(n, NodeKindType.Element, 100));
            Line(p + "attributes", () =>
            {
                var sb = new StringBuilder();
                foreach (var att in n.Attributes())
                {
                    sb.Append(att.NodeName.DisplayName).Append('=').Append(att.Value).Append(';');
                }
                return sb.ToString();
            });
            Line(p + "attributeValues", () => J(Navigator.GetAttributeValue(n, NamespaceUri.Null, "x")) + " "
                                              + J(Navigator.GetInheritedAttributeValue(n, NamespaceUri.Xml, "lang")));
            Line(p + "nameOfNode", () =>
            {
                var nn = NameOfNode.MakeName(n);
                return nn.DisplayName + " " + nn.StructuredQName.EQName + " " + J(nn.HasUri(U1))
                       + " " + J(nn.Equals(new FingerprintedQName(n.Prefix, n.NamespaceUri, n.LocalPart)))
                       + " " + nn.NamespaceBinding;
            });
            if (!_tiny)
            {
                Line(p + "[test tree] generateId", () =>
                {
                    var sb = new StringBuilder();
                    n.GenerateId(sb);
                    return sb.ToString();
                });
            }
            if (!_tiny && n is ISiblingCountingNode s)
            {
                Line(p + "[test tree] sequentialKey", () =>
                {
                    var sb = new StringBuilder();
                    Navigator.AppendSequentialKey(s, sb, false);
                    return sb.ToString();
                });
            }
            for (var axis = 0; axis < AxisInfo.PrecedingOrAncestor; axis++)
            {
                var a = axis;
                for (var k = 0; k < preds.Count; k++)
                {
                    var pred = preds[k];
                    Line(p + AxisInfo.AxisName[a] + "::" + predNames[k], () => Labels(Navigator.IterateAxis(n, a, pred)));
                }
            }
            Line(p + "preceding-or-ancestor", () => Labels(Navigator.IteratePrecedingOrAncestorAxis(n, null)));
            Line(p + "preceding-or-ancestor::element()", () => Labels(Navigator.IteratePrecedingOrAncestorAxis(n, NodeKindType.Element)));
            Line(p + "compareOrder", () => string.Concat(all.Select(m =>
            {
                var c = n.CompareOrder(m);
                return c < 0 ? '<' : c == 0 ? '=' : '>';
            })));
            Line(p + "comparePosition", () => string.Concat(all.Select(m =>
            {
                try
                {
                    return AxisInfo.AxisName[Navigator.ComparePosition(n, m)][0];
                }
                catch (NotSupportedException)
                {
                    return '!';
                }
            })));
            Line(p + "isAncestorOrSelf", () => string.Concat(all.Select(m => Navigator.IsAncestorOrSelf(n, m) ? '1' : '0')));
            Line(p + "haveSameName", () => string.Concat(all.Select(m => Navigator.HaveSameName(n, m) ? '1' : '0')));
            Line(p + "matches", () => string.Concat(types.Select(t => t.Matches(n) ? '1' : '0')));
            Line(p + "explainMismatch", () =>
            {
                var sb = new StringBuilder();
                for (var k = 0; k < types.Count; k++)
                {
                    var t = types[k];
                    if (!t.Matches(n))
                    {
                        sb.Append(J(k)).Append(':').Append(t.ExplainMismatch(n) ?? "-").Append("; ");
                    }
                }
                return sb.ToString();
            });
        }
    }
}
