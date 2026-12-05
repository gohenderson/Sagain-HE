// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java node model
// (net.sf.saxon.om's NodeInfo, GNode, AxisInfo, NameOfNode and AbsolutePath, the node tests of
// net.sf.saxon.pattern and net.sf.saxon.type.gnode, net.sf.saxon.tree.NamespaceNode and the axis
// iterators of net.sf.saxon.tree.util.Navigator) on the documents in
// tests/Saxon.Tests/Om/NodeReference.inputs.txt, and prints what they answer, one
// "operation<TAB>result" line each.
// tests/Saxon.Tests/Om/NodeReferenceTests.cs runs the same operations on the C# port and checks it
// answers the same. CI's Java job runs this and fails if the committed NodeReference.expected.txt
// differs from what the Java says.
//
// The answers come from a small tree model written here (SimpleNode), the same in the Java and
// the C# test, which navigates with NodeInfo's default axis methods (Navigator): that's the code
// being ported. As a check on the check, each document is also parsed into Saxon's own tiny tree,
// and the program stops with an error if the tiny tree answers any question differently.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/NodeReference.java \
//       tests/Saxon.Tests/Om/NodeReference.inputs.txt > tests/Saxon.Tests/Om/NodeReference.expected.txt
//
// Keep it in step with NodeReferenceTests.cs: same operations, same order, same formatting.
//
// Calls that hit a bug in the Java (SAXON-BUGS.md) are skipped here and in the C# test alike
// (search for "Java bug"); the port's own tests (NodeTests.cs) cover what it does instead.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.om.*;
import net.sf.saxon.pattern.PortableNamedXNodeType;
import net.sf.saxon.pattern.UnionQNameTest;
import net.sf.saxon.pattern.nodetest.AnyGNode;
import net.sf.saxon.pattern.nodetest.NodePredicate;
import net.sf.saxon.pattern.qname.*;
import net.sf.saxon.str.StringView;
import net.sf.saxon.str.UnicodeString;
import net.sf.saxon.s9api.Location;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.iter.EmptyIterator;
import net.sf.saxon.tree.iter.ListIterator;
import net.sf.saxon.tree.util.Navigator;
import net.sf.saxon.tree.wrapper.SiblingCountingNode;
import net.sf.saxon.type.*;
import net.sf.saxon.type.gnode.*;
import net.sf.saxon.value.StringValue;

import javax.xml.transform.stream.StreamSource;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

public class NodeReference {

    interface Op {
        Object get() throws Exception;
    }

    static final Configuration config = new Configuration();
    static List<String> out = new ArrayList<>();
    // True while answering for the tiny tree: questions only the test tree can answer are left out.
    static boolean tiny = false;

    static void line(String op, Op o) {
        String r;
        try {
            Object v = o.get();
            r = v == null ? "null" : v.toString();
        } catch (XPathException e) {
            r = "!" + e.getMessage();
        } catch (UncheckedXPathException e) {
            r = "!" + e.getXPathException().getMessage();
        } catch (UnsupportedOperationException e) {
            r = "!unsupported";
        } catch (IllegalArgumentException e) {
            r = "!argument";
        } catch (ArrayIndexOutOfBoundsException e) {
            r = "!index";
        } catch (Exception | AssertionError e) {
            r = "!other";
        }
        out.add(op + "\t" + esc(r));
    }

