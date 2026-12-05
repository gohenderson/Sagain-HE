// New in the port: not a port of a Saxon file. It parses the documents in
// tests/Saxon.Tests/Tree/TinyTreeReference.inputs.txt into Saxon-HE's own Java tiny tree
// (net.sf.saxon.tree.tiny, built by TinyBuilder from the SAX parser's events) and prints the
// tree's arrays and what its nodes answer, one "operation<TAB>result" line each: kinds, names,
// string values, typed values, base URIs, IDs, every axis through the tiny tree's own iterators,
// document order, copies into a new tree, and java.net.URI's resolve (which the port has as
// JavaUri, for xml:base).
// tests/Saxon.Tests/Tree/TinyTreeReferenceTests.cs builds the same trees with the port, from
// System.Xml.XmlReader, and checks it answers the same. CI's Java job runs this and fails if the
// committed TinyTreeReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/TinyTreeReference.java \
//       tests/Saxon.Tests/Tree/TinyTreeReference.inputs.txt > tests/Saxon.Tests/Tree/TinyTreeReference.expected.txt
//
// Keep it in step with TinyTreeReferenceTests.cs: same operations, same order, same formatting.
// The documents avoid what an XmlReader can't report (DTD attribute types, unparsed entities);
// ARCHITECTURE.md lists those.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.event.PipelineConfiguration;
import net.sf.saxon.expr.parser.Loc;
import net.sf.saxon.om.*;
import net.sf.saxon.pattern.PortableNamedXNodeType;
import net.sf.saxon.pattern.nodetest.AnyGNode;
import net.sf.saxon.pattern.nodetest.NodePredicate;
import net.sf.saxon.pattern.qname.AnyQNameTest;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.tiny.*;
import net.sf.saxon.type.Type;
import net.sf.saxon.type.gnode.NamedXNodeType;
import net.sf.saxon.type.gnode.NodeKindType;
import net.sf.saxon.value.AtomicValue;

import javax.xml.transform.stream.StreamSource;
import java.io.StringReader;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

public class TinyTreeReference {

    interface Op {
        Object get() throws Exception;
    }

