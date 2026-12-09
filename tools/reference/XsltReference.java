// New in the port: not a port of a Saxon file. It compiles and runs the stylesheets in
// tests/Saxon.Tests/Style/XsltReference.inputs.txt with Saxon-HE's own Java stylesheet compiler
// (net.sf.saxon.style.Compilation) and XsltController, and prints what each one gives, one
// "stylesheet<TAB>result" line each: the principal result serialized as the stylesheet's
// xsl:output says, or "!code message" for the first error reported (at compile time or run
// time). In the inputs, "\n" in a stylesheet stands for a newline. A line "doc<TAB>xml" makes
// that document the source for the stylesheets that follow (templates are applied to it, and
// it is the global context item); "nodoc" clears it, and then the template named
// xsl:initial-template is called. A line "lib<TAB>package" adds a library package that the
// stylesheets that follow can use with xsl:use-package (each stylesheet compiles the library
// packages afresh, in order, so a library package can use the ones before it); "nolib" clears
// them. Each stylesheet can declare a parameter $p, which is set to the integer 42.
// tests/Saxon.Tests/Style/XsltReferenceTests.cs runs the same stylesheets on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// XsltReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference; /tmp/cp.txt is Saxon's
// dependencies, as BUILDING.md makes it):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/XsltReference.java \
//       tests/Saxon.Tests/Style/XsltReference.inputs.txt > tests/Saxon.Tests/Style/XsltReference.expected.txt
//
// Keep it in step with XsltReferenceTests.cs: same parameters, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.PreparedStylesheet;
import net.sf.saxon.event.Receiver;
import net.sf.saxon.expr.instruct.GlobalParameterSet;
import net.sf.saxon.lib.ErrorReporter;
import net.sf.saxon.om.NamespaceUri;
import net.sf.saxon.om.NodeInfo;
import net.sf.saxon.om.StructuredQName;
import net.sf.saxon.s9api.XmlProcessingError;
import net.sf.saxon.style.Compilation;
import net.sf.saxon.style.StylesheetPackage;
import net.sf.saxon.trans.CompilerInfo;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.trans.XsltController;
import net.sf.saxon.value.Int64Value;

import javax.xml.transform.stream.StreamResult;
import javax.xml.transform.stream.StreamSource;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.PrintStream;
import java.io.StringReader;
import java.io.StringWriter;
import java.net.URI;
import java.util.ArrayList;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;

public class XsltReference {

    static final Configuration config = new Configuration();

    // An input document for xsl:source-document and doc(), served from memory so that the
    // stylesheets need no files: file:///reference/in/a.xml. XsltReferenceTests.cs has the same.
    static final String INPUT_A = "<doc>\n  <a n=\"1\">x</a>\n  <a n=\"2\">y</a>\n</doc>";

    static {
        config.setResourceResolver(request ->
                request.uri != null && request.uri.matches("file:/+reference/in/a\\.xml")
                        ? new StreamSource(new StringReader(INPUT_A), request.uri)
                        : null);
    }

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    static String err(String code, String message) {
        return "!" + (code == null ? "" : code) + " " + message;
    }

    // Remembers the first error reported.
    static final class FirstError implements ErrorReporter {
        String code;
        String message;

        public void report(XmlProcessingError error) {
            if (!error.isWarning() && message == null) {
                code = error.getErrorCode() == null ? null : error.getErrorCode().getLocalName();
                message = error.getMessage();
            }
        }
    }

    static String run(String xsl, String docText, List<String> libs) {
        FirstError first = new FirstError();
        try {
            CompilerInfo info = new CompilerInfo(config);
            info.setErrorReporter(first);
            for (int i = 0; i < libs.size(); i++) {
                StylesheetPackage lib = new Compilation(config, info).compilePackage(
                        new StreamSource(new StringReader(libs.get(i)), "file:///reference/lib" + i + ".xsl")).getStylesheetPackage();
                info.getPackageLibrary().addPackage(lib);
            }
            PreparedStylesheet pss = Compilation.compileSingletonPackage(config, info,
                    new StreamSource(new StringReader(xsl), "file:///reference/s.xsl"));
            XsltController controller = pss.newController();
            controller.setMessageHandler(m -> { });
            // Secondary results (xsl:result-document) are kept in memory and shown after the
            // principal result.
            controller.setBaseOutputURI("file:///reference/out/principal.xml");
            List<String> uris = new ArrayList<>();
            List<StringWriter> writers = new ArrayList<>();
            controller.setResultDocumentResolver((context, href, base, props) -> {
                String uri;
                try {
                    uri = href.isEmpty() ? new URI(base).toString() : new URI(base).resolve(href).toString();
                } catch (Exception e) {
                    throw new XPathException("Invalid URI " + href);
                }
                StringWriter w = new StringWriter();
                uris.add(uri);
                writers.add(w);
                Receiver r = config.getSerializerFactory().getReceiver(new StreamResult(w), props, controller.makePipelineConfiguration());
                r.setSystemId(uri);
                return r;
            });
            GlobalParameterSet params = new GlobalParameterSet();
            params.put(new StructuredQName("", NamespaceUri.NULL, "p"), Int64Value.makeIntegerValue(42));
            NodeInfo doc = null;
            if (docText != null) {
                doc = controller.makeSourceTree(new StreamSource(new StringReader(docText), "file:///reference/d.xml"), 0);
                controller.setGlobalContextItem(doc);
            }
            controller.initializeController(params);
            StringWriter sw = new StringWriter();
            Receiver out = config.getSerializerFactory().getReceiver(new StreamResult(sw), pss.getDeclaredSerializationProperties(), controller.makePipelineConfiguration());
            if (doc != null) {
                controller.applyTemplates(doc, out);
            } else {
                controller.callTemplate(new StructuredQName("xsl", NamespaceUri.XSLT, "initial-template"), out);
            }
            StringBuilder result = new StringBuilder(sw.toString());
            for (int i = 0; i < uris.size(); i++) {
                result.append("\n[").append(uris.get(i)).append("]\n").append(writers.get(i).toString());
            }
            return result.toString().replace("\r", "");
        } catch (XPathException e) {
            return first.message != null ? err(first.code, first.message)
                    : err(e.getErrorCodeQName() == null ? null : e.getErrorCodeQName().getLocalPart(), e.getMessage());
        } catch (UncheckedXPathException e) {
            XPathException x = e.getXPathException();
            return err(x.getErrorCodeQName() == null ? null : x.getErrorCodeQName().getLocalPart(), x.getMessage());
        } catch (Exception e) {
            return "!other";
        }
    }

    public static void main(String[] args) throws Exception {
        List<String> lines = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        StringBuilder out = new StringBuilder();
        String doc = null;
        List<String> libs = new ArrayList<>();
        for (String line : lines) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            if (line.startsWith("doc\t")) {
                doc = line.substring(4).replace("\\n", "\n");
                continue;
            }
            if (line.equals("nodoc")) {
                doc = null;
                continue;
            }
            if (line.startsWith("lib\t")) {
                libs.add(line.substring(4).replace("\\n", "\n"));
                continue;
            }
            if (line.equals("nolib")) {
                libs.clear();
                continue;
            }
            String xsl = line.replace("\\n", "\n");
            out.append(esc(line)).append('\t').append(esc(run(xsl, doc, libs))).append('\n');
        }
        PrintStream ps = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        ps.print(out);
        ps.flush();
    }
}