    // A UType with its kinds sorted: its own toString lists them in HashSet order, which changes
    // from run to run.
    static String u(UType t) {
        List<String> parts = new ArrayList<>(List.of(t.toString().split("\\|")));
        Collections.sort(parts);
        return String.join("|", parts);
    }

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    public static void main(String[] args) throws Exception {
        List<String> docs = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        axes();
        qnameTests();
        nodeTypes();
        for (int i = 0; i < docs.size(); i++) {
            String xml = docs.get(i);
            if (xml.isEmpty()) {
                continue;
            }
            List<String> main = out;
            out = new ArrayList<>();
            tiny = false;
            NodeInfo simple = SimpleNode.build(parse(xml), null);
            document("doc " + (i + 1), simple);
            List<String> mine = out;
            out = new ArrayList<>();
            tiny = true;
            document("doc " + (i + 1), parse(xml));
            List<String> theirs = out;
            List<String> mineShared = new ArrayList<>();
            for (String s : mine) {
                if (!s.contains("[test tree] ")) {
                    mineShared.add(s);
                }
            }
            if (!mineShared.equals(theirs)) {
                for (int k = 0; k < Math.max(mineShared.size(), theirs.size()); k++) {
                    String a = k < mineShared.size() ? mineShared.get(k) : "(nothing)";
                    String b = k < theirs.size() ? theirs.get(k) : "(nothing)";
                    if (!a.equals(b)) {
                        System.err.println("The tiny tree disagrees with the test tree:\n  test: " + a + "\n  tiny: " + b);
                        System.exit(2);
                    }
                }
            }
            out = main;
            out.addAll(mine);
        }
        StringBuilder sb = new StringBuilder();
        for (String s : out) {
            sb.append(s).append('\n');
        }
        System.out.print(sb);
        System.out.flush();
    }

    static NodeInfo parse(String xml) throws XPathException {
        return config.buildDocumentTree(new StreamSource(new StringReader(xml))).getRootNode();
    }

    // --- AxisInfo -------------------------------------------------------------------------

    static final UType[] ORIGINS = {
            UType.DOCUMENT, UType.ELEMENT, UType.ATTRIBUTE, UType.TEXT, UType.COMMENT, UType.PI,
            UType.NAMESPACE, UType.CHILD_NODE_KINDS, UType.PARENT_NODE_KINDS, UType.XNODE, UType.JNODE,
            UType.GNODE, UType.VOID
    };
    static final int[] KINDS = {Type.DOCUMENT, Type.ELEMENT, Type.ATTRIBUTE, Type.TEXT, Type.COMMENT,
            Type.PROCESSING_INSTRUCTION, Type.NAMESPACE};

    static void axes() {
        String[] names = {"ancestor", "ancestor-or-self", "attribute", "child", "descendant",
                "descendant-or-self", "following", "following-or-self", "following-sibling",
                "following-sibling-or-self", "namespace", "parent", "preceding", "preceding-or-self",
                "preceding-sibling", "preceding-sibling-or-self", "self", "preceding-or-ancestor", "up", ""};
        for (String n : names) {
            line("getAxisNumber " + n, () -> AxisInfo.getAxisNumber(n));
        }
        for (int a = 0; a <= AxisInfo.PRECEDING_OR_ANCESTOR; a++) {
            int axis = a;
            String p = "axis " + a + " ";
            line(p + "info", () -> AxisInfo.axisName[axis] + " " + AxisInfo.principalNodeType[axis] + " "
                    + u(AxisInfo.principalNodeUType[axis]) + " " + AxisInfo.isForwards[axis] + " "
                    + AxisInfo.isPeerAxis[axis] + " " + AxisInfo.isSubtreeAxis[axis]);
            StringBuilder empty = new StringBuilder();
            for (int k : KINDS) {
                empty.append(AxisInfo.isAlwaysEmpty(axis, k) ? '1' : '0');
            }
            line(p + "isAlwaysEmpty", empty::toString);
            if (axis < AxisInfo.PRECEDING_OR_ANCESTOR) {
                StringBuilder contains = new StringBuilder();
                for (int k : new int[]{Type.DOCUMENT, Type.ELEMENT, Type.ATTRIBUTE, Type.TEXT, Type.COMMENT,
                        Type.PROCESSING_INSTRUCTION, Type.NAMESPACE, Type.XNODE, Type.GNODE, Type.ITEM}) {
                    contains.append(AxisInfo.containsNodeKind(axis, k) ? '1' : '0');
                }
                line(p + "containsNodeKind", contains::toString);
                line(p + "inverse", () -> AxisInfo.inverseAxis[axis] + " " + AxisInfo.excludeSelfAxis[axis]);
                for (UType o : ORIGINS) {
                    line(p + "getTargetUType " + u(o), () -> u(AxisInfo.getTargetUType(o, axis)));
                }
            }
        }
        for (int v : new int[]{-5, 0, 1, 9, 10, 99, 100, 12345, 999999999, 1000000000, Integer.MAX_VALUE}) {
            line("alphaKey " + v, () -> Navigator.alphaKey(v));
        }
    }

