// New in the port: not a port of a Saxon file. It compiles and runs the queries in
// tests/Saxon.Tests/Query/QueryReference.inputs.txt with Saxon-HE's own Java XQuery API
// (net.sf.saxon.query), and prints what each one gives, one "query<TAB>result" line each.
// In the inputs, "\n" in a query stands for a newline. A line "doc<TAB>xml" makes that
// document's root the context item for the queries that follow; "nodoc" clears it. Each query
// can read an external variable $p (declare variable $p external), which is set to the
// integer 42.
// tests/Saxon.Tests/Query/QueryReferenceTests.cs runs the same queries on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// QueryReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/QueryReference.java \
//       tests/Saxon.Tests/Query/QueryReference.inputs.txt > tests/Saxon.Tests/Query/QueryReference.expected.txt
//
// Keep it in step with QueryReferenceTests.cs: same variables, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.om.*;
import net.sf.saxon.query.*;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.util.Navigator;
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

public class QueryReference {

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
            String query = line.replace("\\n", "\n");
            String result;
            try {
                StaticQueryContext sqc = config.newStaticQueryContext();
                XQueryExpression exp = sqc.compileQuery(query);
                DynamicQueryContext dqc = new DynamicQueryContext(config);
                if (doc != null) {
                    dqc.setContextItem(doc);
                }
                dqc.setParameter(new StructuredQName("", NamespaceUri.NULL, "p"), Int64Value.makeIntegerValue(42));
                List<String> parts = new ArrayList<>();
                SequenceIterator iter = exp.iterator(dqc);
                for (Item it; (it = iter.next()) != null; ) {
                    parts.add(item(it));
                }
                result = "[" + String.join(" ", parts) + "]";
            } catch (XPathException e) {
                result = err(e);
            } catch (UncheckedXPathException e) {
                result = err(e.getXPathException());
            } catch (Exception e) {
                result = "!other";
            }
            out.append(esc(line)).append('\t').append(esc(result)).append('\n');
        }
        PrintStream ps = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        ps.print(out);
        ps.flush();
    }
}
