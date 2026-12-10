// Prints what Saxon-HE's Java sapling API (net.sf.saxon.sapling) builds, for
// SaplingReferenceTests.cs: for each line of the inputs file, "name<tab>output<tab>op<tab>op...",
// the operations build a sapling tree and the result is printed: the tree serialized ("ser",
// SaplingDocument.serialize with no XML declaration), converted ("xdm", toXdmNode), or read as
// a source ("src", DocumentBuilder.build), or the exception.
//
// The operations work on a stack of sapling nodes, the top one current; the tree is the one
// left at the bottom:
//   doc, doc:URI          push a new document (with a base URI)
//   e:NAME                push Saplings.elem(NAME)
//   q:PREFIX|URI|LOCAL    push Saplings.elem(QName)
//   a:NAME=VALUE          withAttr(NAME, VALUE) on the current element
//   aq:PREFIX|URI|LOCAL=VALUE   withAttr(QName, VALUE)
//   ns:PREFIX=URI         withNamespace
//   wt:TEXT               withText on the current element
//   t:TEXT, c:TEXT        withChild of a text node or a comment
//   pi:TARGET=VALUE       withChild of a processing instruction
//   end                   pop the current node and add it to the one below (withChild)
//
// Or, with "dsl" as the first operation, the rest build with the DSL (Saplings.doc and elem
// with a lambda); "{" and "}" open and close a lambda:
//   D{ ... }, D:URI{ ... }      Saplings.doc(definition), Saplings.doc(URI, definition)
//   E:NAME{ ... }, EQ:P|U|L{ ... }   Saplings.elem(NAME, definition), elem(QName, definition)
//   e:NAME{ ... }, q:P|U|L{ ... }    builder.elem(NAME, definition), elem(QName, definition)
//   e:NAME, q:P|U|L       builder.elem(NAME), elem(QName)
//   et:NAME=TEXT, qt:P|U|L=TEXT     builder.elem(NAME, TEXT), elem(QName, TEXT)
//   a:NAME=VALUE, aq:P|U|L=VALUE, ns:PREFIX=URI   attr and ns (element builders)
//   dn:URI, dn:#null      defaultNs
//   t:TEXT, c:TEXT, pi:TARGET=VALUE  text, comment, pi
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import net.sf.saxon.sapling.*;
import net.sf.saxon.sapling.dsl.*;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class SaplingReference {
    static String nul(String s) {
        return s.equals("#null") ? null : s;
    }

    static QName qname(String s) {
        String[] p = s.split("\\|", -1);
        return new QName(p[0], p[1], p[2]);
    }

    static String left(String arg) {
        int eq = arg.indexOf('=');
        return eq < 0 ? arg : arg.substring(0, eq);
    }

    static String right(String arg) {
        int eq = arg.indexOf('=');
        return eq < 0 ? "" : arg.substring(eq + 1);
    }

    // Runs DSL operations from ops[pos] on a builder, up to the matching "}" or the end;
    // returns the position after it.
    static int dsl(String[] ops, int pos, CommonBuilder<?> b) {
        while (pos < ops.length) {
            String op = ops[pos++];
            if (op.equals("}")) {
                return pos;
            }
            boolean open = op.endsWith("{");
            if (open) {
                op = op.substring(0, op.length() - 1);
            }
            int colon = op.indexOf(':');
            String kind = colon < 0 ? op : op.substring(0, colon);
            String arg = colon < 0 ? "" : op.substring(colon + 1);
            final int start = pos;
            int[] end = {pos};
            switch (kind) {
                case "e":
                    if (open) {
                        b.elem(arg, x -> end[0] = dsl(ops, start, x));
                        pos = end[0];
                    } else {
                        b.elem(arg);
                    }
                    break;
                case "q":
                    if (open) {
                        b.elem(qname(arg), x -> end[0] = dsl(ops, start, x));
                        pos = end[0];
                    } else {
                        b.elem(qname(arg));
                    }
                    break;
                case "et": b.elem(left(arg), right(arg)); break;
                case "qt": b.elem(qname(left(arg)), right(arg)); break;
                case "a": ((ElementBuilder) b).attr(left(arg), right(arg)); break;
                case "aq": ((ElementBuilder) b).attr(qname(left(arg)), right(arg)); break;
                case "ns": ((ElementBuilder) b).ns(left(arg), right(arg)); break;
                case "dn": b.defaultNs(nul(arg)); break;
                case "t": b.text(arg); break;
                case "c": b.comment(arg); break;
                case "pi": b.pi(left(arg), right(arg)); break;
                default: throw new IllegalArgumentException("Unknown operation " + op);
            }
        }
        return pos;
    }

    static Object buildDsl(String[] ops) {
        String op = ops[0];
        String body = op.substring(0, op.length() - 1);
        int colon = body.indexOf(':');
        String kind = colon < 0 ? body : body.substring(0, colon);
        String arg = colon < 0 ? null : body.substring(colon + 1);
        switch (kind) {
            case "D": return arg == null ? Saplings.doc(b -> dsl(ops, 1, b)) : Saplings.doc(arg, b -> dsl(ops, 1, b));
            case "E": return Saplings.elem(arg, b -> dsl(ops, 1, b));
            case "EQ": return Saplings.elem(qname(arg), b -> dsl(ops, 1, b));
            default: throw new IllegalArgumentException("Unknown operation " + op);
        }
    }

    static Object build(String[] ops) {
        Deque<Object> stack = new ArrayDeque<>();
        for (String op : ops) {
            int colon = op.indexOf(':');
            String kind = colon < 0 ? op : op.substring(0, colon);
            String arg = colon < 0 ? "" : op.substring(colon + 1);
            switch (kind) {
                case "doc": stack.push(colon < 0 ? Saplings.doc() : Saplings.doc(arg)); break;
                case "e": stack.push(Saplings.elem(arg)); break;
                case "q": stack.push(Saplings.elem(qname(arg))); break;
                case "a": stack.push(((SaplingElement) stack.pop()).withAttr(left(arg), right(arg))); break;
                case "aq": stack.push(((SaplingElement) stack.pop()).withAttr(qname(left(arg)), right(arg))); break;
                case "ns": stack.push(((SaplingElement) stack.pop()).withNamespace(left(arg), right(arg))); break;
                case "wt": stack.push(((SaplingElement) stack.pop()).withText(arg)); break;
                case "t": stack.push(add(stack.pop(), Saplings.text(arg))); break;
                case "c": stack.push(add(stack.pop(), Saplings.comment(arg))); break;
                case "pi": stack.push(add(stack.pop(), Saplings.pi(left(arg), right(arg)))); break;
                case "end": {
                    SaplingNode child = (SaplingNode) stack.pop();
                    stack.push(add(stack.pop(), child));
                    break;
                }
                default: throw new IllegalArgumentException("Unknown operation " + op);
            }
        }
        return stack.peekLast();
    }

    static Object add(Object parent, SaplingNode child) {
        return parent instanceof SaplingDocument
                ? ((SaplingDocument) parent).withChild(child)
                : ((SaplingElement) parent).withChild(child);
    }

    public static void main(String[] a) throws Exception {
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\t", -1);
            String result;
            Processor p = new Processor(false);
            try {
                String[] ops = Arrays.copyOfRange(f, 2, f.length);
                Object tree = ops.length > 0 && ops[0].equals("dsl")
                        ? buildDsl(Arrays.copyOfRange(ops, 1, ops.length))
                        : build(ops);
                switch (f[1]) {
                    case "ser": {
                        StringWriter sw = new StringWriter();
                        Serializer s = p.newSerializer(sw);
                        s.setOutputProperty(Serializer.Property.OMIT_XML_DECLARATION, "yes");
                        ((SaplingDocument) tree).serialize(s);
                        result = sw.toString();
                        break;
                    }
                    case "xdm": {
                        XdmNode node = tree instanceof SaplingDocument
                                ? ((SaplingDocument) tree).toXdmNode(p)
                                : ((SaplingElement) tree).toXdmNode(p);
                        result = node.getNodeKind() + " " + node.getBaseURI() + " " + node;
                        break;
                    }
                    case "src": {
                        XdmNode node = p.newDocumentBuilder().build((SaplingDocument) tree);
                        result = node.getNodeKind() + " " + node.getBaseURI() + " " + node;
                        break;
                    }
                    default: throw new IllegalArgumentException("Unknown output " + f[1]);
                }
            } catch (SaxonApiException e) {
                result = "!SaxonApiException " + (e.getErrorCode() == null ? "" : e.getErrorCode().getEQName() + " ") + e.getMessage();
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            System.out.println(f[0] + ": " + result.replace("\\", "\\\\").replace("\r", "\\r").replace("\n", "\\n"));
        }
    }
}