    /** NoQNameTest has no toString of its own (Java prints its identity hash), so print its class name. */
    static String name(QNameTest t) {
        return t instanceof NoQNameTest ? "NoQNameTest" : t.toString();
    }

    // --- QName tests ----------------------------------------------------------------------

    static final NamespaceUri U1 = NamespaceUri.of("urn:u1");
    static final NamespaceUri U2 = NamespaceUri.of("urn:u2");
    static final NamespaceUri U3 = NamespaceUri.of("urn:u3");

    static List<QNameTest> qnameTestList() {
        NamePool pool = config.getNamePool();
        List<QNameTest> t = new ArrayList<>();
        t.add(AnyQNameTest.getInstance());
        t.add(NoQNameTest.getInstance());
        t.add(new LocalQNameTest("a"));
        t.add(new LocalQNameTest("b"));
        t.add(new NamespaceQNameTest(U1));
        t.add(new NamespaceQNameTest(NamespaceUri.NULL));
        t.add(new SpecificQNameTest(new StructuredQName("p", U1, "a"), pool));
        t.add(new SpecificQNameTest(new StructuredQName("", NamespaceUri.NULL, "a"), pool));
        t.add(new PortableQNameTest(new StructuredQName("q", U1, "a")));
        t.add(new PortableQNameTest(new StructuredQName("", NamespaceUri.NULL, "b")));
        t.add(new UnionQNameTest(new LocalQNameTest("a"), new NamespaceQNameTest(U2)));
        t.add(new UnionQNameTest(new SpecificQNameTest(new StructuredQName("", U1, "a"), pool),
                new SpecificQNameTest(new StructuredQName("", NamespaceUri.NULL, "a"), pool)));
        t.add(new UnionQNameTest(new LocalQNameTest("a")));
        t.add(new UnionQNameTest(new NamespaceQNameTest(U3), new LocalQNameTest("zz")));
        return t;
    }

    static void qnameTests() {
        List<QNameTest> tests = qnameTestList();
        StructuredQName[] names = {
                new StructuredQName("", NamespaceUri.NULL, "a"), new StructuredQName("", NamespaceUri.NULL, "b"),
                new StructuredQName("x", U1, "a"), new StructuredQName("p", U1, "b"),
                new StructuredQName("", U2, "a"), new StructuredQName("y", U2, "c"),
                new StructuredQName("", U3, "zz")
        };
        for (int i = 0; i < tests.size(); i++) {
            QNameTest t = tests.get(i);
            String p = "qnameTest " + i + " ";
            if (!(t instanceof UnionQNameTest)) {
                // A union's toString and export list its tests in HashSet order, which the port
                // doesn't copy (ARCHITECTURE.md).
                line(p + "toString", () -> name(t));
                line(p + "export", t::exportQNameTest);
            }
            StringBuilder m = new StringBuilder();
            for (StructuredQName n : names) {
                m.append(t.matches(n) ? '1' : '0');
            }
            line(p + "matches", m::toString);
            StringBuilder rel = new StringBuilder();
            StringBuilder eq = new StringBuilder();
            for (QNameTest u : tests) {
                try {
                    rel.append(affinity(t.relationship(u)));
                } catch (IllegalArgumentException e) {
                    rel.append('!');
                }
                eq.append(t.equals(u) ? '1' : '0');
            }
            line(p + "relationship", rel::toString);
            line(p + "equals", eq::toString);
        }
    }

    static char affinity(Affinity a) {
        switch (a) {
            case SAME_TYPE: return '=';
            case SUBSUMES: return '>';
            case SUBSUMED_BY: return '<';
            case DISJOINT: return '0';
            default: return '~';
        }
    }

