// New in the port: not a port of a Saxon file. It runs fn:transform in Saxon-HE's own Java
// through XPath, one call per line of tests/Saxon.Tests/Functions/TransformReference.inputs.txt
// ("name<tab>expression"), and prints what each gives, one "name: result" line each; a newline
// in a result is printed as "\n", and a failure as "!" with the error code (or the exception's
// class) and message. Each expression has the stylesheet below as $ss, a small document as its
// context item, and file:///base/q.xpath as its static base URI.
// tests/Saxon.Tests/Functions/TransformReferenceTests.cs makes the same calls on the C# port
// and checks it answers the same, apart from the Java bugs it lists. CI's Java job runs this and
// fails if the committed TransformReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/TransformReference.java \
//       tests/Saxon.Tests/Functions/TransformReference.inputs.txt > tests/Saxon.Tests/Functions/TransformReference.expected.txt
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import net.sf.saxon.trans.XPathException;
import javax.xml.transform.stream.StreamSource;
import java.io.*;
import java.net.URI;
import java.nio.file.*;

public class TransformReference {
    static final String STYLESHEET =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f' exclude-result-prefixes='#all'>"
        + "<xsl:param name='p' select='0'/><xsl:param name='s' static='yes' select='\"no\"'/>"
        + "<xsl:mode name='m' visibility='public'/>"
        + "<xsl:template name='xsl:initial-template'><r p='{$p}'/><xsl:result-document href='two.xml'><two/></xsl:result-document></xsl:template>"
        + "<xsl:template match='/'><n><xsl:value-of select='count(//b)'/></n></xsl:template>"
        + "<xsl:template match='b'><b2><xsl:value-of select='.'/></b2></xsl:template>"
        + "<xsl:template match='/' mode='m'><m/></xsl:template>"
        + "<xsl:template name='named' visibility='public'><xsl:param name='q' select='0'/><q><xsl:value-of select='$q'/></q></xsl:template>"
        + "<xsl:template name='gci' visibility='public'><g><xsl:value-of select='. + 1'/></g></xsl:template>"
        + "<xsl:template name='stat' visibility='public'><s><xsl:value-of select='$s'/></s></xsl:template>"
        + "<xsl:template name='msg' visibility='public'><xsl:message>hello</xsl:message><done/></xsl:template>"
        + "<xsl:template name='boom' visibility='public'><xsl:value-of select='error(xs:QName(\"f:BOOM\"), \"boom\")'/></xsl:template>"
        + "<xsl:template name='eval' visibility='public'><e><xsl:evaluate xpath='\"2 + 2\"'/></e></xsl:template>"
        + "<xsl:function name='f:f' visibility='public'><xsl:param name='x'/><xsl:sequence select='$x * 2'/></xsl:function>"
        + "</xsl:stylesheet>";
    static final String DOCUMENT = "<a><b>t</b><b>u</b></a>";

    public static void main(String[] a) throws Exception {
        // Saxon's SequenceType must be initialized before MapType, or SequenceType.SINGLE_MAP has
        // no item type (SAXON-BUGS.md, bug 94).
        net.sf.saxon.value.SequenceType.ANY_SEQUENCE.toString();
        Processor proc = new Processor(false);
        XdmNode doc = proc.newDocumentBuilder().build(new StreamSource(new StringReader(DOCUMENT)));
        XPathCompiler xp = proc.newXPathCompiler();
        xp.setBaseURI(URI.create("file:///base/q.xpath"));
        xp.declareNamespace("map", "http://www.w3.org/2005/xpath-functions/map");
        xp.declareVariable(new QName("ss"));
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty()) continue;
            int tab = line.indexOf('\t');
            String name = line.substring(0, tab);
            String result;
            try {
                XPathSelector s = xp.compile(line.substring(tab + 1)).load();
                s.setVariable(new QName("ss"), new XdmAtomicValue(STYLESHEET));
                s.setContextItem(doc);
                s.getUnderlyingXPathContext().setErrorReporter(e -> { });
                result = s.evaluate().toString();
            } catch (SaxonApiException e) {
                result = "!" + (e.getErrorCode() == null ? "SaxonApiException" : e.getErrorCode().getLocalName()) + " " + e.getMessage();
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            System.out.println(name + ": " + result.replace("\n", "\\n"));
        }
    }
}
