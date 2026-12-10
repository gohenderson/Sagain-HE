// New in the port: not a port of a Saxon file. It runs XPath expressions in Saxon-HE's own
// Java on external objects (XdmExternalObject), for ExternalReferenceTests.cs: for each line of
// the inputs file, "name<tab>expression", the expression is compiled with the variables $t
// (a Thing, id 1), $t2 (another Thing, id 1, equal to $t), $u (a Thing, id 2) and $s (a
// SubThing, id 3) bound to external objects, and the result printed: each item, an external
// object as "ext(" + its string + ")", separated by " | ", or the error's code and message.
// In an expression {T}, {S}, {M} and {O} stand for the names of the types Thing, SubThing,
// IMarker (an interface Thing implements) and the type of all objects; in the output, this
// program's own names for them are printed as the C# test prints its own: "TYPE:Thing" for
// "java-type:ExternalReference$Thing", "Q{NS}Thing" for the EQName, "Thing" for the class name.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ExternalReference.java \
//       tests/Saxon.Tests/Api/ExternalReference.inputs.txt > tests/Saxon.Tests/Api/ExternalReference.expected.txt
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import java.nio.file.*;

public class ExternalReference {
    public interface IMarker {}

    public static class Thing implements IMarker {
        final int id;
        Thing(int id) { this.id = id; }
        @Override public String toString() { return "thing-" + id; }
        @Override public boolean equals(Object o) { return o instanceof Thing && ((Thing) o).id == id; }
        @Override public int hashCode() { return id; }
    }

    public static class SubThing extends Thing {
        SubThing(int id) { super(id); }
        @Override public String toString() { return "sub-" + id; }
    }

    static final String NS = "http://saxon.sf.net/java-type";

    static String names(String s) {
        return s.replace("Q{" + NS + "}ExternalReference-", "Q{NS}")
                .replace("Q{" + NS + "}java.lang.Object", "Q{NS}Object")
                .replace("java-type:ExternalReference$", "TYPE:")
                .replace("java-type:java.lang.Object", "TYPE:Object")
                .replace("jt:ExternalReference-", "P:")
                .replace("jt:java.lang.Object", "P:Object")
                .replace("ExternalReference$", "")
                .replace("java.lang.Object", "Object");
    }

    static String show(XdmValue v) {
        StringBuilder sb = new StringBuilder();
        for (XdmItem item : v) {
            if (sb.length() > 0) sb.append(" | ");
            if (item instanceof XdmExternalObject) {
                sb.append("ext(").append(item.toString()).append(")");
            } else if (item.isAtomicValue()) {
                sb.append(item.getStringValue());
            } else {
                sb.append(item.toString());
            }
        }
        return sb.toString();
    }

    public static void main(String[] a) throws Exception {
        // Saxon finds classes through the context class loader; this program's own are in the
        // source launcher's.
        Thread.currentThread().setContextClassLoader(ExternalReference.class.getClassLoader());
        Processor p = new Processor(false);
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\t", -1);
            String expr = f[1].replace("{T}", "Q{" + NS + "}ExternalReference-Thing")
                    .replace("{S}", "Q{" + NS + "}ExternalReference-SubThing")
                    .replace("{M}", "Q{" + NS + "}ExternalReference-IMarker")
                    .replace("{O}", "Q{" + NS + "}java.lang.Object");
            String result;
            try {
                XPathCompiler xpc = p.newXPathCompiler();
                for (String v : new String[]{"t", "t2", "u", "s"}) {
                    xpc.declareVariable(new QName(v));
                }
                XPathSelector sel = xpc.compile(expr).load();
                sel.setVariable(new QName("t"), new XdmExternalObject(new Thing(1)));
                sel.setVariable(new QName("t2"), new XdmExternalObject(new Thing(1)));
                sel.setVariable(new QName("u"), new XdmExternalObject(new Thing(2)));
                sel.setVariable(new QName("s"), new XdmExternalObject(new SubThing(3)));
                result = show(sel.evaluate());
            } catch (SaxonApiException e) {
                result = "!" + (e.getErrorCode() == null ? "" : e.getErrorCode().getLocalName()) + " " + e.getMessage();
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            System.out.println(f[0] + ": " + names(result).replace("\\", "\\\\").replace("\r", "\\r").replace("\n", "\\n"));
        }
        // s9api calls on external objects and their types.
        ItemTypeFactory itf = new ItemTypeFactory(p);
        ItemType any = itf.getItemType(new XdmExternalObject(new Thing(1)));
        ItemType thing = itf.getExternalObjectType(Thing.class);
        ItemType sub = itf.getExternalObjectType(SubThing.class);
        api("api.anySubsumesThing", () -> any.subsumes(thing));
        api("api.thingSubsumesAny", () -> thing.subsumes(any));
        api("api.anySubsumesAny", () -> any.subsumes(itf.getItemType(new XdmExternalObject(new Thing(2)))));
        api("api.itemSubsumesAny", () -> ItemType.ANY_ITEM.subsumes(any));
        api("api.anySubsumesString", () -> any.subsumes(ItemType.STRING));
        api("api.thingSubsumesSub", () -> thing.subsumes(sub));
        api("api.subSubsumesThing", () -> sub.subsumes(thing));
        api("api.thingType", () -> thing.toString());
        api("api.matchesThing", () -> thing.matches(new XdmExternalObject(new Thing(1))));
        api("api.matchesSub", () -> thing.matches(new XdmExternalObject(new SubThing(1))));
        api("api.subMatchesThing", () -> sub.matches(new XdmExternalObject(new Thing(1))));
        api("api.matchesString", () -> thing.matches(new XdmAtomicValue("thing-1")));
        api("api.anyMatches", () -> any.matches(new XdmExternalObject(new SubThing(1))));
        api("api.factoryObject", () -> show(itf.getExternalObject(new Thing(5))));
        api("api.equals", () -> new XdmExternalObject(new Thing(1)).equals(new XdmExternalObject(new Thing(1))));
        api("api.notEquals", () -> new XdmExternalObject(new Thing(1)).equals(new XdmExternalObject(new Thing(2))));
        api("api.hash", () -> new XdmExternalObject(new Thing(7)).hashCode());
        api("api.object", () -> ((Thing) new XdmExternalObject(new Thing(8)).getExternalObject()).id);
        api("api.wrapped", () -> new XdmExternalObject(new XdmExternalObject(new Thing(9)).getUnderlyingValue()).getExternalObject());
        api("api.stringValue", () -> new XdmExternalObject(new Thing(4)).getStringValue());
        api("api.isAtomic", () -> new XdmExternalObject(new Thing(4)).isAtomicValue());
        api("api.resultClass", () -> {
            XPathCompiler c = p.newXPathCompiler();
            c.declareVariable(new QName("x"));
            XPathSelector sel = c.compile("$x").load();
            sel.setVariable(new QName("x"), new XdmExternalObject(new Thing(1)));
            return sel.evaluateSingle().getClass().getSimpleName();
        });
    }

    interface Call { Object run() throws Exception; }

    static void api(String name, Call c) {
        String result;
        try {
            result = String.valueOf(c.run());
        } catch (Throwable e) {
            result = "!" + e.getClass().getSimpleName();
        }
        System.out.println(name + ": " + names(result));
    }
}
