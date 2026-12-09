// New in the port: not a port of a Saxon file. It evaluates each XPath expression of
// tests/Saxon.Tests/Functions/FunctionReference.inputs.txt ("name<tab>expression") in an XSLT
// stylesheet with Saxon-HE's own Java (xsl:sequence in the template xsl:initial-template), and
// prints what each gives, one "name: result" line each; a newline in a result is printed as
// "\n", and a failure as "!" with the error code (or the exception's class) and message. The
// stylesheet's base URI is tests/Saxon.Tests/Functions/FunctionReference/x.xsl, so relative
// URIs find the documents in that folder, and that folder's URI is printed as "DIR/"; it binds the prefixes xs, saxon and map, and has
// the key k (match="*", use="@id"). It is for functions that read documents or need XSLT:
// fn:path, stream-available, saxon:doc and saxon:map-untyped-contains.
// tests/Saxon.Tests/Functions/FunctionReferenceTests.cs evaluates the same expressions in the
// C# port and checks it answers the same, apart from the Java bugs it lists. CI's Java job runs
// this and fails if the committed FunctionReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/FunctionReference.java \
//       tests/Saxon.Tests/Functions/FunctionReference.inputs.txt > tests/Saxon.Tests/Functions/FunctionReference.expected.txt
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import javax.xml.transform.stream.StreamSource;
import java.io.*;
import java.net.URI;
import java.nio.file.*;

public class FunctionReference {

    static String stylesheet(String expr) {
        return "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'"
                + " xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:saxon='http://saxon.sf.net/'"
                + " xmlns:map='http://www.w3.org/2005/xpath-functions/map' exclude-result-prefixes='#all'>"
                + "<xsl:template name='xsl:initial-template'><xsl:sequence select=\"" + expr.replace("&", "&amp;").replace("<", "&lt;").replace("\"", "&quot;") + "\"/></xsl:template>"
                + "</xsl:stylesheet>";
    }

    public static void main(String[] a) throws Exception {
        Processor proc = new Processor(false);
        String base = Path.of("tests/Saxon.Tests/Functions/FunctionReference/x.xsl").toAbsolutePath().toUri().toString();
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            int tab = line.indexOf('\t');
            String name = line.substring(0, tab);
            String result;
            try {
                XsltCompiler comp = proc.newXsltCompiler();
                comp.setErrorReporter(e -> { });
                XsltExecutable exec = comp.compile(new StreamSource(new StringReader(stylesheet(line.substring(tab + 1))), base));
                Xslt30Transformer t = exec.load30();
                t.setErrorReporter(e -> { });
                result = t.callTemplate(null).toString();
            } catch (SaxonApiException e) {
                result = "!" + (e.getErrorCode() == null ? "SaxonApiException" : e.getErrorCode().getLocalName()) + " " + e.getMessage();
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            String dir = base.substring(0, base.length() - "x.xsl".length());
            System.out.println(name + ": " + result.replace(dir.replace("file:///", "file:/"), "DIR/").replace(dir, "DIR/").replace("\n", "\\n"));
        }
    }
}
