// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java s9api
// (net.sf.saxon.s9api and its streams) through a fixed list of calls, and prints what each one
// gives, one "name: result" line each; a newline in a result is printed as "\n", and a failure
// as "!" with the exception's class and message. The document most calls work on is the first
// line of tests/Saxon.Tests/Api/ApiReference.inputs.txt.
// tests/Saxon.Tests/Api/ApiReferenceTests.cs makes the same calls on the C# port (Saxon.Api)
// and checks it answers the same, apart from the Java bugs it lists. CI's Java job runs this and
// fails if the committed ApiReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ApiReference.java \
//       tests/Saxon.Tests/Api/ApiReference.inputs.txt > tests/Saxon.Tests/Api/ApiReference.expected.txt
//
// Keep it in step with ApiReferenceTests.cs: same names, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import net.sf.saxon.s9api.streams.*;
import javax.xml.transform.stream.StreamSource;
import java.io.*;
import java.util.*;
import java.nio.file.*;
import static net.sf.saxon.s9api.streams.Steps.*;

public class ApiReference {
    static void p(String k, Object v) { System.out.println(k + ": " + String.valueOf(v).replace("\n", "\\n")); }
    interface T { Object run() throws Exception; }
    static void t(String k, T f) { try { p(k, f.run()); } catch (Throwable e) { p(k, "!" + e.getClass().getSimpleName() + " " + e.getMessage()); } }
    public static void main(String[] a) throws Exception {
        Processor proc = new Processor(false);
        DocumentBuilder db = proc.newDocumentBuilder();
        String xml = Files.readAllLines(Path.of(a[0])).get(0);
        XdmNode doc = db.build(new StreamSource(new StringReader(xml)));
        t("qname.clark", () -> new QName("p", "u", "l").getClarkName());
        t("qname.eq", () -> QName.fromClarkName("{u}l").getEQName());
        t("qname.str", () -> new QName("p", "u", "l").toString());
        t("qname.clarkMissing", () -> QName.fromClarkName("{u}").getLocalName().length());
        t("qname.eqMissing", () -> QName.fromEQName("Q{u}").getLocalName().length());
        t("atomic.int", () -> new XdmAtomicValue(42).getPrimitiveTypeName());
        t("atomic.lex", () -> new XdmAtomicValue("12", ItemType.INTEGER).getLongValue());
        t("atomic.badlex", () -> new XdmAtomicValue("x", ItemType.INTEGER));
        t("atomic.trueLong", () -> new XdmAtomicValue(true).getLongValue());
        t("atomic.trueDouble", () -> new XdmAtomicValue(true).getDoubleValue());
        t("atomic.trueDecimal", () -> new XdmAtomicValue(true).getDecimalValue());
        t("atomic.str", () -> new XdmAtomicValue(3.5e0).toString());
        t("doc.str", () -> doc.toString());
        t("doc.kind", () -> doc.getNodeKind());
        t("doc.outer", () -> doc.getOutermostElement().getNodeName());
        t("doc.attr", () -> doc.getOutermostElement().getAttributeValue(new QName("x")));
        XPathCompiler xp = proc.newXPathCompiler();
        t("xp.count", () -> xp.evaluate("count(//b)", doc));
        t("xp.single", () -> xp.evaluateSingle("//b[2]/@y", doc).getStringValue());
        t("xp.seq", () -> xp.evaluate("(1, 2.5, 'a', true())", null));
        XPathCompiler xpv = proc.newXPathCompiler();
        xpv.declareVariable(new QName("v"), ItemType.INTEGER, OccurrenceIndicator.ONE);
        t("xp.var", () -> { XPathSelector s = xpv.compile("$v * 2").load(); s.setVariable(new QName("v"), new XdmAtomicValue(21)); return s.evaluate(); });
        t("xp.varType", () -> { XPathSelector s = xpv.compile("$v * 2").load(); s.setVariable(new QName("v"), new XdmAtomicValue("x")); return s.evaluate(); });
        t("xp.undeclared", () -> { XPathSelector s = xpv.compile("1").load(); s.setVariable(new QName("w"), new XdmAtomicValue(1)); return s.evaluate(); });
        t("xp.static", () -> xp.compile("1 +"));
        t("xp.dynamic", () -> xp.evaluate("1 div 0", null));
        t("xp.missingVar", () -> xpv.evaluate("$v", null));
        t("xp.ebv", () -> { XPathSelector s = xp.compile("//b").load(); s.setContextItem(doc); return s.effectiveBooleanValue(); });
        t("xp.resultType", () -> { XPathExecutable e = xp.compile("//b"); return e.getResultItemType() + " " + e.getResultCardinality(); });
        t("xp.vars", () -> { List<String> l = new ArrayList<>(); xpv.compile("$v").iterateExternalVariables().forEachRemaining(q -> l.add(q.toString())); return l; });
        t("xp.pattern", () -> { XPathSelector s = xp.compilePattern("b[@y]").load(); s.setContextItem(xp.evaluateSingle("//b[2]", doc)); boolean r1 = s.effectiveBooleanValue(); s.setContextItem(xp.evaluateSingle("//b[1]", doc)); return r1 + " " + s.effectiveBooleanValue(); });
        t("xp.iter", () -> { List<String> l = new ArrayList<>(); for (XdmItem i : xp.compile("//b/string()").load()) l.add(i.getStringValue()); return l; });
        xp.declareNamespace("q", "urn:q");
        t("xp.ns", () -> xp.evaluate("QName('urn:q', 'q:z') eq xs:QName('q:z')", null));
        t("xp.version", () -> xp.getLanguageVersion());
        t("xp.decfmt", () -> { XPathCompiler c = proc.newXPathCompiler(); c.setDecimalFormatProperty("decimal-separator", ","); c.setDecimalFormatProperty("grouping-separator", "."); return c.evaluate("format-number(1234.5, '#.##0,00')", null); });
        t("xp.decfmtBad", () -> { XPathCompiler c = proc.newXPathCompiler(); c.setDecimalFormatProperty("decimal-separator", "ab"); return "ok"; });
        Serializer ser = proc.newSerializer();
        ser.setOutputProperty(Serializer.Property.OMIT_XML_DECLARATION, "yes");
        t("ser.node", () -> ser.serializeNodeToString(doc));
        Serializer ser2 = proc.newSerializer();
        ser2.setOutputProperty(Serializer.Property.METHOD, "json");
        t("ser.json", () -> ser2.serializeToString(xp.evaluate("map{'a': [1, 'x']}", null)));
        t("ser.indent", () -> { StringWriter w = new StringWriter(); Serializer s = proc.newSerializer(w); s.setOutputProperty(Serializer.Property.INDENT, "yes"); s.setOutputProperty(Serializer.Property.OMIT_XML_DECLARATION, "yes"); s.serializeNode(doc); return w.toString(); });
        t("ser.prop", () -> Serializer.getProperty(new QName("indent")).toString());
        t("map.get", () -> { Map<String, Integer> m = new LinkedHashMap<>(); m.put("a", 1); XdmMap x = XdmMap.makeMap(m); return x.get("a") + " " + x.mapSize() + " " + x.containsKey(new XdmAtomicValue("b")); });
        t("map.str", () -> XdmMap.makeMap(Collections.singletonMap("k", "v")).toString());
        t("arr.str", () -> XdmArray.makeArray(new Object[]{1, "b", true}).toString());
        t("arr.get", () -> XdmArray.makeArray(new Object[]{1, "b"}).get(1));
        t("stream.count", () -> doc.select(descendant("b")).asListOfNodes().size());
        t("stream.attr", () -> doc.select(descendant().then(attribute("y"))).asString());
        t("stream.path", () -> doc.select(path("a", "b")).asList().size());
        t("stream.text", () -> doc.select(descendant(Predicates.isText())).asList().size());
        t("stream.untilInc", () -> { List<String> l = new ArrayList<>(); doc.select(descendant()).untilFirstInclusive(i -> i instanceof XdmNode n && n.getNodeKind() == XdmNodeKind.ELEMENT && n.getNodeName().getLocalName().equals("b")).forEach(i -> l.add(((XdmNode) i).getNodeKind().toString())); return l; });
        t("stream.untilExc", () -> { List<String> l = new ArrayList<>(); doc.select(descendant()).untilFirstExclusive(i -> i instanceof XdmNode n && n.getNodeKind() == XdmNodeKind.ELEMENT && n.getNodeName().getLocalName().equals("b")).forEach(i -> l.add(((XdmNode) i).getNodeKind().toString())); return l; });
        t("stream.atomize", () -> doc.select(descendant("b").then(atomize())).asListOfAtomic());
        proc.registerExtensionFunction(new ExtensionFunction() {
            public QName getName() { return new QName("urn:ext", "twice"); }
            public SequenceType getResultType() { return SequenceType.makeSequenceType(ItemType.INTEGER, OccurrenceIndicator.ONE); }
            public SequenceType[] getArgumentTypes() { return new SequenceType[]{SequenceType.makeSequenceType(ItemType.INTEGER, OccurrenceIndicator.ONE)}; }
            public XdmValue call(XdmValue[] args) throws SaxonApiException { return new XdmAtomicValue(((XdmAtomicValue) args[0].itemAt(0)).getLongValue() * 2); }
        });
        XPathCompiler xp2 = proc.newXPathCompiler();
        xp2.declareNamespace("e", "urn:ext");
        t("ext.call", () -> xp2.evaluate("e:twice(21)", null));
        t("ext.untyped", () -> xp2.evaluate("e:twice(xs:untypedAtomic('4'))", null));
        t("ext.badArg", () -> xp2.evaluate("e:twice('x')", null));
        ItemTypeFactory itf = new ItemTypeFactory(proc);
        t("itf.atomic", () -> itf.getAtomicType(new QName("http://www.w3.org/2001/XMLSchema", "integer")));
        t("itf.matches", () -> ItemType.DECIMAL.matches(new XdmAtomicValue(3)) + " " + ItemType.STRING.matches(new XdmAtomicValue(3)));
        t("itf.parse", () -> itf.parseItemType("element(b)"));
        t("itf.piNoNs", () -> itf.getItemType(XdmNodeKind.PROCESSING_INSTRUCTION, new QName("pi")));
        t("itf.piNs", () -> itf.getItemType(XdmNodeKind.PROCESSING_INSTRUCTION, new QName("urn:x", "pi")));
        t("itf.map", () -> itf.getMapType(ItemType.STRING, SequenceType.makeSequenceType(ItemType.INTEGER, OccurrenceIndicator.ONE)));
        t("fn.call", () -> XdmFunctionItem.getSystemFunction(proc, new QName("http://www.w3.org/2005/xpath-functions", "upper-case"), 1).call(proc, new XdmAtomicValue("abc")));
        t("value.str", () -> xp.evaluate("(1, 'a', parse-xml-fragment('<e/>'))", null).toString());
        t("value.size", () -> xp.evaluate("(1, 'a', parse-xml-fragment('<e/>'))", null).size());
        t("dest.xdm", () -> { XdmDestination d = new XdmDestination(); db.parse(new StreamSource(new StringReader("<z>1</z>")), d); return d.getXdmNode(); });
        t("dest.raw", () -> { RawDestination d = new RawDestination(); proc.writeXdmValue(xp.evaluate("(1, 2)", null), d); return d.getXdmValue(); });
        t("ws.all", () -> { DocumentBuilder b = proc.newDocumentBuilder(); b.setWhitespaceStrippingPolicy(WhitespaceStrippingPolicy.ALL); return b.build(new StreamSource(new StringReader("<a> <b/> </a>"))); });
        t("ws.custom", () -> { DocumentBuilder b = proc.newDocumentBuilder(); b.setWhitespaceStrippingPolicy(WhitespaceStrippingPolicy.makeCustomPolicy(q -> q.getLocalName().equals("a"))); return b.build(new StreamSource(new StringReader("<a> <b> </b> </a>"))); });
        t("db.notWf", () -> db.build(new StreamSource(new StringReader("<a>"))));
        t("db.lines", () -> { DocumentBuilder b = proc.newDocumentBuilder(); b.setLineNumbering(true); XdmNode d = b.build(new StreamSource(new StringReader("<a>\n<b/></a>"))); return xp.evaluateSingle("//b", d) instanceof XdmNode n ? n.getLineNumber() : -1; });
        proc.declareCollation("urn:ci", String.CASE_INSENSITIVE_ORDER);
        t("coll.compare", () -> xp.evaluate("compare('a', 'A', 'urn:ci')", null));
        t("coll.distinct", () -> xp.evaluate("count(distinct-values(('a', 'A'), 'urn:ci'))", null));
        t("coll.redeclare", () -> { proc.declareCollation("http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive", String.CASE_INSENSITIVE_ORDER); return "ok"; });
        t("seqtype", () -> SequenceType.makeSequenceType(ItemType.STRING, OccurrenceIndicator.ZERO_OR_MORE).getOccurrenceIndicator());
        t("node.axis", () -> { List<String> l = new ArrayList<>(); doc.getOutermostElement().axisIterator(Axis.CHILD).forEachRemaining(n -> l.add(n.getNodeKind().toString())); return l; });
        t("node.parent", () -> doc.getOutermostElement().getParent().getNodeKind());
        t("node.typed", () -> doc.getOutermostElement().getTypedValue());
    }
}