    // --- Node types -----------------------------------------------------------------------

    static List<GNodeType> nodeTypeList() {
        NamePool pool = config.getNamePool();
        List<GNodeType> t = new ArrayList<>();
        t.add(AnyXNodeType.getInstance());
        t.add(AnyGNodeType.getInstance());
        t.add(NodeKindType.DOCUMENT);
        t.add(NodeKindType.ELEMENT);
        t.add(NodeKindType.ATTRIBUTE);
        t.add(NodeKindType.TEXT);
        t.add(NodeKindType.COMMENT);
        t.add(NodeKindType.PROCESSING_INSTRUCTION);
        t.add(NodeKindType.NAMESPACE);
        t.add(NodeKindType.of(Type.ELEMENT));
        t.add(NodeKindType.makeNodeKindTest(Type.XNODE));
        t.add(new NamedXNodeType(Type.ELEMENT, new StructuredQName("", NamespaceUri.NULL, "a"), config));
        t.add(new NamedXNodeType(Type.ELEMENT, new LocalQNameTest("b"), config));
        t.add(new NamedXNodeType(Type.ATTRIBUTE, new NamespaceQNameTest(U1), config));
        t.add(new NamedXNodeType(Type.PROCESSING_INSTRUCTION, new StructuredQName("", NamespaceUri.NULL, "target"), config));
        t.add(new NamedXNodeType(Type.ELEMENT, AnyQNameTest.getInstance(), Untyped.INSTANCE, true, config));
        t.add(new NamedXNodeType(Type.ELEMENT, null, AnyType.INSTANCE, true, config));
        t.add(new NamedXNodeType(Type.ELEMENT, new SpecificQNameTest(new StructuredQName("", NamespaceUri.NULL, "a"), pool),
                BuiltInAtomicType.STRING, false, config));
        t.add(new NamedXNodeType(Type.ATTRIBUTE, AnyQNameTest.getInstance(), BuiltInAtomicType.UNTYPED_ATOMIC, true, config));
        t.add(new NamedXNodeType(Type.ATTRIBUTE, new LocalQNameTest("x"), BuiltInAtomicType.DECIMAL, true, config));
        t.add(new NamedXNodeType(Type.NAMESPACE, new LocalQNameTest("p"), config));
        t.add(new NamedXNodeType(Type.ELEMENT, new NamespaceQNameTest(U2), AnyType.INSTANCE, false, config));
        t.add(new PortableNamedXNodeType(Type.ELEMENT, new StructuredQName("", U1, "a")));
        t.add(new PortableNamedXNodeType(Type.ATTRIBUTE, new LocalQNameTest("x")));
        t.add(new PortableNamedXNodeType(Type.PROCESSING_INSTRUCTION, new StructuredQName("", NamespaceUri.NULL, "target")));
        t.add(new PortableNamedXNodeType(Type.NAMESPACE, new StructuredQName("", NamespaceUri.NULL, "q")));
        t.add(new DocumentNodeType(NodeKindType.ELEMENT));
        t.add(new DocumentNodeType(new NamedXNodeType(Type.ELEMENT, new StructuredQName("", NamespaceUri.NULL, "a"), config)));
        t.add(new DocumentNodeType(new NamedXNodeType(Type.ELEMENT, null, AnyType.INSTANCE, true, config)));
        return t;
    }