    static final Configuration config = new Configuration();
    static final List<String> out = new ArrayList<>();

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
        } catch (Exception | AssertionError e) {
            r = "!other";
        }
        out.add(op + "\t" + esc(r));
    }

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    public static void main(String[] args) throws Exception {
        List<String> docs = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        for (int i = 0; i < docs.size(); i++) {
            String xml = docs.get(i);
            if (xml.isEmpty()) {
                continue;
            }
            String systemId = "http://example.com/dir/doc" + (i + 1) + ".xml";
            TreeInfo info = config.buildDocumentTree(new StreamSource(new StringReader(xml), systemId));
            document("doc " + (i + 1), (TinyNodeImpl) info.getRootNode());
        }
        uris();
        StringBuilder sb = new StringBuilder();
        for (String s : out) {
            sb.append(s).append('\n');
        }
        // UTF-8 whatever the platform's default, as the documents have characters beyond ASCII.
        java.io.PrintStream utf8 = new java.io.PrintStream(new java.io.FileOutputStream(java.io.FileDescriptor.out), false, StandardCharsets.UTF_8);
        utf8.print(sb);
        utf8.flush();
    }

    // --- The tree's arrays ----------------------------------------------------------------

    static String name(TinyTree t, int nameCode) {
        if (nameCode <= 0) { // none, or a parent pointer's 0
            return String.valueOf(nameCode);
        }
        return (nameCode >> 20) + ":" + t.getNamePool().getEQName(nameCode & NamePool.FP_MASK);
    }

    static String nsMap(NamespaceMap m) {
        StringBuilder sb = new StringBuilder("{");
        for (NamespaceBinding b : m) {
            sb.append(b.getPrefix()).append('=').append(b.getNamespaceUri()).append(';');
        }
        return sb.append('}').toString();
    }

    static void arrays(String p, TinyTree t) {
        line(p + "counts", () -> t.getNumberOfNodes() + " " + t.getNumberOfAttributes() + " " + t.isUsesNamespaces());
        for (int i = 0; i < t.getNumberOfNodes(); i++) {
            int n = i;
            line(p + "node " + n, () -> t.getNodeKindArray()[n] + " " + t.getNodeDepthArray()[n] + " "
                    + t.getNextPointerArray()[n] + " " + t.getAlphaArray()[n] + " " + t.getBetaArray()[n] + " "
                    + name(t, t.getNameCodeArray()[n]));
        }
        for (int i = 0; i < t.getNumberOfAttributes(); i++) {
            int a = i;
            line(p + "attribute " + a, () -> t.getAttributeParentArray()[a] + " "
                    + name(t, t.getAttributeNameCodeArray()[a]) + " ["
                    + t.getAttributeValueArray()[a] + "] "
                    + (t.getAttributeTypeArray() == null ? "null" : t.getAttributeTypeArray()[a].getEQName()));
        }
        NamespaceMap[] maps = t.getNamespaceMaps();
        line(p + "namespace maps", () -> {
            StringBuilder sb = new StringBuilder();
            for (int k = 0; k < t.getNumberOfNamespaces(); k++) {
                sb.append(nsMap(maps[k])).append(' ');
            }
            return sb.toString().trim();
        });
        line(p + "text", () -> t.getCharacterBuffer().length() == 0
                ? "" : t.getCharacterBuffer().substring(0, t.getCharacterBuffer().length()).toString());
        line(p + "comments", () -> t.getCommentBuffer() == null ? "null" : t.getCommentBuffer().toString());
    }

    // --- Nodes ----------------------------------------------------------------------------

    // Node labels: the path of child positions from the root, "@name" for attributes, "ns:prefix"
    // for namespaces.
    static String label(NodeInfo n) {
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
            sb.append(label((NodeInfo) c));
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

    static List<NodePredicate> predicates() {
        List<NodePredicate> p = new ArrayList<>();
        p.add(null);
        p.add(AnyGNode.TEST);
        p.add(NodeKindType.ELEMENT);
        p.add(NodeKindType.TEXT);
        p.add(new NamedXNodeType(Type.ELEMENT, new StructuredQName("", NamespaceUri.NULL, "a"), config));
        p.add(new PortableNamedXNodeType(Type.ATTRIBUTE, AnyQNameTest.getInstance()));
        p.add(n -> n instanceof NodeInfo ni && ni.getNodeKind() == Type.ELEMENT && ni.getLocalPart().equals("a"));
        return p;
    }

    // The node's own method for an axis, given the predicate as it is (null included): unlike
    // Navigator.iterateAxis, which replaces null with AnyGNode.
    static SequenceIterator axis(NodeInfo n, int axis, NodePredicate p) {
        return switch (axis) {
            case AxisInfo.ANCESTOR -> n.iterateAncestorAxis(p);
            case AxisInfo.ANCESTOR_OR_SELF -> n.iterateAncestorOrSelfAxis(p);
            case AxisInfo.ATTRIBUTE -> n.iterateAttributeAxis(p);
            case AxisInfo.CHILD -> n.iterateChildAxis(p);
            case AxisInfo.DESCENDANT -> n.iterateDescendantAxis(p);
            case AxisInfo.DESCENDANT_OR_SELF -> n.iterateDescendantOrSelfAxis(p);
            case AxisInfo.FOLLOWING -> n.iterateFollowingAxis(p);
            case AxisInfo.FOLLOWING_OR_SELF -> n.iterateFollowingOrSelfAxis(p);
            case AxisInfo.FOLLOWING_SIBLING -> n.iterateFollowingSiblingAxis(p);
            case AxisInfo.FOLLOWING_SIBLING_OR_SELF -> n.iterateFollowingSiblingOrSelfAxis(p);
            case AxisInfo.NAMESPACE -> n.iterateNamespaceAxis(p);
            case AxisInfo.PARENT -> n.iterateParentAxis(p);
            case AxisInfo.PRECEDING -> n.iteratePrecedingAxis(p);
            case AxisInfo.PRECEDING_OR_SELF -> n.iteratePrecedingOrSelfAxis(p);
            case AxisInfo.PRECEDING_SIBLING -> n.iteratePrecedingSiblingAxis(p);
            case AxisInfo.PRECEDING_SIBLING_OR_SELF -> n.iteratePrecedingSiblingOrSelfAxis(p);
            case AxisInfo.SELF -> n.iterateSelfAxis(p);
            default -> throw new IllegalArgumentException("axis " + axis);
        };
    }

    static final String[] PRED_NAMES = {"null", "any", "element()", "text()", "element(a)", "attribute(*)", "lambda(a)"};

    static String atomized(AtomicSequence seq) {
        StringBuilder sb = new StringBuilder();
        for (AtomicValue v : seq) {
            sb.append(v.getItemType().getPrimitiveItemType()).append('[').append(v.getStringValue()).append("] ");
        }
        return sb.toString().trim();
    }

    static void document(String name, TinyNodeImpl root) {
        TinyTree tree = root.getTree();
        String docNr = "d" + tree.getDocumentNumber();
        arrays(name + " ", tree);
        List<NodeInfo> all = new ArrayList<>();
        collect(root, all);
        List<NodePredicate> preds = predicates();
        line(name + " nodes", () -> {
            StringBuilder sb = new StringBuilder();
            for (NodeInfo n : all) {
                sb.append(label(n)).append(' ');
            }
            return sb.toString().trim();
        });
        for (NodeInfo n : all) {
            String p = name + " " + label(n) + " ";
            line(p + "info", () -> n.getNodeKind() + " [" + n.getDisplayName() + "] [" + n.getLocalPart() + "] ["
                    + n.getPrefix() + "] [" + n.getURI() + "] " + n.hasChildNodes() + " " + n.getClass().getSimpleName()
                    + " " + (n.hasFingerprint() ? n.getFingerprint() == config.getNamePool().getFingerprint(n.getNamespaceUri(), n.getLocalPart()) : "nofp"));
            line(p + "stringValue", n::getStringValue);
            line(p + "atomize", () -> atomized(n.atomize()));
            line(p + "baseURI", () -> n.getBaseURI() + " " + n.getSystemId());
            line(p + "generateId", () -> {
                StringBuilder sb = new StringBuilder();
                n.generateId(sb);
                return sb.toString().replace(docNr, "d#");
            });
            line(p + "flags", () -> n.isId() + " " + n.isIdref() + " " + n.isNilled() + " "
                    + (n.getSchemaType() == null ? "null" : n.getSchemaType().getEQName()) + " " + n.getLineNumber() + " " + n.getColumnNumber());
            line(p + "attributeValue", () -> n.getAttributeValue(NamespaceUri.NULL, "a") + " "
                    + n.getAttributeValue(NamespaceUri.XML, "id") + " "
                    + n.getAttributeValue(NamespaceUri.of("urn:p"), "x"));
            line(p + "namespaces", () -> {
                NamespaceMap m = n.getAllNamespaces();
                NamespaceBinding[] d = n.getDeclaredNamespaces(null);
                StringBuilder sb = new StringBuilder(m == null ? "null" : nsMap(m));
                if (d == null) {
                    sb.append(" null");
                } else {
                    for (NamespaceBinding b : d) {
                        sb.append(' ').append(b.getPrefix()).append('=').append(b.getNamespaceUri());
                    }
                }
                return sb.toString();
            });
            for (int a = 0; a < AxisInfo.PRECEDING_OR_ANCESTOR; a++) {
                int axis = a;
                for (int k = 0; k < preds.size(); k++) {
                    NodePredicate pred = preds.get(k);
                    line(p + AxisInfo.axisName[axis] + "::" + PRED_NAMES[k],
                            () -> labels(axis(n, axis, pred)));
                }
            }
            line(p + "atomized children", () -> {
                SequenceIterator iter = n.iterateChildAxis(null);
                if (!(iter instanceof AtomizedValueIterator av)) {
                    return "-";
                }
                StringBuilder sb = new StringBuilder();
                for (AtomicSequence v; (v = av.nextAtomizedValue()) != null; ) {
                    sb.append('(').append(atomized(v)).append(')');
                }
                return sb.toString();
            });
            line(p + "compareOrder", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    int c = n.compareOrder(m);
                    sb.append(c < 0 ? '<' : c == 0 ? '=' : '>');
                }
                return sb.toString();
            });
            line(p + "equals", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo m : all) {
                    sb.append(n.equals(m) ? '1' : '0');
                }
                return sb.toString();
            });
        }
        for (String id : new String[]{"i1", "i2", " i2 ", "nope"}) {
            line(name + " selectID " + id, () -> {
                NodeInfo e = tree.selectID(id, false);
                return e == null ? "null" : label(e);
            });
        }
        // Copies: the document, and each element child of the document element, into a new tree.
        for (int opts : new int[]{CopyOptions.ALL_NAMESPACES, 0}) {
            String p = name + " copy " + opts + " ";
            line(p + "document", () -> {
                TinyBuilder b = new TinyBuilder(new PipelineConfiguration(config));
                b.open();
                root.copy(b, opts, Loc.NONE);
                b.close();
                arrays(p + "document ", b.getTree());
                return "done";
            });
            NodeInfo top = root.iterateChildAxis(NodeKindType.ELEMENT).next() instanceof NodeInfo e ? e : null;
            SequenceIterator kids = top.iterateChildAxis(NodeKindType.ELEMENT);
            for (Item c; (c = kids.next()) != null; ) {
                NodeInfo kid = (NodeInfo) c;
                String q = p + label(kid) + " ";
                line(q + "element", () -> {
                    TinyBuilder b = new TinyBuilder(new PipelineConfiguration(config));
                    b.open();
                    b.startDocument(0);
                    kid.copy(b, opts, Loc.NONE);
                    b.endDocument();
                    b.close();
                    arrays(q, b.getTree());
                    return "done";
                });
            }
        }
    }

    // --- java.net.URI, as JavaUri -----------------------------------------------------------

    static void uris() {
        String[][] cases = {
                {"http://a/b/c/d;p?q", "g"}, {"http://a/b/c/d;p?q", "./g"}, {"http://a/b/c/d;p?q", "g/"},
                {"http://a/b/c/d;p?q", "/g"}, {"http://a/b/c/d;p?q", "//g"}, {"http://a/b/c/d;p?q", "?y"},
                {"http://a/b/c/d;p?q", "g?y"}, {"http://a/b/c/d;p?q", "#s"}, {"http://a/b/c/d;p?q", "g#s"},
                {"http://a/b/c/d;p?q", ";x"}, {"http://a/b/c/d;p?q", ""}, {"http://a/b/c/d;p?q", "."},
                {"http://a/b/c/d;p?q", "./"}, {"http://a/b/c/d;p?q", ".."}, {"http://a/b/c/d;p?q", "../"},
                {"http://a/b/c/d;p?q", "../g"}, {"http://a/b/c/d;p?q", "../.."}, {"http://a/b/c/d;p?q", "../../g"},
                {"http://a/b/c/d;p?q", "../../../g"}, {"http://a/b/c/d;p?q", "/./g"}, {"http://a/b/c/d;p?q", "/../g"},
                {"http://a/b/c/d;p?q", "g."}, {"http://a/b/c/d;p?q", "..g"}, {"http://a/b/c/d;p?q", "./../g"},
                {"http://a/b/c/d;p?q", "g/./h"}, {"http://a/b/c/d;p?q", "g/../h"}, {"http://a/b/c/d;p?q", "http:g"},
                {"file:///a/b/c", "d"}, {"file:///a/b/c", "../d"}, {"file:/a/b/", "c/./d"},
                {"http://example.com/dir/doc.xml", "sub/"}, {"http://other.com/x/y.xml", "../up/"},
                {"urn:isbn:123", "x"}, {"mailto:a@b", "c"}, {"http://a/b", "a:b"}, {"http://a/b c", "d"},
                {"http://a/%41b/", "c%20d"}, {"http://u@h:80/p", "q"}, {"http://[::1]/a/", "b"},
                {"x/y/", "../z"}, {"a", "b"}, {"", "b"}, {"http://a/b/c/", "g:h"},
        };
        for (String[] c : cases) {
            line("uri [" + c[0] + "] [" + c[1] + "]", () -> {
                URI base = new URI(c[0]);
                URI rel = new URI(c[1]);
                return base.resolve(rel) + " " + base.isAbsolute() + " " + base.isOpaque();
            });
        }
    }
}
