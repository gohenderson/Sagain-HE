// New in the port: not a port of a Saxon file. Compiles each query or stylesheet in
// tests/Saxon.Tests/Trace/ExplainReference.inputs.txt with Saxon-HE's Java and prints what
// explain (XQueryExecutable.explain, XsltExecutable.explain) writes for it, or the error.
// ExplainReferenceTests.cs does the same on the C# port and expects the same answers.
//
// Each input line is "KIND<TAB>NAME<TAB>TEXT", where KIND is xq or xsl and TEXT is the query or
// stylesheet on one line; its base URI is file:/explain/NAME. Lines starting with # are comments.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.Processor;
import net.sf.saxon.s9api.SaxonApiException;
import net.sf.saxon.s9api.Serializer;
import net.sf.saxon.s9api.XQueryCompiler;
import net.sf.saxon.s9api.XsltCompiler;

import javax.xml.transform.stream.StreamSource;
import java.io.PrintStream;
import java.io.StringReader;
import java.io.StringWriter;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;

public class ExplainReference {

    // Two things in the output depend on Java identity hash codes, which can differ from one JVM
    // to another: the names of anonymous functions (f_ and a number), and the order of the
    // members of a choice made from a UType (the "m[...]" of an alpha code; UType.decompose
    // returns a HashSet of enum constants). The numbers become f_# and the members are sorted;
    // ExplainReferenceTests.cs does the same.
    static final java.util.regex.Pattern ANON = java.util.regex.Pattern.compile("\\}f_-?\\d+");
    static final java.util.regex.Pattern MEMBERS = java.util.regex.Pattern.compile("m\\[([^\\[\\]]*)\\]");

    // The stylesheet's named templates, functions and accumulators and the query's functions come from HashMaps
    // keyed by names whose hash codes take in a NamespaceUri's identity hash code, so their
    // order isn't fixed either: runs of them are sorted, by their text.
    static final String[] SORTED = {"      <template ", "      <function ", "      <accumulator ", "   <declareFunction "};

    static String sortBlocks(String s) {
        String[] lines = s.split("\n", -1);
        java.util.List<String> result = new java.util.ArrayList<>();
        int i = 0;
        while (i < lines.length) {
            String start = null;
            for (String t : SORTED) {
                if (lines[i].startsWith(t)) {
                    start = t;
                }
            }
            if (start == null) {
                result.add(lines[i++]);
                continue;
            }
            java.util.List<String> blocks = new java.util.ArrayList<>();
            while (i < lines.length && lines[i].startsWith(start)) {
                int j = i;
                while (!lines[j].endsWith(">")) {
                    j++;
                }
                if (!lines[j].endsWith("/>")) {
                    String end = start.substring(0, start.indexOf('<')) + "</" + start.trim().substring(1) + ">";
                    while (!lines[j].equals(end)) {
                        j++;
                    }
                }
                blocks.add(String.join("\n", java.util.Arrays.copyOfRange(lines, i, j + 1)));
                i = j + 1;
            }
            java.util.Collections.sort(blocks);
            result.addAll(blocks);
        }
        return String.join("\n", result);
    }

    static String normalize(String s) {
        s = sortBlocks(ANON.matcher(s).replaceAll("}f_#"));
        java.util.regex.Matcher m = MEMBERS.matcher(s);
        StringBuilder sb = new StringBuilder();
        while (m.find()) {
            String[] parts = m.group(1).split(",");
            java.util.Arrays.sort(parts);
            m.appendReplacement(sb, java.util.regex.Matcher.quoteReplacement("m[" + String.join(",", parts) + "]"));
        }
        m.appendTail(sb);
        return sb.toString();
    }

    public static void main(String[] args) throws Exception {
        PrintStream out = new PrintStream(System.out, true, StandardCharsets.UTF_8);
        PrintStream realErr = System.err;
        for (String line : Files.readAllLines(Paths.get(args[0]), StandardCharsets.UTF_8)) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            String[] parts = line.split("\t", 3);
            String kind = parts[0];
            String name = parts[1];
            String text = parts[2];
            Processor processor = new Processor(false);
            StringWriter sw = new StringWriter();
            Serializer ser = processor.newSerializer(sw);
            ser.setOutputProperty(Serializer.Property.METHOD, "xml");
            ser.setOutputProperty(Serializer.Property.INDENT, "yes");
            ser.setOutputProperty(Serializer.Property.OMIT_XML_DECLARATION, "yes");
            out.println("== " + name);
            // Compile-time warnings go to System.err; they aren't compared.
            System.setErr(new PrintStream(java.io.OutputStream.nullOutputStream()));
            try {
                if (kind.equals("xq")) {
                    XQueryCompiler c = processor.newXQueryCompiler();
                    c.setBaseURI(java.net.URI.create("file:/explain/" + name));
                    c.compile(text).explain(ser);
                } else {
                    XsltCompiler c = processor.newXsltCompiler();
                    c.compile(new StreamSource(new StringReader(text), "file:/explain/" + name)).explain(ser);
                }
                out.println(normalize(sw.toString().replace("\r\n", "\n").stripTrailing()));
            } catch (SaxonApiException e) {
                out.println("!" + e.getErrorCode() + " " + e.getMessage());
            } finally {
                System.setErr(realErr);
            }
        }
    }
}
