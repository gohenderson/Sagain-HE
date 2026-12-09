// Prints what Saxon-HE's Java push API (Processor.newPush) builds, for PushReferenceTests.cs:
// for each line of the inputs file, "name<tab>destination<tab>op<tab>op...", the operations
// are applied to a new Push on the destination ("ser", a Serializer with no XML declaration,
// or "xdm", an XdmDestination), and the result printed: the serialized output or the node, or
// the exception. The operations work on a stack of containers, the top one current:
//   doc, doc!            start a document (doc! a well-formed one) and push it
//   e:NAME               add an element by local name and push it
//   q:PREFIX|URI|LOCAL   add an element by QName and push it
//   a:NAME=VALUE         add an attribute by local name (VALUE "#null" is a null)
//   aq:PREFIX|URI|LOCAL=VALUE   add an attribute by QName
//   ns:PREFIX=URI        add a namespace binding
//   t:TEXT, c:TEXT       add a text node or a comment (TEXT "#null" is a null)
//   pi:TARGET=VALUE      add a processing instruction
//   dn:URI               set the default namespace
//   close                close the current container and pop it
//   shut                 close the current container and keep it current
//   up                   pop the current container without closing it
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import net.sf.saxon.s9api.push.*;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class PushReference {
    static String nul(String s) {
        return s.equals("#null") ? null : s;
    }

    static QName qname(String s) {
        String[] p = s.split("\\|", -1);
        return new QName(p[0], p[1], p[2]);
    }

    public static void main(String[] a) throws Exception {
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\t", -1);
            String result;
            Processor p = new Processor(false);
            StringWriter sw = new StringWriter();
            XdmDestination xdm = new XdmDestination();
            Destination dest;
            if (f[1].equals("ser")) {
                Serializer s = p.newSerializer(sw);
                s.setOutputProperty(Serializer.Property.OMIT_XML_DECLARATION, "yes");
                dest = s;
            } else {
                dest = xdm;
            }
            try {
                Push push = p.newPush(dest);
                Deque<Container> stack = new ArrayDeque<>();
                for (int i = 2; i < f.length; i++) {
                    String op = f[i];
                    int colon = op.indexOf(':');
                    String kind = colon < 0 ? op : op.substring(0, colon);
                    String arg = colon < 0 ? "" : op.substring(colon + 1);
                    int eq = arg.indexOf('=');
                    String left = eq < 0 ? arg : arg.substring(0, eq);
                    String right = eq < 0 ? "" : arg.substring(eq + 1);
                    switch (kind) {
                        case "doc": stack.push(push.document(false)); break;
                        case "doc!": stack.push(push.document(true)); break;
                        case "e": stack.push(stack.peek().element(arg)); break;
                        case "q": stack.push(stack.peek().element(qname(arg))); break;
                        case "a": ((Element) stack.peek()).attribute(left, nul(right)); break;
                        case "aq": ((Element) stack.peek()).attribute(qname(left), nul(right)); break;
                        case "ns": ((Element) stack.peek()).namespace(left, right); break;
                        case "t": stack.peek().text(nul(arg)); break;
                        case "c": stack.peek().comment(nul(arg)); break;
                        case "pi": stack.peek().processingInstruction(left, nul(right)); break;
                        case "dn": stack.peek().setDefaultNamespace(arg); break;
                        case "close": stack.pop().close(); break;
                        case "shut": stack.peek().close(); break;
                        case "up": stack.pop(); break;
                        default: throw new IllegalArgumentException("Unknown operation " + op);
                    }
                }
                result = f[1].equals("ser") ? sw.toString() : String.valueOf(xdm.getXdmNode());
            } catch (SaxonApiException e) {
                result = "!SaxonApiException " + (e.getErrorCode() == null ? "" : e.getErrorCode().getEQName() + " ") + e.getMessage();
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            System.out.println(f[0] + ": " + result.replace("\\", "\\\\").replace("\r", "\\r").replace("\n", "\\n"));
        }
    }
}