    static void nodeTypes() {
        List<GNodeType> types = nodeTypeList();
        TypeHierarchy th = config.getTypeHierarchy();
        for (int i = 0; i < types.size(); i++) {
            GNodeType t = types.get(i);
            String p = "nodeType " + i + " ";
            line(p + "toString", t::toString);
            line(p + "toShortString", t::toShortString);
            line(p + "priority", () -> t.getDefaultPriority() + " " + t.getNormalizedDefaultPriority());
            line(p + "uType", () -> u(t.getUType()));
            line(p + "primitive", () -> t.getPrimitiveType() + " " + t.getPrimitiveItemType());
            if (!(t instanceof PortableNamedXNodeType pt && pt.getNodeKind() != Type.ELEMENT)) {
                // Java bug: PortableNamedXNodeType says "NA" for every kind but elements (SAXON-BUGS.md).
                line(p + "alphaCode", t::getBasicAlphaCode);
            }
            line(p + "atomizedItemType", t::getAtomizedItemType);
            line(p + "isAtomizable", () -> t.isAtomizable(th));
            line(p + "isNillable", t::isNillable);
            line(p + "genre", t::getGenre);
            line(p + "normalize", () -> t.normalizeItemType().toString());
            line(p + "qnameTest", () -> t.getQNameTest().toString());
            line(p + "asXNodeTest", () -> t.asXNodeTest(config).toString());
            line(p + "contentType", () -> t.getContentType().getEQName());
            if (t instanceof XNodeType x) {
                line(p + "allowedNodeNames", () -> name(x.getAllowedNodeNames()));
            }
            if (t instanceof NamedXNodeType n) {
                line(p + "export", n::toExportString);
                line(p + "named", () -> (n.getRequiredFingerprint() == -1 ? "-1" : "fp") + " " + n.getMatchingNodeName()
                        + " " + n.isFingerprintSufficient() + " " + n.getNodeKind());
            }
            if (!(t instanceof NamedXNodeType || t instanceof DocumentNodeType)) {
                // Java bug: NamedXNodeType's and DocumentNodeType's explainMismatch cast any item to
                // NodeInfo (SAXON-BUGS.md).
                line(p + "explainMismatch string", () -> t.explainMismatch(new StringValue("s"), th).orElse(null));
            }
            line(p + "matches string", () -> t.matches(new StringValue("s")));
            StringBuilder eq = new StringBuilder();
            for (GNodeType u : types) {
                eq.append(t.equals(u) ? '1' : '0');
            }
            line(p + "equals", eq::toString);
        }
    }

    // --- Documents ------------------------------------------------------------------------

    // Node labels: the path of child positions from the root, "@name" for attributes, "ns:prefix"
    // for namespaces. They're computed the same way for both trees.
    static String label(GNode g) {
        NodeInfo n = (NodeInfo) g;
        NodeInfo parent = (NodeInfo) n.getParent();
        if (parent == null) {
            return "/";
        }
        String pre = label(parent);
        pre = pre.equals("/") ? "" : pre;
        switch (n.getNodeKind()) {
            case Type.ATTRIBUTE:
                return pre + "/@" + n.getDisplayName();
            case Type.NAMESPACE:
                return pre + "/ns:" + n.getLocalPart();
            default:
                int i = 1;
                SequenceIterator iter = parent.iterateChildAxis(null);
                for (Item c; (c = iter.next()) != null; i++) {
                    if (c.equals(n)) {
                        break;
                    }
                }
                return pre + "/" + i;
        }
    }

    static String labels(SequenceIterator iter) {
        StringBuilder sb = new StringBuilder();
        for (Item c; (c = iter.next()) != null; ) {
            if (sb.length() > 0) {
                sb.append(' ');
            }
            sb.append(label((GNode) c));
        }
        return sb.toString();
    }

    static void collect(NodeInfo n, List<NodeInfo> all) {
        all.add(n);
        if (n.getNodeKind() == Type.ELEMENT) {
            SequenceIterator ns = n.iterateNamespaceAxis(null);
            for (Item c; (c = ns.next()) != null; ) {
                all.add((NodeInfo) c);
            }
            SequenceIterator atts = n.iterateAttributeAxis(null);
            for (Item c; (c = atts.next()) != null; ) {
                all.add((NodeInfo) c);
            }
        }
        SequenceIterator kids = n.iterateChildAxis(null);
        for (Item c; (c = kids.next()) != null; ) {
            collect((NodeInfo) c, all);
        }
    }

