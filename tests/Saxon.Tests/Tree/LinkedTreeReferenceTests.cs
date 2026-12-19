// New in the port: checks the linked tree against Saxon-HE's own Java.
// tools/reference/LinkedTreeReference.java parses the documents in LinkedTreeReference.inputs.txt
// into Saxon's Java linked tree, builds trees from events, changes trees in place, and wrote what
// the nodes answer to LinkedTreeReference.expected.txt (CI's Java job checks that file is still
// what the Java says). This does the same with the port, from System.Xml.XmlReader, in the same
// order and format, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tests.Tree;

public class LinkedTreeReferenceTests
{
    private static readonly string[] PredNames =
        ["null", "any", "element()", "text()", "element(a)", "attribute(*)", "lambda(a)"];

    private const string ChangeDoc =
        "<r xmlns:p='urn:p'><a x='1' xml:id='ia'>one<b/>two</a><c p:y='2'/><?pi data?><!--note--><d>t</d></r>";

    private readonly Configuration _config = new();
    private readonly List<string> _out = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Tree");
        var expected = File.ReadAllLines(Path.Combine(dir, "LinkedTreeReference.expected.txt"), Encoding.UTF8);
        var docs = File.ReadAllLines(Path.Combine(dir, "LinkedTreeReference.inputs.txt"), Encoding.UTF8);
        for (var i = 0; i < docs.Length; i++)
        {
            if (docs[i].Length == 0)
            {
                continue;
            }
            var name = "doc " + J(i + 1);
            var systemId = "http://example.com/dir/doc" + J(i + 1) + ".xml";
            var xml = docs[i];
            Line(name + " parse", () =>
            {
                var info = Parse(xml, systemId);
                Document(name, (DocumentImpl)info.RootNode);
                return "done";
            });
        }
        Events();
        Changes();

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

    private ITreeInfo Parse(string xml, string systemId) =>
        _config.BuildDocumentTree(new StringReader(xml), systemId, TreeModel.LinkedTree);

