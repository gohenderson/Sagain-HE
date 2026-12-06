// New in the port: not a port of a Saxon file. It compiles and runs the XPath expressions in
// tests/Saxon.Tests/Sxpath/XPathReference.inputs.txt with Saxon-HE's own Java XPath API
// (net.sf.saxon.sxpath), and prints what each one gives, one "expression<TAB>result<TAB>result"
// line each: the result through the elaborated evaluator (XPathExpression.iterate), then the
// result through Expression.iterate (XPathExpression.evaluate), or "=" if that's the same.
// A line "doc<TAB>xml" in the inputs sets the context item to that document's root for the
// expressions that follow; "nodoc" clears it. A line "plan<TAB>expression" prints
// "plan<TAB>expression<TAB>compiled expression" instead: the expression tree after type
// checking and optimization, as its toString() shows it, so that the optimizer's rewrites are
// checked too.
// tests/Saxon.Tests/Sxpath/XPathReferenceTests.cs runs the same expressions on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// XPathReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/XPathReference.java \
//       tests/Saxon.Tests/Sxpath/XPathReference.inputs.txt > tests/Saxon.Tests/Sxpath/XPathReference.expected.txt
//
// Keep it in step with XPathReferenceTests.cs: same variables, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.om.*;
import net.sf.saxon.sxpath.*;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.util.Navigator;
import net.sf.saxon.type.BuiltInAtomicType;
import net.sf.saxon.type.gnode.AnyXNodeType;
import net.sf.saxon.value.*;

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

public class XPathReference {

    static final Configuration config = new Configuration();

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    static String err(XPathException e) {
        return "!" + (e.getErrorCodeQName() == null ? "" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage();
    }

    static String item(Item it) {
        if (it instanceof AtomicValue av) {
            return av.getItemType().getDisplayName() + "(" + av.getStringValue() + ")";
        } else if (it instanceof NodeInfo n) {
            return Navigator.getPath(n);
        } else {
            return it.getClass().getSimpleName();
        }
    }

    interface Run {
        List<Item> get() throws XPathException;
    }

    static String result(Run r) {
        try {
            List<String> parts = new ArrayList<>();
            for (Item it : r.get()) {
                parts.add(item(it));
            }
            return "[" + String.join(" ", parts) + "]";
        } catch (XPathException e) {
            return err(e);
        } catch (UncheckedXPathException e) {
            return err(e.getXPathException());
        } catch (Exception e) {
            return "!other " + e.getClass().getSimpleName();
        }
    }

    public static void main(String[] args) throws Exception {
        List<String> lines = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        StringBuilder out = new StringBuilder();
        NodeInfo doc = null;
        for (String line : lines) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            if (line.startsWith("doc\t")) {
                doc = config.buildDocumentTree(new StreamSource(new StringReader(line.substring(4)))).getRootNode();
                continue;
            }
            if (line.equals("nodoc")) {
                doc = null;
                continue;
            }
            boolean plan = line.startsWith("plan\t");
            if (plan) {
                line = line.substring(5);
            }
            XPathEvaluator ev = new XPathEvaluator(config);
            IndependentContext ic = ev.getStaticContext();
            if (plan && doc != null) {
                // The context item is a node: otherwise Saxon's Java checks at run time that a
                // leading "/" gives a node, which the port, without XPath 4.0's JNodes, doesn't
                // need to (ARCHITECTURE.md).
                ic.setRequiredContextItemType(AnyXNodeType.getInstance());
            }
            XPathVariable vi = ic.declareVariable(NamespaceUri.NULL, "i");
            XPathVariable vd = ic.declareVariable(NamespaceUri.NULL, "d");
            XPathVariable vs = ic.declareVariable(NamespaceUri.NULL, "s");
            XPathVariable vu = ic.declareVariable(NamespaceUri.NULL, "u");
            XPathVariable ve = ic.declareVariable(NamespaceUri.NULL, "e");
            XPathVariable vn = ic.declareVariable(NamespaceUri.NULL, "n");
            String first;
            String second;
            try {
                XPathExpression xpe = ev.createExpression(line);
                if (plan) {
                    out.append("plan\t").append(line).append('\t').append(xpe.getInternalExpression()).append('\n');
                    continue;
                }
                NodeInfo d = doc;
                Run setup = () -> null;
                XPathDynamicContext[] ctx = new XPathDynamicContext[2];
                for (int k = 0; k < 2; k++) {
                    ctx[k] = xpe.createDynamicContext(d);
                    ctx[k].setVariable(vi, Int64Value.makeIntegerValue(7));
                    ctx[k].setVariable(vd, new DoubleValue(2.5));
                    ctx[k].setVariable(vs, new StringValue("abc"));
                    ctx[k].setVariable(vu, new StringValue("12", BuiltInAtomicType.UNTYPED_ATOMIC));
                    ctx[k].setVariable(ve, EmptySequence.getInstance());
                    ctx[k].setVariable(vn, d == null ? EmptySequence.getInstance() : d);
                }
                first = result(() -> {
                    List<Item> list = new ArrayList<>();
                    SequenceIterator iter = xpe.iterate(ctx[0]);
                    for (Item it; (it = iter.next()) != null; ) {
                        list.add(it);
                    }
                    return list;
                });
                second = result(() -> xpe.evaluate(ctx[1]));
            } catch (XPathException e) {
                first = err(e);
                second = first;
            } catch (Exception e) {
                first = "!other " + e.getClass().getSimpleName();
                second = first;
            }
            out.append(esc(line)).append('\t').append(esc(first)).append('\t')
                    .append(second.equals(first) ? "=" : esc(second)).append('\n');
        }
        // UTF-8 whatever the platform default, so non-ASCII answers come out the same everywhere.
        PrintStream stdout = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        stdout.print(out);
        stdout.flush();
    }
}
