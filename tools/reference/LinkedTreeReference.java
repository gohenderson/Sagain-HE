// New in the port: not a port of a Saxon file. It parses the documents in
// tests/Saxon.Tests/Tree/LinkedTreeReference.inputs.txt into Saxon-HE's own Java linked tree
// (net.sf.saxon.tree.linked, built by LinkedTreeBuilder from the SAX parser's events) and prints
// what its nodes answer, one "operation<TAB>result" line each: kinds, names, string values, typed
// values, base URIs, IDs, sibling positions, every axis through the linked tree's own iterators,
// document order, and copies into new linked trees (with and without a document node). Then it
// builds trees from events with locations (line numbers, system IDs, xml:id, nilled elements,
// elements at the top of an entity, the builder monitor's document and elements: not its text,
// comments and processing instructions, bug 78), and changes trees in place (insert,
// delete, replace, rename, attributes, namespaces, string values), printing each tree after.
// tests/Saxon.Tests/Tree/LinkedTreeReferenceTests.cs does the same with the port, from
// System.Xml.XmlReader, and checks it answers the same. CI's Java job runs this and fails if the
// committed LinkedTreeReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/LinkedTreeReference.java \
//       tests/Saxon.Tests/Tree/LinkedTreeReference.inputs.txt > tests/Saxon.Tests/Tree/LinkedTreeReference.expected.txt
//
// Keep it in step with LinkedTreeReferenceTests.cs: same operations, same order, same formatting.
// The changes avoid the Java bugs the port doesn't keep (SAXON-BUGS.md, 74 to 77), which
// LinkedTreeTests checks instead. Generated IDs have the document number, and the hash code of a
// node added after the tree was built, replaced by '#'.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.event.BuilderMonitor;
import net.sf.saxon.event.PipelineConfiguration;
import net.sf.saxon.event.ReceiverOption;
import net.sf.saxon.expr.parser.Loc;
import net.sf.saxon.lib.ParseOptions;
import net.sf.saxon.om.*;
import net.sf.saxon.pattern.PortableNamedXNodeType;
import net.sf.saxon.pattern.nodetest.AnyGNode;
import net.sf.saxon.pattern.nodetest.NodePredicate;
import net.sf.saxon.pattern.qname.AnyQNameTest;
import net.sf.saxon.str.StringView;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.linked.*;
import net.sf.saxon.tree.util.Orphan;
import net.sf.saxon.type.AnyType;
import net.sf.saxon.type.BuiltInAtomicType;
import net.sf.saxon.type.Type;
import net.sf.saxon.type.Untyped;
import net.sf.saxon.type.gnode.NamedXNodeType;
import net.sf.saxon.type.gnode.NodeKindType;
import net.sf.saxon.value.AtomicValue;

import javax.xml.transform.stream.StreamSource;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