    // Java's string conversion of what an operation answers.
    private static string J(object? v) => v switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        Durability d => d.ToString().ToUpperInvariant(),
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
        catch (InvalidOperationException)
        {
            r = "!state";
        }
        catch (Exception)
        {
            r = "!other";
        }
        _out.Add(op + "\t" + Esc(r));
    }

    // --- Labels and dumps -------------------------------------------------------------------

    private static string NsMap(NamespaceMap m)
    {
        var sb = new StringBuilder("{");
        foreach (var b in m)
        {
            sb.Append(b.Prefix).Append('=').Append(b.NamespaceUri).Append(';');
        }
        return sb.Append('}').ToString();
    }

    // Node labels: the path of child positions from the root, "@name" for attributes, "ns:prefix"
    // for namespaces.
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

    private static string Label(INodeInfo? n, bool orNull) => n is null && orNull ? "null" : Label(n!);

    private static string Labels(ISequenceIterator iter) =>
        string.Join(" ", iter.AsEnumerable().Select(c => Label((INodeInfo)c)));

    // The tree under a node, with each child's sibling position after it.
    private static string Dump(INodeInfo n)
    {
        var sb = new StringBuilder();
        Dump(n, sb);
        return sb.ToString();
    }

    private static void Dump(INodeInfo n, StringBuilder sb)
    {
        switch (n.NodeKind)
        {
            case SaxonType.Document:
                sb.Append("#doc[");
                DumpChildren(n, sb);
                sb.Append(']');
                break;
            case SaxonType.Element:
                sb.Append('<').Append(n.DisplayName).Append(' ').Append(NsMap(n.AllNamespaces!));
                foreach (var a in n.IterateAttributeAxis(null).AsEnumerable())
                {
                    var att = (INodeInfo)a;
                    sb.Append(' ').Append(att.DisplayName).Append("=\"").Append(att.StringValue).Append('"')
                        .Append(att.IsId ? "!id" : "").Append('@').Append(J(((NodeImpl)att).SiblingPosition));
                }
                sb.Append('>');
                DumpChildren(n, sb);
                sb.Append("</>");
                break;
            case SaxonType.Text:
                sb.Append('\'').Append(n.StringValue).Append('\'');
                break;
            case SaxonType.Comment:
                sb.Append("<!--").Append(n.StringValue).Append("-->");
                break;
            case SaxonType.ProcessingInstruction:
                sb.Append("<?").Append(n.DisplayName).Append(' ').Append(n.StringValue).Append("?>");
                break;
            default:
                sb.Append('?').Append(J(n.NodeKind));
                break;
        }
    }

    private static void DumpChildren(INodeInfo n, StringBuilder sb)
    {
        foreach (var c in n.IterateChildAxis(null).AsEnumerable())
        {
            Dump((INodeInfo)c, sb);
            sb.Append('@').Append(J(((NodeImpl)c).SiblingPosition));
        }
    }

    private static string Id(INodeInfo n)
    {
        var sb = new StringBuilder();
        n.GenerateId(sb);
        var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "^d[0-9]+", "d#");
        return System.Text.RegularExpressions.Regex.Replace(s, "h-?[0-9]+", "h#");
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

    private static List<INodeInfo> All(INodeInfo root)
    {
        var all = new List<INodeInfo>();
        Collect(root, all);
        return all;
    }

    private static string Order(List<INodeInfo> all) =>
        string.Join(" ", all.Select(n => new string(all.Select(m =>
        {
            var c = n.CompareOrder(m);
            return c < 0 ? '<' : c == 0 ? '=' : '>';
        }).ToArray())));

    private static string Ids(List<INodeInfo> all) => string.Join(" ", all.Select(Id));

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

    // --- Parsed documents -------------------------------------------------------------------

    // Comments and processing instructions keep the parser's location, which isn't the same
    // with SAX as with an XmlReader (ARCHITECTURE.md); the events below check them instead.
    private static string Location(INodeInfo n) =>
        n.NodeKind is SaxonType.Comment or SaxonType.ProcessingInstruction
            ? J(n.LineNumber) + " -"
            : J(n.LineNumber) + " " + J(n.ColumnNumber);

    private void Document(string name, DocumentImpl root)
    {
        var all = All(root);
        var preds = Predicates();
        Line(name + " dump", () => Dump(root));
        Line(name + " nodes", () => string.Join(" ", all.Select(Label)));
        Line(name + " tree", () => J(root.IsTyped) + " " + J(root.IsMutable) + " " + J(root.Durability) + " "
                                   + J(root.IsImaginary) + " " + Label(root.DocumentElement, true));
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
            Line(p + "generateId", () => Id(n));
            Line(p + "flags", () => J(n.IsId) + " " + J(n.IsIdref) + " " + J(n.IsNilled) + " "
                                    + (n.SchemaType is null ? "null" : n.SchemaType.EQName) + " "
                                    + Location(n));
            Line(p + "position", () => n is NodeImpl ni
                ? J(ni.SiblingPosition) + " " + Label(n.Root) + " " + J(ni.IsDeleted) + " "
                  + J(ReferenceEquals(ni.PhysicalRoot, root))
                : "-");
            Line(p + "steps", () =>
            {
                if (n is not NodeImpl ni)
                {
                    return "-";
                }
                return Label(ni.FirstChild, true) + " " + Label(ni.LastChild, true) + " "
                       + Label(ni.NextSibling, true) + " " + Label(ni.PreviousSibling, true) + " "
                       + Label(ni.PreviousInDocument, true) + " " + Label(ni.GetNextInDocument(null), true) + " "
                       + Label(ni.GetSuccessorElement(null, null, null), true) + " "
                       + Label(ni.GetSuccessorElement(null, NamespaceUri.Null, "a"), true);
            });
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
                if (n is ElementImpl e)
                {
                    sb.Append(" [").Append(J(e.GetUriForPrefix("", true))).Append("] [")
                        .Append(J(e.GetUriForPrefix("", false))).Append("] ")
                        .Append(J(e.GetUriForPrefix("p", false))).Append(' ')
                        .Append(J(e.IsInScopeNamespace(NamespaceUri.Of("urn:p"))));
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
            Line(p + "children", () =>
            {
                var sb = new StringBuilder();
                foreach (var c in n.Children())
                {
                    sb.Append(Label(c)).Append(' ');
                }
                sb.Append('|');
                foreach (var c in n.Children(NodeKindType.Element))
                {
                    sb.Append(' ').Append(Label(c));
                }
                return sb.ToString();
            });
            Line(p + "compareOrder", () => new string(all.Select(m =>
            {
                var c = n.CompareOrder(m);
                return c < 0 ? '<' : c == 0 ? '=' : '>';
            }).ToArray()));
            Line(p + "equals", () => new string(all.Select(m => n.Equals(m) ? '1' : '0').ToArray()));
        }
        foreach (var id in new[] { "i1", "i2", " i2 ", "nope" })
        {
            Line(name + " selectID " + id, () =>
                Label(root.SelectId(id, false), true) + " " + Label(root.SelectId(id, true), true));
        }
        // Copies: the document, and each element child of the document element, into a new tree.
        foreach (var opts in new[] { CopyOptions.AllNamespaces, 0 })
        {
            var p = name + " copy " + J(opts) + " ";
            Line(p + "document", () =>
            {
                var b = new LinkedTreeBuilder(new PipelineConfiguration(_config)) { SystemId = "urn:copy" };
                b.Open();
                root.Copy(b, opts, Loc.None);
                b.Close();
                var r = b.CurrentRoot!;
                return Dump(r) + " " + J(r.BaseUri) + " " + Ids(All(r));
            });
            var top = root.DocumentElement;
            if (top is null)
            {
                continue;
            }
            foreach (var c in top.IterateChildAxis(NodeKindType.Element).AsEnumerable().ToList())
            {
                var kid = (INodeInfo)c;
                var q = p + Label(kid) + " ";
                Line(q + "element", () =>
                {
                    var b = new LinkedTreeBuilder(new PipelineConfiguration(_config));
                    b.Open();
                    kid.Copy(b, opts, Loc.None);
                    b.Close();
                    var r = b.CurrentRoot!;
                    var phys = ((NodeImpl)r).PhysicalRoot!;
                    return Dump(r) + " " + Label(r) + " " + J(r.Parent is null) + " " + J(ReferenceEquals(r.Root, r))
                           + " " + J(phys.IsImaginary) + " " + J(ReferenceEquals(phys.DocumentElement, r)) + " "
                           + Ids(All(r)) + " " + Order(All(r));
                });
            }
        }
    }

    // --- Trees from events --------------------------------------------------------------------

    private static IAttributeMap Atts(params AttributeInfo[] list)
    {
        IAttributeMap m = EmptyAttributeMap.Instance;
        foreach (var a in list)
        {
            m = m.Put(a);
        }
        return m;
    }

    private static AttributeInfo Att(string local, string value, int props) =>
        new(new NoNamespaceName(local), BuiltInAtomicType.UntypedAtomic, value, Loc.None, props);

    private static FingerprintedQName El(string local) => new("", NamespaceUri.Null, local);

    private void Events()
    {
        foreach (var numbering in new[] { true, false })
        {
            foreach (var withDocument in new[] { true, false })
            {
                var p = "events " + J(numbering) + " " + J(withDocument) + " ";
                Line(p + "build", () =>
                {
                    var b = new LinkedTreeBuilder(new PipelineConfiguration(_config))
                    {
                        LineNumbering = numbering,
                        SystemId = "urn:s",
                        BaseUri = "urn:base",
                    };
                    var m = b.GetBuilderMonitor();
                    var marked = new List<INodeInfo?>();
                    m.Open();
                    if (withDocument)
                    {
                        m.MarkNextNode(SaxonType.Document);
                        m.StartDocument(0);
                        marked.Add(m.MarkedNode);
                        m.Comment(StringView.Of("top"), new Loc("urn:c", 1, 3), 0);
                    }
                    m.MarkNextNode(SaxonType.Element);
                    m.StartElement(El("r"), Untyped.Instance, Atts(Att("a", "1", 0)), NamespaceMap.Empty,
                        new Loc(null, 2, 5), 0);
                    marked.Add(m.MarkedNode);
                    m.Characters(StringView.Of("x"), new Loc("urn:s", 3, 1), 0);
                    m.Characters(StringView.Of("y"), new Loc("urn:s", 3, 2), 0);
                    m.Comment(StringView.Of("c"), new Loc("urn:c", 4, 2), 0);
                    m.ProcessingInstruction("pi", StringView.Of("d"), new Loc("urn:p", 5, 9), 0);
                    m.StartElement(El("a"), Untyped.Instance,
                        Atts(new AttributeInfo(new FingerprintedQName("xml", NamespaceUri.Xml, "id"),
                            BuiltInAtomicType.UntypedAtomic, "  sp\t", Loc.None, 0)),
                        NamespaceMap.Empty, new Loc("urn:other", 6, 7),
                        ReceiverOption.TopInEntity | ReceiverOption.NilledElement);
                    m.Characters(StringView.Of("t"), new Loc("urn:other", 8, 70000), 0);
                    m.EndElement();
                    m.Characters(StringView.Of(""), new Loc("urn:s", 9, 1), 0);
                    m.StartElement(El("b"), Untyped.Instance, Atts(), NamespaceMap.Empty, Loc.None, 0);
                    m.Characters(StringView.Of("u"), new Loc("urn:s", 70000, 1), 0);
                    m.EndElement();
                    m.EndElement();
                    if (withDocument)
                    {
                        m.EndDocument();
                    }
                    m.Close();
                    var r = b.CurrentRoot!;
                    var all = All(r);
                    var sb = new StringBuilder(Dump(r));
                    sb.Append(" | ").Append(Label(r)).Append(' ').Append(J(r.NodeKind));
                    foreach (var n in marked)
                    {
                        sb.Append(" mark:").Append(Label(n, true));
                    }
                    foreach (var n in all)
                    {
                        sb.Append(" | ").Append(Label(n)).Append(' ').Append(J(n.LineNumber)).Append(' ')
                            .Append(J(n.ColumnNumber)).Append(' ').Append(J(n.SystemId)).Append(' ')
                            .Append(J(n.BaseUri)).Append(' ').Append(J(n.IsNilled)).Append(' ').Append(Id(n));
                    }
                    var doc = ((NodeImpl)r).PhysicalRoot!;
                    sb.Append(" | ").Append(J(doc.IsImaginary)).Append(' ').Append(Label(doc.SelectId("sp", false)!));
                    return sb.ToString();
                });
            }
        }
    }

    // --- Changes in place -----------------------------------------------------------------------

    private DocumentImpl Fresh() => (DocumentImpl)Parse(ChangeDoc, "http://example.com/change.xml");

    private static NodeImpl At(DocumentImpl doc, params int[] path)
    {
        NodeImpl n = doc;
        foreach (var k in path)
        {
            n = (NodeImpl)n.IterateChildAxis(null).Next()!;
            for (var i = 1; i < k; i++)
            {
                n = n.NextSibling!;
            }
        }
        return n;
    }

    private static NodeImpl Attr(NodeImpl e, string local) =>
        e.IterateAttributeAxis(null).AsEnumerable().Cast<NodeImpl>().First(a => a.LocalPart == local);

    private Orphan OrphanAttribute()
    {
        var o = new Orphan(_config);
        o.SetNodeKind(SaxonType.Attribute);
        o.SetNodeName(new NoNamespaceName("z"));
        o.SetStringValue(StringView.Of("9"));
        return o;
    }

    private INodeInfo[] Foreign()
    {
        // text, a comment and a processing instruction of another tree model: copied in
        var t = _config.BuildDocumentTree(new StringReader("<f>k<!--l--><?m n?></f>"), "urn:f");
        var f = (INodeInfo)t.RootNode.IterateChildAxis(null).Next()!;
        return f.IterateChildAxis(null).AsEnumerable().Cast<INodeInfo>().ToArray();
    }

    private INodeInfo Built()
    {
        // an element made with the tree's own builder, as XQuery Update makes them
        var b = Fresh().NewBuilder();
        b.Open();
        b.StartElement(El("g"), Untyped.Instance, Atts(Att("h", "i", 0)), NamespaceMap.Empty, Loc.None, 0);
        b.Characters(StringView.Of("j"), Loc.None, 0);
        b.EndElement();
        b.Close();
        return b.CurrentRoot!;
    }

    private void Change(string name, Action<DocumentImpl> c) =>
        Line("change " + name, () =>
        {
            var doc = Fresh();
            c(doc);
            var all = All(doc);
            var ia = doc.SelectId("ia", false);
            var @in = doc.SelectId("in", false);
            return Dump(doc) + " | " + Ids(all) + " | " + Order(all) + " | " + Label(ia, true) + " "
                   + Label(@in, true) + " " + doc.StringValue;
        });

    private static TextImpl Text(string s) => new(StringView.Of(s));

    private void Changes()
    {
        Change("none", doc => { });
        Change("insert children at start", doc => At(doc, 1, 1).InsertChildren([Text("zero"), Text("half")], true, true));
        Change("insert children at end", doc => At(doc, 1, 1).InsertChildren([Text("three")], false, true));
        Change("insert foreign children", doc => At(doc, 1, 2).InsertChildren(Foreign(), false, true));
        Change("insert foreign children at start of a text-only element", doc => At(doc, 1, 5).InsertChildren(Foreign(), true, true));
        Change("insert text before a text-only element's text", doc => At(doc, 1, 5).InsertChildren([Text("s")], true, true));
        Change("insert text after a text-only element's text", doc => At(doc, 1, 5).InsertChildren([Text("s")], false, true));
        Change("insert element into an empty element", doc => At(doc, 1, 2).InsertChildren([Built()], true, false));
        Change("insert siblings before", doc => At(doc, 1, 1, 2).InsertSiblings(
            [new CommentImpl(StringView.Of("x")), Text("y")], true, true));
        Change("insert siblings after", doc => At(doc, 1, 1, 2).InsertSiblings([Text("y")], false, true));
        Change("insert an element with an ID", doc =>
        {
            doc.SelectId("ia", false);
            At(doc, 1, 2).InsertChildren([Built()], false, true);
            At(doc, 1, 2, 1).AddAttribute(new NoNamespaceName("w"), BuiltInAtomicType.UntypedAtomic, " in ", ReceiverOption.IsId, true);
        });
        Change("delete text between", doc => At(doc, 1, 1, 2).Delete());
        Change("delete first text", doc => At(doc, 1, 1, 1).Delete());
        Change("delete an element with an ID", doc =>
        {
            doc.SelectId("ia", false);
            At(doc, 1, 1).Delete();
        });
        Change("delete a deleted node", doc =>
        {
            var n = At(doc, 1, 4);
            n.Delete();
            n.Delete();
            if (!n.IsDeleted || n.Parent is not null)
            {
                throw new InvalidOperationException();
            }
        });
        Change("delete attribute", doc => Attr(At(doc, 1, 1), "x").Delete());
        Change("delete ID attribute", doc =>
        {
            doc.SelectId("ia", false);
            Attr(At(doc, 1, 1), "id").Delete();
        });
        Change("delete text-only element's text", doc => At(doc, 1, 5, 1).Delete());
        Change("replace element by two", doc => At(doc, 1, 2).Replace([Text("p"), new CommentImpl(StringView.Of("q"))], true));
        Change("replace element by nothing", doc => At(doc, 1, 2).Replace([], true));
        Change("replace only child by two", doc => At(doc, 1, 5, 1).Replace([Text("p"), Text("q")], true));
        Change("replace only child by nothing", doc => At(doc, 1, 5, 1).Replace([], true));
        Change("replace a deleted node", doc =>
        {
            var n = At(doc, 1, 2);
            n.Delete();
            n.Replace([], true);
        });
        Change("replace attribute", doc => Attr(At(doc, 1, 1), "x").Replace([OrphanAttribute()], true));
        Change("replace attribute by an element", doc => Attr(At(doc, 1, 1), "x").Replace([Built()], true));
        Change("rename element", doc => At(doc, 1, 1).Rename(new FingerprintedQName("q", NamespaceUri.Of("urn:q"), "a2"), true));
        Change("rename element to bound prefix", doc => At(doc, 1, 1).Rename(new FingerprintedQName("p", NamespaceUri.Of("urn:p"), "a3"), true));
        Change("rename element to clashing prefix", doc => At(doc, 1, 1).Rename(new FingerprintedQName("p", NamespaceUri.Of("urn:other"), "a4"), true));
        Change("rename attribute", doc => Attr(At(doc, 1, 1), "x").Rename(new FingerprintedQName("q", NamespaceUri.Of("urn:q"), "x2"), true));
        Change("rename attribute to clashing prefix", doc => Attr(At(doc, 1, 1), "x").Rename(new FingerprintedQName("p", NamespaceUri.Of("urn:other"), "x3"), true));
        Change("rename processing instruction", doc => At(doc, 1, 3).Rename(new NoNamespaceName("pj"), true));
        Change("rename text", doc => At(doc, 1, 1, 1).Rename(new NoNamespaceName("pj"), true));
        Change("add attribute", doc => At(doc, 1, 2).AddAttribute(new FingerprintedQName("s", NamespaceUri.Of("urn:s"), "v"),
            BuiltInAtomicType.UntypedAtomic, "val", 0, true));
        Change("add attribute with clashing prefix", doc => At(doc, 1, 2).AddAttribute(new FingerprintedQName("p", NamespaceUri.Of("urn:z"), "v"),
            BuiltInAtomicType.UntypedAtomic, "val", 0, true));
        Change("add ID attribute", doc =>
        {
            doc.SelectId("ia", false);
            At(doc, 1, 5).AddAttribute(new NoNamespaceName("k"), BuiltInAtomicType.UntypedAtomic, " in ", ReceiverOption.IsId, true);
        });
        Change("remove attribute", doc =>
        {
            var e = At(doc, 1, 1);
            var x = Attr(e, "x");
            e.RemoveAttribute(x);
            if (!x.IsDeleted)
            {
                throw new InvalidOperationException();
            }
        });
        Change("remove attribute that isn't one", doc => At(doc, 1, 1).RemoveAttribute(At(doc, 1, 2)));
        Change("remove then add attribute", doc =>
        {
            var e = At(doc, 1, 1);
            e.RemoveAttribute(Attr(e, "x"));
            e.AddAttribute(new NoNamespaceName("x"), BuiltInAtomicType.UntypedAtomic, "new", 0, true);
        });
        Change("set attributes", doc => At(doc, 1, 2).SetAttributes(Atts(Att("n", "m", 0))));
        Change("set attributes of a text node", doc => At(doc, 1, 1, 1).SetAttributes(Atts()));
        Change("replace element value", doc => At(doc, 1, 1).ReplaceStringValue(StringView.Of("all")));
        Change("replace element value by nothing", doc => At(doc, 1, 1).ReplaceStringValue(StringView.Of("")));
        Change("replace text value", doc => At(doc, 1, 1, 3).ReplaceStringValue(StringView.Of("deux")));
        Change("replace text value by nothing", doc => At(doc, 1, 1, 3).ReplaceStringValue(StringView.Of("")));
        Change("replace attribute value", doc => Attr(At(doc, 1, 1), "x").ReplaceStringValue(StringView.Of("7")));
        Change("replace comment and processing instruction values", doc =>
        {
            At(doc, 1, 3).ReplaceStringValue(StringView.Of("data2"));
            At(doc, 1, 4).ReplaceStringValue(StringView.Of("note2"));
        });
        Change("replace document value", doc => doc.ReplaceStringValue(StringView.Of("x")));
        Change("add namespace inherited", doc => At(doc, 1, 1).AddNamespace(new NamespaceBinding("n", NamespaceUri.Of("urn:n")), true));
        Change("add namespace not inherited", doc => At(doc, 1, 1).AddNamespace(new NamespaceBinding("n", NamespaceUri.Of("urn:n")), false));
        Change("add namespace already there", doc => At(doc, 1, 1).AddNamespace(new NamespaceBinding("p", NamespaceUri.Of("urn:p")), true));
        Change("add clashing namespace", doc => At(doc, 1, 1).AddNamespace(new NamespaceBinding("p", NamespaceUri.Of("urn:z")), true));
        Change("add namespace undeclaration", doc => At(doc, 1, 1).AddNamespace(new NamespaceBinding("p", NamespaceUri.Null), true));
        Change("add namespace by prefix", doc =>
        {
            At(doc, 1, 1).AddNamespace("n", NamespaceUri.Of("urn:n"));
            At(doc, 1, 1).AddNamespace("n", NamespaceUri.Of("urn:n"));
        });
        Change("add clashing namespace by prefix", doc => At(doc, 1, 1).AddNamespace("p", NamespaceUri.Of("urn:z")));
        Change("remove namespace", doc => At(doc, 1, 1).RemoveNamespace("p"));
        Change("remove namespace used by an attribute", doc => At(doc, 1, 2).RemoveNamespace("p"));
        Change("remove namespace of a text node", doc => At(doc, 1, 1, 1).RemoveNamespace("p"));
        Change("type annotations", doc =>
        {
            var e = At(doc, 1, 1);
            e.SetTypeAnnotation(AnyType.Instance);
            Attr(e, "x").SetTypeAnnotation(BuiltInAtomicType.String);
            Attr(e, "x").RemoveTypeAnnotation();
            if (!ReferenceEquals(e.SchemaType, AnyType.Instance)
                || !ReferenceEquals(Attr(e, "x").SchemaType, BuiltInAtomicType.UntypedAtomic))
            {
                throw new InvalidOperationException();
            }
            e.RemoveTypeAnnotation();
        });
        Change("complex type on an attribute", doc => Attr(At(doc, 1, 1), "x").SetTypeAnnotation(AnyType.Instance));
        Change("new builder", doc =>
        {
            var b = doc.NewBuilder();
            b.Open();
            b.StartElement(El("nb"), Untyped.Instance, Atts(), NamespaceMap.Empty, Loc.None, 0);
            b.Characters(StringView.Of("v"), Loc.None, 0);
            b.EndElement();
            b.Close();
            At(doc, 1).InsertChildren([b.CurrentRoot!], true, true);
        });
        Change("insert siblings of the document", doc => doc.InsertSiblings([Text("x")], true, true));
        Change("replace the document element", doc => At(doc, 1).Replace([Built()], true));
        Change("reset indexes", doc =>
        {
            doc.SelectId("ia", false);
            doc.ResetIndexes();
        });
    }
}