    static List<NodePredicate> axisPredicates() {
        List<NodePredicate> p = new ArrayList<>();
        p.add(null);
        p.add(AnyGNode.TEST);
        p.add(NodeKindType.ELEMENT);
        p.add(NodeKindType.TEXT);
        p.add(new NamedXNodeType(Type.ELEMENT, new StructuredQName("", NamespaceUri.NULL, "a"), config));
        p.add(new PortableNamedXNodeType(Type.ATTRIBUTE, AnyQNameTest.getInstance()));
        return p;
    }

    static void document(String name, NodeInfo root) {
        List<NodeInfo> all = new ArrayList<>();
        collect(root, all);
        List<GNodeType> types = nodeTypeList();
        List<NodePredicate> preds = axisPredicates();
        String[] predNames = {"null", "any", "element()", "text()", "element(a)", "attribute(*)"};
        TypeHierarchy th = config.getTypeHierarchy();
        line(name + " nodes", () -> {
            StringBuilder sb = new StringBuilder();
            for (NodeInfo n : all) {
                sb.append(label(n)).append(' ');
            }
            return sb.toString().trim();
        });
        for (NodeInfo n : all) {
            String p = name + " " + label(n) + " ";
            boolean isNs = n.getNodeKind() == Type.NAMESPACE;
            line(p + "info", () -> n.getNodeKind() + " [" + n.getDisplayName() + "] [" + n.getLocalPart() + "] ["
                    + n.getPrefix() + "] [" + n.getURI() + "] " + n.hasChildNodes() + " " + n.getGenre());
            line(p + "stringValue", n::getStringValue);
            line(p + "toShortString", n::toShortString);
            line(p + "qName", () -> n.getQName().getEQName() + " " + Navigator.getNodeName(n).getEQName());
            line(p + "schemaType", () -> n.getSchemaType() == null ? "null" : n.getSchemaType().getEQName());
            if (!(isNs && n.getLocalPart().isEmpty())) {
                // Java bug: the default namespace's path misses a parenthesis (SAXON-BUGS.md).
                line(p + "getPath", () -> Navigator.getPath(n));
            }
            line(p + "absolutePath", () -> {
                AbsolutePath a = Navigator.getAbsolutePath(n);
                return a.getPathUsingUris() + " " + a.getPathUsingPrefixes() + " " + a.getPathUsingAbbreviatedUris()
                        + " " + AbsolutePath.pathToNode(n).equals(a);
            });
            line(p + "getNumberSimple", () -> Navigator.getNumberSimple(n, null));
            line(p + "siblingPosition", () -> Navigator.getSiblingPosition(n, NodeKindType.ELEMENT, 100));
            line(p + "attributes", () -> {
                StringBuilder sb = new StringBuilder();
                for (AttributeInfo att : n.attributes()) {
                    sb.append(att.getNodeName().getDisplayName()).append('=').append(att.getValue()).append(';');
                }
                return sb.toString();
            });
            line(p + "attributeValues", () -> Navigator.getAttributeValue(n, NamespaceUri.NULL, "x") + " "
                    + Navigator.getInheritedAttributeValue(n, NamespaceUri.XML, "lang"));
            line(p + "nameOfNode", () -> {
                NodeName nn = NameOfNode.makeName(n);
                return nn.getDisplayName() + " " + nn.getStructuredQName().getEQName() + " " + nn.hasURI(U1)
                        + " " + nn.equals(new FingerprintedQName(n.getPrefix(), n.getNamespaceUri(), n.getLocalPart()))
                        + " " + nn.getNamespaceBinding();
            });
            if (!tiny) {
                line(p + "[test tree] generateId", () -> {
                    StringBuilder sb = new StringBuilder();
                    n.generateId(sb);
                    return sb.toString();
                });
                if (n instanceof SiblingCountingNode s) {
                    line(p + "[test tree] sequentialKey", () -> {
                        StringBuilder sb = new StringBuilder();
                        Navigator.appendSequentialKey(s, sb, false);
                        return sb.toString();
                    });
                }
            }
            for (int a = 0; a < AxisInfo.PRECEDING_OR_ANCESTOR; a++) {
                int axis = a;
                for (int k = 0; k < preds.size(); k++) {
                    NodePredicate pred = preds.get(k);
                    line(p + AxisInfo.axisName[axis] + "::" + predNames[k],
                            () -> labels(Navigator.iterateAxis(n, axis, pred)));
                }
            }
            line(p + "preceding-or-ancestor", () -> labels(Navigator.iteratePrecedingOrAncestorAxis(n, null)));
            line(p + "preceding-or-ancestor::element()",
                    () -> labels(Navigator.iteratePrecedingOrAncestorAxis(n, NodeKindType.ELEMENT)));
            line(p + "compareOrder", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    int c = n.compareOrder(m);
                    sb.append(c < 0 ? '<' : c == 0 ? '=' : '>');
                }
                return sb.toString();
            });
            line(p + "comparePosition", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    try {
                        sb.append(AxisInfo.axisName[Navigator.comparePosition(n, m)].charAt(0));
                    } catch (UnsupportedOperationException e) {
                        sb.append('!');
                    }
                }
                return sb.toString();
            });
            line(p + "isAncestorOrSelf", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    sb.append(Navigator.isAncestorOrSelf(n, m) ? '1' : '0');
                }
                return sb.toString();
            });
            line(p + "haveSameName", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    sb.append(Navigator.haveSameName(n, m) ? '1' : '0');
                }
                return sb.toString();
            });
            line(p + "matches", () -> {
                StringBuilder sb = new StringBuilder();
                for (GNodeType t : types) {
                    sb.append(t.matches(n) ? '1' : '0');
                }
                return sb.toString();
            });
            line(p + "explainMismatch", () -> {
                StringBuilder sb = new StringBuilder();
                for (int k = 0; k < types.size(); k++) {
                    GNodeType t = types.get(k);
                    if (!t.matches(n)) {
                        sb.append(k).append(':').append(t.explainMismatch(n, th).orElse("-")).append("; ");
                    }
                }
                return sb.toString();
            });
        }
    }

    // --- The test tree --------------------------------------------------------------------

    // A tree model with nothing but parent, children, attributes and in-scope namespaces, which
    // leaves every other axis to NodeInfo's defaults. NodeReferenceTests.cs has the same one.
    static final class SimpleNode implements NodeInfo, SiblingCountingNode {
        final int kind;
        final String prefix;
        final NamespaceUri uri;
        final String local;
        String value;
        final SimpleNode parent;
        final List<SimpleNode> children = new ArrayList<>();
        final List<SimpleNode> attributes = new ArrayList<>();
        NamespaceMap namespaces;
        int siblingPosition;
        int order;
        TreeInfo tree;

        SimpleNode(int kind, String prefix, NamespaceUri uri, String local, SimpleNode parent) {
            this.kind = kind;
            this.prefix = prefix;
            this.uri = uri;
            this.local = local;
            this.parent = parent;
            this.tree = parent == null ? null : parent.tree;
        }

        // Copies a tree, node for node. (The C# test builds the same tree with XmlReader.)
        static SimpleNode build(NodeInfo source, SimpleNode parent) {
            SimpleNode n = new SimpleNode(source.getNodeKind(), source.getPrefix(), source.getNamespaceUri(),
                    source.getLocalPart(), parent);
            if (parent == null) {
                n.tree = new GenericTreeInfo(config, n);
            }
            n.value = source.getStringValue();
            if (n.kind == Type.ELEMENT) {
                n.namespaces = source.getAllNamespaces();
                SequenceIterator atts = source.iterateAttributeAxis(null);
                for (Item a; (a = atts.next()) != null; ) {
                    NodeInfo att = (NodeInfo) a;
                    SimpleNode s = new SimpleNode(Type.ATTRIBUTE, att.getPrefix(), att.getNamespaceUri(),
                            att.getLocalPart(), n);
                    s.value = att.getStringValue();
                    s.siblingPosition = n.attributes.size();
                    n.attributes.add(s);
                }
            }
            SequenceIterator kids = source.iterateChildAxis(null);
            for (Item c; (c = kids.next()) != null; ) {
                SimpleNode s = build((NodeInfo) c, n);
                s.siblingPosition = n.children.size();
                n.children.add(s);
            }
            if (parent == null) {
                number(n, new int[]{0});
            }
            return n;
        }

        static void number(SimpleNode n, int[] next) {
            n.order = next[0]++;
            for (SimpleNode a : n.attributes) {
                a.order = next[0]++;
            }
            for (SimpleNode c : n.children) {
                number(c, next);
            }
        }

        @Override public TreeInfo getTreeInfo() { return tree; }
        @Override public int getNodeKind() { return kind; }
        @Override public boolean equals(Object other) { return this == other; }
        @Override public int hashCode() { return order; }
        @Override public String getSystemId() { return null; }
        @Override public void setSystemId(String systemId) { }
        @Override public String getBaseURI() { return null; }
        @Override public Location saveLocation() { return this; }
        @Override public int compareOrder(GNode other) {
            if (other instanceof SimpleNode s) {
                return Navigator.compareOrder(this, s);
            }
            return -other.compareOrder(this);
        }
        @Override public boolean hasFingerprint() { return false; }
        @Override public int getFingerprint() { return -1; }
        @Override public String getLocalPart() { return local; }
        @Override public NamespaceUri getNamespaceUri() { return uri; }
        @Override public String getDisplayName() { return prefix.isEmpty() ? local : prefix + ":" + local; }
        @Override public String getPrefix() { return prefix; }
        @Override public UnicodeString getUnicodeStringValue() { return StringView.of(value); }
        @Override public AtomicSequence atomize() {
            return kind == Type.COMMENT || kind == Type.PROCESSING_INSTRUCTION
                    ? new StringValue(value) : StringValue.makeUntypedAtomic(StringView.of(value));
        }
        @Override public GNode getParent() { return parent; }
        @Override public String getAttributeValue(NamespaceUri u, String l) {
            for (SimpleNode a : attributes) {
                if (a.uri.equals(u) && a.local.equals(l)) {
                    return a.value;
                }
            }
            return null;
        }
        @Override public NodeInfo getRoot() { return parent == null ? this : parent.getRoot(); }
        @Override public boolean hasChildNodes() { return !children.isEmpty(); }
        @Override public NamespaceBinding[] getDeclaredNamespaces(NamespaceBinding[] buffer) {
            return kind == Type.ELEMENT ? NamespaceBinding.EMPTY_ARRAY : null;
        }
        @Override public NamespaceMap getAllNamespaces() { return kind == Type.ELEMENT ? namespaces : null; }
        @Override public SequenceIterator iterateAttributeAxis(NodePredicate predicate) {
            return Navigator.filter(new ListIterator.Of<>(attributes), predicate);
        }
        @Override public SequenceIterator iterateChildAxis(NodePredicate predicate) {
            return Navigator.filter(new ListIterator.Of<>(children), predicate);
        }
        @Override public SequenceIterator iterateFollowingSiblingAxis(NodePredicate predicate) {
            if (parent == null || kind == Type.ATTRIBUTE) {
                return EmptyIterator.INSTANCE;
            }
            List<SimpleNode> sibs = parent.children;
            return Navigator.filter(new ListIterator.Of<>(new ArrayList<>(sibs.subList(siblingPosition + 1, sibs.size()))), predicate);
        }
        @Override public SequenceIterator iteratePrecedingSiblingAxis(NodePredicate predicate) {
            if (parent == null || kind == Type.ATTRIBUTE) {
                return EmptyIterator.INSTANCE;
            }
            List<SimpleNode> before = new ArrayList<>(parent.children.subList(0, siblingPosition));
            Collections.reverse(before);
            return Navigator.filter(new ListIterator.Of<>(before), predicate);
        }
        @Override public void generateId(StringBuilder buffer) { buffer.append('N').append(order); }
        @Override public int getSiblingPosition() { return siblingPosition; }
    }
}