public class LinkedTreeReference {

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
        } catch (IllegalStateException e) {
            r = "!state";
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
            String name = "doc " + (i + 1);
            String systemId = "http://example.com/dir/doc" + (i + 1) + ".xml";
            line(name + " parse", () -> {
                TreeInfo info = parse(xml, systemId);
                document(name, (DocumentImpl) info.getRootNode());
                return "done";
            });
        }
        events();
        changes();
        StringBuilder sb = new StringBuilder();
        for (String s : out) {
            sb.append(s).append('\n');
        }
        // UTF-8 whatever the platform's default, as the documents have characters beyond ASCII.
        java.io.PrintStream utf8 = new java.io.PrintStream(new java.io.FileOutputStream(java.io.FileDescriptor.out), false, StandardCharsets.UTF_8);
        utf8.print(sb);
        utf8.flush();
    }

    static TreeInfo parse(String xml, String systemId) throws XPathException {
        return config.buildDocumentTree(new StreamSource(new StringReader(xml), systemId),
                new ParseOptions().withModel(TreeModel.LINKED_TREE));
    }

    // --- Labels and dumps -------------------------------------------------------------------

    static String nsMap(NamespaceMap m) {
        StringBuilder sb = new StringBuilder("{");
        for (NamespaceBinding b : m) {
            sb.append(b.getPrefix()).append('=').append(b.getNamespaceUri()).append(';');
        }
        return sb.append('}').toString();
    }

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

    // The tree under a node, with each child's sibling position after it.
    static String dump(NodeInfo n) {
        StringBuilder sb = new StringBuilder();
        dump(n, sb);
        return sb.toString();
    }

    static void dump(NodeInfo n, StringBuilder sb) {
        switch (n.getNodeKind()) {
            case Type.DOCUMENT:
                sb.append("#doc[");
                children(n, sb);
                sb.append(']');
                break;
            case Type.ELEMENT:
                sb.append('<').append(n.getDisplayName()).append(' ').append(nsMap(n.getAllNamespaces()));
                SequenceIterator atts = n.iterateAttributeAxis(null);
                for (Item a; (a = atts.next()) != null; ) {
                    NodeInfo att = (NodeInfo) a;
                    sb.append(' ').append(att.getDisplayName()).append("=\"").append(att.getStringValue()).append('"')
                            .append(att.isId() ? "!id" : "").append('@').append(((NodeImpl) att).getSiblingPosition());
                }
                sb.append('>');
                children(n, sb);
                sb.append("</>");
                break;
            case Type.TEXT:
                sb.append('\'').append(n.getStringValue()).append('\'');
                break;
            case Type.COMMENT:
                sb.append("<!--").append(n.getStringValue()).append("-->");
                break;
            case Type.PROCESSING_INSTRUCTION:
                sb.append("<?").append(n.getDisplayName()).append(' ').append(n.getStringValue()).append("?>");
                break;
            default:
                sb.append("?").append(n.getNodeKind());
        }
    }

    static void children(NodeInfo n, StringBuilder sb) {
        SequenceIterator kids = n.iterateChildAxis(null);
        for (Item c; (c = kids.next()) != null; ) {
            dump((NodeInfo) c, sb);
            sb.append('@').append(((NodeImpl) c).getSiblingPosition());
        }
    }

    static String id(NodeInfo n) {
        StringBuilder sb = new StringBuilder();
        n.generateId(sb);
        return sb.toString().replaceFirst("^d[0-9]+", "d#").replaceAll("h-?[0-9]+", "h#");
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

    static List<NodeInfo> all(NodeInfo root) {
        List<NodeInfo> all = new ArrayList<>();
        collect(root, all);
        return all;
    }

    static String order(List<NodeInfo> all) {
        StringBuilder sb = new StringBuilder();
        for (NodeInfo n : all) {
            sb.append(' ');
            for (NodeInfo m : all) {
                int c = n.compareOrder(m);
                sb.append(c < 0 ? '<' : c == 0 ? '=' : '>');
            }
        }
        return sb.toString().trim();
    }

    static String ids(List<NodeInfo> all) {
        StringBuilder sb = new StringBuilder();
        for (NodeInfo n : all) {
            sb.append(id(n)).append(' ');
        }
        return sb.toString().trim();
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

    // The node's own method for an axis, given the predicate as it is (null included).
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

    // --- Parsed documents -------------------------------------------------------------------

    // Comments and processing instructions keep the parser's location, which isn't the same
    // with SAX as with an XmlReader (ARCHITECTURE.md); the events below check them instead.
    static String location(NodeInfo n) {
        return n.getNodeKind() == Type.COMMENT || n.getNodeKind() == Type.PROCESSING_INSTRUCTION
                ? n.getLineNumber() + " -" : n.getLineNumber() + " " + n.getColumnNumber();
    }

    static void document(String name, DocumentImpl root) {
        List<NodeInfo> all = all(root);
        List<NodePredicate> preds = predicates();
        line(name + " dump", () -> dump(root));
        line(name + " nodes", () -> {
            StringBuilder sb = new StringBuilder();
            for (NodeInfo n : all) {
                sb.append(label(n)).append(' ');
            }
            return sb.toString().trim();
        });
        line(name + " tree", () -> root.isTyped() + " " + root.isMutable() + " " + root.getDurability() + " "
                + root.isImaginary() + " " + (root.getDocumentElement() == null ? "null" : label(root.getDocumentElement())));
        for (NodeInfo n : all) {
            String p = name + " " + label(n) + " ";
            line(p + "info", () -> n.getNodeKind() + " [" + n.getDisplayName() + "] [" + n.getLocalPart() + "] ["
                    + n.getPrefix() + "] [" + n.getURI() + "] " + n.hasChildNodes() + " " + n.getClass().getSimpleName()
                    + " " + (n.hasFingerprint() ? n.getFingerprint() == config.getNamePool().getFingerprint(n.getNamespaceUri(), n.getLocalPart()) : "nofp"));
            line(p + "stringValue", n::getStringValue);
            line(p + "atomize", () -> atomized(n.atomize()));
            line(p + "baseURI", () -> n.getBaseURI() + " " + n.getSystemId());
            line(p + "generateId", () -> id(n));
            line(p + "flags", () -> n.isId() + " " + n.isIdref() + " " + n.isNilled() + " "
                    + (n.getSchemaType() == null ? "null" : n.getSchemaType().getEQName()) + " " + location(n));
            line(p + "position", () -> n instanceof NodeImpl ni
                    ? ni.getSiblingPosition() + " " + label(n.getRoot()) + " " + ni.isDeleted() + " "
                    + (ni.getPhysicalRoot() == root)
                    : "-");
            line(p + "steps", () -> {
                if (!(n instanceof NodeImpl ni)) {
                    return "-";
                }
                NodeImpl f = ni.getFirstChild();
                NodeInfo l = ni.getLastChild();
                NodeImpl s = ni.getNextSibling();
                NodeImpl ps = ni.getPreviousSibling();
                NodeImpl pd = ni.getPreviousInDocument();
                NodeImpl nd = ni.getNextInDocument(null);
                NodeImpl se = ni.getSuccessorElement(null, null, null);
                NodeImpl sa = ni.getSuccessorElement(null, NamespaceUri.NULL, "a");
                return (f == null ? "null" : label(f)) + " " + (l == null ? "null" : label(l)) + " "
                        + (s == null ? "null" : label(s)) + " " + (ps == null ? "null" : label(ps)) + " "
                        + (pd == null ? "null" : label(pd)) + " " + (nd == null ? "null" : label(nd)) + " "
                        + (se == null ? "null" : label(se)) + " " + (sa == null ? "null" : label(sa));
            });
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
                if (n instanceof ElementImpl e) {
                    sb.append(" [").append(e.getURIForPrefix("", true)).append("] [").append(e.getURIForPrefix("", false))
                            .append("] ").append(e.getURIForPrefix("p", false)).append(' ')
                            .append(e.isInScopeNamespace(NamespaceUri.of("urn:p")));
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
            line(p + "children", () -> {
                StringBuilder sb = new StringBuilder();
                for (NodeInfo c : n.children()) {
                    sb.append(label(c)).append(' ');
                }
                sb.append('|');
                for (NodeInfo c : n.children(NodeKindType.ELEMENT)) {
                    sb.append(' ').append(label(c));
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
                NodeInfo e = root.selectID(id, false);
                NodeInfo f = root.selectID(id, true);
                return (e == null ? "null" : label(e)) + " " + (f == null ? "null" : label(f));
            });
        }
        // Copies: the document, and each element child of the document element, into a new tree.
        for (int opts : new int[]{CopyOptions.ALL_NAMESPACES, 0}) {
            String p = name + " copy " + opts + " ";
            line(p + "document", () -> {
                LinkedTreeBuilder b = new LinkedTreeBuilder(new PipelineConfiguration(config));
                b.setSystemId("urn:copy");
                b.open();
                root.copy(b, opts, Loc.NONE);
                b.close();
                NodeInfo r = b.getCurrentRoot();
                return dump(r) + " " + r.getBaseURI() + " " + ids(all(r));
            });
            NodeInfo top = root.getDocumentElement();
            if (top == null) {
                continue;
            }
            SequenceIterator kids = top.iterateChildAxis(NodeKindType.ELEMENT);
            for (Item c; (c = kids.next()) != null; ) {
                NodeInfo kid = (NodeInfo) c;
                String q = p + label(kid) + " ";
                line(q + "element", () -> {
                    LinkedTreeBuilder b = new LinkedTreeBuilder(new PipelineConfiguration(config));
                    b.open();
                    kid.copy(b, opts, Loc.NONE);
                    b.close();
                    NodeInfo r = b.getCurrentRoot();
                    NodeImpl ri = (NodeImpl) r;
                    DocumentImpl phys = ri.getPhysicalRoot();
                    return dump(r) + " " + label(r) + " " + (r.getParent() == null) + " " + (r.getRoot() == r) + " "
                            + phys.isImaginary() + " " + (phys.getDocumentElement() == r) + " " + ids(all(r)) + " "
                            + order(all(r));
                });
            }
        }
    }

    // --- Trees from events --------------------------------------------------------------------

    static AttributeMap atts(AttributeInfo... list) {
        AttributeMap m = EmptyAttributeMap.getInstance();
        for (AttributeInfo a : list) {
            m = m.put(a);
        }
        return m;
    }

    static AttributeInfo att(String local, String value, int props) {
        return new AttributeInfo(new NoNamespaceName(local), BuiltInAtomicType.UNTYPED_ATOMIC, value, Loc.NONE, props);
    }

    static FingerprintedQName el(String local) {
        return new FingerprintedQName("", NamespaceUri.NULL, local);
    }

    static void events() {
        for (boolean numbering : new boolean[]{true, false}) {
            for (boolean withDocument : new boolean[]{true, false}) {
                String p = "events " + numbering + " " + withDocument + " ";
                line(p + "build", () -> {
                    LinkedTreeBuilder b = new LinkedTreeBuilder(new PipelineConfiguration(config));
                    b.setLineNumbering(numbering);
                    b.setSystemId("urn:s");
                    b.setBaseURI("urn:base");
                    BuilderMonitor m = b.getBuilderMonitor();
                    List<NodeInfo> marked = new ArrayList<>();
                    m.open();
                    if (withDocument) {
                        m.markNextNode(Type.DOCUMENT);
                        m.startDocument(0);
                        marked.add(m.getMarkedNode());
                        m.comment(StringView.of("top"), new Loc("urn:c", 1, 3), 0);
                    }
                    m.markNextNode(Type.ELEMENT);
                    m.startElement(el("r"), Untyped.getInstance(), atts(att("a", "1", 0)), NamespaceMap.emptyMap(),
                            new Loc(null, 2, 5), 0);
                    marked.add(m.getMarkedNode());
                    m.characters(StringView.of("x"), new Loc("urn:s", 3, 1), 0);
                    m.characters(StringView.of("y"), new Loc("urn:s", 3, 2), 0);
                    m.comment(StringView.of("c"), new Loc("urn:c", 4, 2), 0);
                    m.processingInstruction("pi", StringView.of("d"), new Loc("urn:p", 5, 9), 0);
                    m.startElement(el("a"), Untyped.getInstance(),
                            atts(new AttributeInfo(new FingerprintedQName("xml", NamespaceUri.XML, "id"),
                                    BuiltInAtomicType.UNTYPED_ATOMIC, "  sp\t", Loc.NONE, 0)),
                            NamespaceMap.emptyMap(), new Loc("urn:other", 6, 7),
                            ReceiverOption.TOP_IN_ENTITY | ReceiverOption.NILLED_ELEMENT);
                    m.characters(StringView.of("t"), new Loc("urn:other", 8, 70000), 0);
                    m.endElement();
                    m.characters(StringView.of(""), new Loc("urn:s", 9, 1), 0);
                    m.startElement(el("b"), Untyped.getInstance(), atts(), NamespaceMap.emptyMap(), Loc.NONE, 0);
                    m.characters(StringView.of("u"), new Loc("urn:s", 70000, 1), 0);
                    m.endElement();
                    m.endElement();
                    if (withDocument) {
                        m.endDocument();
                    }
                    m.close();
                    NodeInfo r = b.getCurrentRoot();
                    List<NodeInfo> all = all(r);
                    StringBuilder sb = new StringBuilder(dump(r));
                    sb.append(" | ").append(label(r)).append(' ').append(r.getNodeKind());
                    for (NodeInfo n : marked) {
                        sb.append(" mark:").append(n == null ? "null" : label(n));
                    }
                    for (NodeInfo n : all) {
                        sb.append(" | ").append(label(n)).append(' ').append(n.getLineNumber()).append(' ').append(n.getColumnNumber())
                                .append(' ').append(n.getSystemId()).append(' ').append(n.getBaseURI()).append(' ')
                                .append(n.isNilled()).append(' ').append(id(n));
                    }
                    DocumentImpl doc = ((NodeImpl) r).getPhysicalRoot();
                    sb.append(" | ").append(doc.isImaginary()).append(' ').append(label(doc.selectID("sp", false)));
                    return sb.toString();
                });
            }
        }
    }

    // --- Changes in place -----------------------------------------------------------------------

    static final String CHANGE_DOC = "<r xmlns:p='urn:p'><a x='1' xml:id='ia'>one<b/>two</a><c p:y='2'/><?pi data?><!--note--><d>t</d></r>";

    static DocumentImpl fresh() throws XPathException {
        return (DocumentImpl) parse(CHANGE_DOC, "http://example.com/change.xml");
    }

    static NodeImpl at(DocumentImpl doc, int... path) {
        NodeImpl n = doc;
        for (int k : path) {
            n = (NodeImpl) ((ParentNodeImpl) n).iterateChildAxis(null).next();
            for (int i = 1; i < k; i++) {
                n = n.getNextSibling();
            }
        }
        return n;
    }

    static NodeImpl attr(NodeImpl e, String local) {
        SequenceIterator it = e.iterateAttributeAxis(null);
        for (Item a; (a = it.next()) != null; ) {
            if (((NodeInfo) a).getLocalPart().equals(local)) {
                return (NodeImpl) a;
            }
        }
        return null;
    }

    static Orphan orphanAttribute() {
        Orphan o = new Orphan(config);
        o.setNodeKind(Type.ATTRIBUTE);
        o.setNodeName(new NoNamespaceName("z"));
        o.setStringValue(StringView.of("9"));
        return o;
    }

    static NodeInfo[] foreign() throws XPathException {
        // text, a comment and a processing instruction of another tree model: copied in. (Not
        // elements: the Java gives a copied element sequence numbers from its own tree, bug 76.)
        TreeInfo t = config.buildDocumentTree(new StreamSource(new StringReader("<f>k<!--l--><?m n?></f>"), "urn:f"));
        List<NodeInfo> list = new ArrayList<>();
        SequenceIterator it = ((NodeInfo) t.getRootNode().iterateChildAxis(null).next()).iterateChildAxis(null);
        for (Item c; (c = it.next()) != null; ) {
            list.add((NodeInfo) c);
        }
        return list.toArray(new NodeInfo[0]);
    }

    static NodeInfo built() throws XPathException {
        // an element made with the tree's own builder, as XQuery Update makes them
        var b = fresh().newBuilder();
        b.open();
        b.startElement(el("g"), Untyped.getInstance(), atts(att("h", "i", 0)), NamespaceMap.emptyMap(), Loc.NONE, 0);
        b.characters(StringView.of("j"), Loc.NONE, 0);
        b.endElement();
        b.close();
        return b.getCurrentRoot();
    }

    interface Change {
        void apply(DocumentImpl doc) throws Exception;
    }

    static void change(String name, Change c) {
        line("change " + name, () -> {
            DocumentImpl doc = fresh();
            c.apply(doc);
            List<NodeInfo> all = all(doc);
            NodeInfo ia = doc.selectID("ia", false);
            NodeInfo in = doc.selectID("in", false);
            return dump(doc) + " | " + ids(all) + " | " + order(all) + " | " + (ia == null ? "null" : label(ia)) + " "
                    + (in == null ? "null" : label(in)) + " " + doc.getStringValue();
        });
    }

    static void changes() {
        change("none", doc -> { });
        change("insert children at start", doc -> at(doc, 1, 1).insertChildren(
                new NodeInfo[]{new TextImpl(StringView.of("zero")), new TextImpl(StringView.of("half"))}, true, true));
        change("insert children at end", doc -> at(doc, 1, 1).insertChildren(
                new NodeInfo[]{new TextImpl(StringView.of("three"))}, false, true));
        change("insert foreign children", doc -> at(doc, 1, 2).insertChildren(foreign(), false, true));
        change("insert foreign children at start of a text-only element", doc -> at(doc, 1, 5).insertChildren(foreign(), true, true));
        change("insert text before a text-only element's text", doc -> at(doc, 1, 5).insertChildren(
                new NodeInfo[]{new TextImpl(StringView.of("s"))}, true, true));
        change("insert text after a text-only element's text", doc -> at(doc, 1, 5).insertChildren(
                new NodeInfo[]{new TextImpl(StringView.of("s"))}, false, true));
        change("insert element into an empty element", doc -> at(doc, 1, 2).insertChildren(
                new NodeInfo[]{built()}, true, false));
        change("insert siblings before", doc -> at(doc, 1, 1, 2).insertSiblings(
                new NodeInfo[]{new CommentImpl(StringView.of("x")), new TextImpl(StringView.of("y"))}, true, true));
        change("insert siblings after", doc -> at(doc, 1, 1, 2).insertSiblings(
                new NodeInfo[]{new TextImpl(StringView.of("y"))}, false, true));
        change("insert an element with an ID", doc -> {
            doc.selectID("ia", false); // (the Java's index has only the new ID if it isn't built first, bug 77)
            at(doc, 1, 2).insertChildren(new NodeInfo[]{built()}, false, true);
            ((NodeImpl) at(doc, 1, 2, 1)).addAttribute(new NoNamespaceName("w"), BuiltInAtomicType.UNTYPED_ATOMIC, " in ", ReceiverOption.IS_ID, true);
        });
        change("delete text between", doc -> at(doc, 1, 1, 2).delete());
        change("delete first text", doc -> at(doc, 1, 1, 1).delete());
        change("delete an element with an ID", doc -> {
            doc.selectID("ia", false);
            at(doc, 1, 1).delete();
        });
        change("delete a deleted node", doc -> {
            NodeImpl n = at(doc, 1, 4);
            n.delete();
            n.delete();
            if (!n.isDeleted() || n.getParent() != null) {
                throw new IllegalStateException();
            }
        });
        change("delete attribute", doc -> attr(at(doc, 1, 1), "x").delete());
        change("delete ID attribute", doc -> {
            doc.selectID("ia", false);
            attr(at(doc, 1, 1), "id").delete();
        });
        change("delete text-only element's text", doc -> at(doc, 1, 5, 1).delete());
        change("replace element by two", doc -> at(doc, 1, 2).replace(
                new NodeInfo[]{new TextImpl(StringView.of("p")), new CommentImpl(StringView.of("q"))}, true));
        change("replace element by nothing", doc -> at(doc, 1, 2).replace(new NodeInfo[0], true));
        change("replace only child by two", doc -> at(doc, 1, 5, 1).replace(
                new NodeInfo[]{new TextImpl(StringView.of("p")), new TextImpl(StringView.of("q"))}, true));
        change("replace only child by nothing", doc -> at(doc, 1, 5, 1).replace(new NodeInfo[0], true));
        change("replace a deleted node", doc -> {
            NodeImpl n = at(doc, 1, 2);
            n.delete();
            n.replace(new NodeInfo[0], true);
        });
        change("replace attribute", doc -> attr(at(doc, 1, 1), "x").replace(
                new NodeInfo[]{orphanAttribute()}, true));
        change("replace attribute by an element", doc -> attr(at(doc, 1, 1), "x").replace(new NodeInfo[]{built()}, true));
        change("rename element", doc -> at(doc, 1, 1).rename(new FingerprintedQName("q", NamespaceUri.of("urn:q"), "a2"), true));
        change("rename element to bound prefix", doc -> at(doc, 1, 1).rename(new FingerprintedQName("p", NamespaceUri.of("urn:p"), "a3"), true));
        change("rename element to clashing prefix", doc -> at(doc, 1, 1).rename(new FingerprintedQName("p", NamespaceUri.of("urn:other"), "a4"), true));
        change("rename attribute", doc -> attr(at(doc, 1, 1), "x").rename(new FingerprintedQName("q", NamespaceUri.of("urn:q"), "x2"), true));
        change("rename attribute to clashing prefix", doc -> attr(at(doc, 1, 1), "x").rename(new FingerprintedQName("p", NamespaceUri.of("urn:other"), "x3"), true));
        change("rename processing instruction", doc -> at(doc, 1, 3).rename(new NoNamespaceName("pj"), true));
        change("rename text", doc -> at(doc, 1, 1, 1).rename(new NoNamespaceName("pj"), true));
        change("add attribute", doc -> at(doc, 1, 2).addAttribute(new FingerprintedQName("s", NamespaceUri.of("urn:s"), "v"),
                BuiltInAtomicType.UNTYPED_ATOMIC, "val", 0, true));
        change("add attribute with clashing prefix", doc -> at(doc, 1, 2).addAttribute(new FingerprintedQName("p", NamespaceUri.of("urn:z"), "v"),
                BuiltInAtomicType.UNTYPED_ATOMIC, "val", 0, true));
        change("add ID attribute", doc -> {
            doc.selectID("ia", false);
            at(doc, 1, 5).addAttribute(new NoNamespaceName("k"), BuiltInAtomicType.UNTYPED_ATOMIC, " in ", ReceiverOption.IS_ID, true);
        });
        change("remove attribute", doc -> {
            NodeImpl e = at(doc, 1, 1);
            NodeImpl x = attr(e, "x");
            e.removeAttribute(x);
            if (!x.isDeleted()) {
                throw new IllegalStateException();
            }
        });
        change("remove attribute that isn't one", doc -> at(doc, 1, 1).removeAttribute(at(doc, 1, 2)));
        change("remove then add attribute", doc -> {
            NodeImpl e = at(doc, 1, 1);
            e.removeAttribute(attr(e, "x"));
            e.addAttribute(new NoNamespaceName("x"), BuiltInAtomicType.UNTYPED_ATOMIC, "new", 0, true);
        });
        change("set attributes", doc -> at(doc, 1, 2).setAttributes(atts(att("n", "m", 0))));
        change("set attributes of a text node", doc -> at(doc, 1, 1, 1).setAttributes(atts()));
        change("replace element value", doc -> at(doc, 1, 1).replaceStringValue(StringView.of("all")));
        change("replace element value by nothing", doc -> at(doc, 1, 1).replaceStringValue(StringView.of("")));
        change("replace text value", doc -> at(doc, 1, 1, 3).replaceStringValue(StringView.of("deux")));
        change("replace text value by nothing", doc -> at(doc, 1, 1, 3).replaceStringValue(StringView.of("")));
        change("replace attribute value", doc -> attr(at(doc, 1, 1), "x").replaceStringValue(StringView.of("7")));
        change("replace comment and processing instruction values", doc -> {
            at(doc, 1, 3).replaceStringValue(StringView.of("data2"));
            at(doc, 1, 4).replaceStringValue(StringView.of("note2"));
        });
        change("replace document value", doc -> doc.replaceStringValue(StringView.of("x")));
        change("add namespace inherited", doc -> at(doc, 1, 1).addNamespace(new NamespaceBinding("n", NamespaceUri.of("urn:n")), true));
        change("add namespace not inherited", doc -> at(doc, 1, 1).addNamespace(new NamespaceBinding("n", NamespaceUri.of("urn:n")), false));
        change("add namespace already there", doc -> at(doc, 1, 1).addNamespace(new NamespaceBinding("p", NamespaceUri.of("urn:p")), true));
        change("add clashing namespace", doc -> at(doc, 1, 1).addNamespace(new NamespaceBinding("p", NamespaceUri.of("urn:z")), true));
        change("add namespace undeclaration", doc -> at(doc, 1, 1).addNamespace(new NamespaceBinding("p", NamespaceUri.NULL), true));
        change("add namespace by prefix", doc -> {
            ((MutableNodeInfo) at(doc, 1, 1)).addNamespace("n", NamespaceUri.of("urn:n"));
            ((MutableNodeInfo) at(doc, 1, 1)).addNamespace("n", NamespaceUri.of("urn:n"));
        });
        change("add clashing namespace by prefix", doc -> ((MutableNodeInfo) at(doc, 1, 1)).addNamespace("p", NamespaceUri.of("urn:z")));
        change("remove namespace", doc -> ((MutableNodeInfo) at(doc, 1, 1)).removeNamespace("p"));
        change("remove namespace used by an attribute", doc -> ((MutableNodeInfo) at(doc, 1, 2)).removeNamespace("p"));
        change("remove namespace of a text node", doc -> ((MutableNodeInfo) at(doc, 1, 1, 1)).removeNamespace("p"));
        change("type annotations", doc -> {
            NodeImpl e = at(doc, 1, 1);
            e.setTypeAnnotation(AnyType.getInstance());
            attr(e, "x").setTypeAnnotation(BuiltInAtomicType.STRING);
            attr(e, "x").removeTypeAnnotation();
            if (e.getSchemaType() != AnyType.getInstance() || ((NodeInfo) attr(e, "x")).getSchemaType() != BuiltInAtomicType.UNTYPED_ATOMIC) {
                throw new IllegalStateException();
            }
            e.removeTypeAnnotation();
        });
        change("complex type on an attribute", doc -> attr(at(doc, 1, 1), "x").setTypeAnnotation(AnyType.getInstance()));
        change("new builder", doc -> {
            var b = doc.newBuilder();
            b.open();
            b.startElement(el("nb"), Untyped.getInstance(), atts(), NamespaceMap.emptyMap(), Loc.NONE, 0);
            b.characters(StringView.of("v"), Loc.NONE, 0);
            b.endElement();
            b.close();
            at(doc, 1).insertChildren(new NodeInfo[]{b.getCurrentRoot()}, true, true);
        });
        change("insert siblings of the document", doc -> doc.insertSiblings(new NodeInfo[]{new TextImpl(StringView.of("x"))}, true, true));
        change("replace the document element", doc -> at(doc, 1).replace(new NodeInfo[]{built()}, true));
        change("reset indexes", doc -> {
            doc.selectID("ia", false);
            doc.resetIndexes();
        });
    }
}
