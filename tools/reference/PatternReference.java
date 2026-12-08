// New in the port: not a port of a Saxon file. It compiles the XSLT patterns in
// tests/Saxon.Tests/Pattern/PatternReference.inputs.txt with Saxon-HE's own Java pattern parser
// (net.sf.saxon.pattern.Pattern.make), type-checks and optimizes each as the stylesheet compiler
// does, and prints one "pattern<TAB>result" line each. The result is the pattern's class, its
// text as Saxon rebuilds it (reconstruct()), its default priority, its UType and item type,
// and then the paths of the nodes of the current document that match, each matched with itself
// as the context item, as apply-templates does, in document order (the
// document node, then each element followed by its namespace nodes and attributes, then its
// children); or "!" with the error code and message.
// A line "doc<TAB>xml" sets the current document for the patterns that follow.
// tests/Saxon.Tests/Pattern/PatternReferenceTests.cs does the same on the C# port and checks it
// answers the same. CI's Java job runs this and fails if the committed
// PatternReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/PatternReference.java \
//       tests/Saxon.Tests/Pattern/PatternReference.inputs.txt > tests/Saxon.Tests/Pattern/PatternReference.expected.txt
//
// Keep it in step with PatternReferenceTests.cs: same static context, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.Controller;
import net.sf.saxon.expr.XPathContextMajor;
import net.sf.saxon.expr.instruct.SlotManager;
import net.sf.saxon.expr.parser.ContextItemStaticInfo;
import net.sf.saxon.expr.parser.ExpressionVisitor;
import net.sf.saxon.expr.parser.Optionality;
import net.sf.saxon.om.*;
import net.sf.saxon.pattern.Pattern;
import net.sf.saxon.pattern.PatternThatSetsCurrent;
import net.sf.saxon.pattern.nodetest.AnyGNode;
import net.sf.saxon.sxpath.IndependentContext;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.iter.ManualIterator;
import net.sf.saxon.tree.util.Navigator;
import net.sf.saxon.type.AnyItemType;

import javax.xml.transform.stream.StreamSource;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.PrintStream;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

public class PatternReference {

    static final Configuration config = new Configuration();

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    static String err(XPathException e) {
        return "!" + (e.getErrorCodeQName() == null ? "" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage();
    }

    // Saxon lists the parts of a UType, and of a node test that matches several kinds of node,
    // in the order of a HashSet, which can change from run to run: sort them.
    static final java.util.regex.Pattern GROUP =
            java.util.regex.Pattern.compile("\\(((?:[a-z-]+\\(\\)\\|)+[a-z-]+\\(\\))\\)|u=(.*?)(?= t=)");

    static String norm(String s) {
        java.util.regex.Matcher m = GROUP.matcher(s);
        StringBuilder sb = new StringBuilder();
        while (m.find()) {
            boolean paren = m.group(1) != null;
            String[] parts = (paren ? m.group(1) : m.group(2)).split("\\|");
            java.util.Arrays.sort(parts);
            String joined = String.join("|", parts);
            m.appendReplacement(sb, java.util.regex.Matcher.quoteReplacement(paren ? "(" + joined + ")" : "u=" + joined));
        }
        m.appendTail(sb);
        return sb.toString();
    }

    // Every node of the document, in the order the C# lists them too.
    static void allNodes(NodeInfo node, List<NodeInfo> list) {
        list.add(node);
        if (node.getNodeKind() == net.sf.saxon.type.Type.ELEMENT) {
            SequenceIterator ns = node.iterateNamespaceAxis(AnyGNode.TEST);
            for (Item n; (n = ns.next()) != null; ) {
                list.add((NodeInfo) n);
            }
            SequenceIterator atts = node.iterateAttributeAxis(AnyGNode.TEST);
            for (Item a; (a = atts.next()) != null; ) {
                list.add((NodeInfo) a);
            }
        }
        SequenceIterator kids = node.iterateChildAxis(AnyGNode.TEST);
        for (Item k; (k = kids.next()) != null; ) {
            allNodes((NodeInfo) k, list);
        }
    }

    public static void main(String[] args) throws Exception {
        List<String> lines = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        StringBuilder out = new StringBuilder();
        List<NodeInfo> nodes = new ArrayList<>();
        for (String line : lines) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            if (line.startsWith("doc\t")) {
                NodeInfo doc = config.buildDocumentTree(new StreamSource(new StringReader(line.substring(4)))).getRootNode();
                nodes = new ArrayList<>();
                allNodes(doc, nodes);
                out.append(esc(line)).append('\n');
                continue;
            }
            String result;
            try {
                IndependentContext env = new IndependentContext(config);
                env.declareNamespace("p", NamespaceUri.of("urn:p"));
                env.declareNamespace("q", NamespaceUri.of("urn:q"));
                Pattern pat = Pattern.make(line, env, null);
                ExpressionVisitor visitor = ExpressionVisitor.make(env);
                ContextItemStaticInfo cisi = config.makeContextItemStaticInfo(AnyItemType.getInstance(), Optionality.OPTIONAL);
                pat = pat.typeCheck(visitor, cisi);
                pat = pat.optimize(visitor, cisi);
                SlotManager slots = new SlotManager();
                int n = pat.allocateSlots(slots, 0);
                StringBuilder sb = new StringBuilder();
                sb.append(pat instanceof PatternThatSetsCurrent ? "PatternThatSetsCurrent" : pat.getClass().getSimpleName())
                        .append(" {").append(pat.reconstruct()).append("}")
                        .append(" p=").append(pat.getDefaultPriority())
                        .append(" u=").append(pat.getUType())
                        .append(" t=").append(pat.getItemType())
                        .append(" [");
                Controller controller = new Controller(config);
                XPathContextMajor context = controller.newXPathContext();
                context.openStackFrame(Math.max(n, 1));
                boolean first = true;
                for (NodeInfo node : nodes) {
                    String m;
                    try {
                        // As in apply-templates, the item being matched is the context item.
                        context.setCurrentIterator(new ManualIterator(node));
                        m = pat.matchesItem(node, context) ? Navigator.getPath(node) : null;
                    } catch (XPathException e) {
                        m = err(e);
                    } catch (UncheckedXPathException e) {
                        m = err(e.getXPathException());
                    }
                    if (m != null) {
                        sb.append(first ? "" : " ").append(m);
                        first = false;
                    }
                }
                sb.append("]");
                result = sb.toString();
            } catch (XPathException e) {
                result = err(e);
            } catch (UncheckedXPathException e) {
                result = err(e.getXPathException());
            } catch (Exception e) {
                result = "!other";
            }
            out.append(esc(line)).append('\t').append(esc(norm(result))).append('\n');
        }
        PrintStream ps = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        ps.print(out);
        ps.flush();
    }
}
