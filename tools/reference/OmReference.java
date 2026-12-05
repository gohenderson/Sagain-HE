// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java names, namespaces and
// attributes (net.sf.saxon.om: NodeName and its implementations, NamePool, PrefixPool,
// NamespaceBinding, NamespaceMap, NamespaceDeltaMap, QNameParser, AttributeInfo and the attribute
// maps) on the strings in tests/Saxon.Tests/Om/OmReference.inputs.txt, and on sequences of
// operations chosen by a small pseudo-random generator that the C# test reproduces exactly, and
// prints what they answer, one "operation<TAB>result" line each.
// tests/Saxon.Tests/Om/OmReferenceTests.cs runs the same operations on the C# port and checks it
// answers the same. CI's Java job runs this and fails if the committed OmReference.expected.txt
// differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/OmReference.java \
//       tests/Saxon.Tests/Om/OmReference.inputs.txt > tests/Saxon.Tests/Om/OmReference.expected.txt
//
// Keep it in step with OmReferenceTests.cs: same operations, same order, same formatting.
//
// Hash codes aren't printed: NamespaceUri's is Java's identity hash code, which changes from run
// to run, and every name's hash code depends on it. Instead the program checks that equal names
// have equal hash codes.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.event.ReceiverOption;
import net.sf.saxon.expr.parser.Loc;
import net.sf.saxon.om.*;
import net.sf.saxon.query.XQueryParser;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.type.BuiltInAtomicType;
import net.sf.saxon.type.SimpleType;
import net.sf.saxon.z.IntPredicateLambda;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.*;

public class OmReference {

    interface Op {
        String get() throws Exception;
    }

    private static final StringBuilder out = new StringBuilder();

    static final NamespaceUri DEFAULT_NS = NamespaceUri.of("http://default.example/");

    // The resolver for QNameParser: a default namespace, x and y (to the same URI).
    static final NamespaceMap RESOLVER = NamespaceMap.emptyMap()
            .put("", DEFAULT_NS)
            .put("x", NamespaceUri.of("http://x.example/"))
            .put("y", NamespaceUri.of("http://x.example/"));

    // Prefixes and URIs the random walks choose from.
    static final String[] PREFIXES = {"", "a", "b", "c", "aa", "p", "q", "Z", "ä", "xml", "x", "xmlns"};
    static final NamespaceUri[] URIS = {
        NamespaceUri.NULL, NamespaceUri.of("http://a.example/"), NamespaceUri.of("http://b.example/"),
        NamespaceUri.of("http://c.example/"), NamespaceUri.XML, NamespaceUri.SCHEMA, NamespaceUri.SAXON};
    static final String[] LOCALS = {"a", "b", "id", "lang", "string", "space", "été", "x-y", "base"};

    // A 64-bit linear congruential generator (Knuth's MMIX constants); the C# test has the same.
    static long state = 20261205L;

    static int next(int n) {
        state = state * 6364136223846793005L + 1442695040888963407L;
        return (int) ((state >>> 33) % n);
    }

    public static void main(String[] args) throws Exception {
        BuiltInAtomicType.STRING.getName(); // registers the built-in types
        List<String> inputs = new ArrayList<>();
        for (String line : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (line.startsWith("#") || line.isEmpty()) {
                continue;
            }
            inputs.add(line.replace("\\t", "\t").replace("\\s", " "));
        }
        NamePool pool = new NamePool();
        for (int i = 0; i < inputs.size(); i++) {
            strings("[" + i + "] ", inputs.get(i), pool);
        }
        names(pool);
        prefixPool();
        namespaceMaps();
        attributeMaps(pool);
        System.out.print(out);
    }

    // ---- Strings: QNameParser, Clark names and EQNames, and the name pool

    static void strings(String p, String s, NamePool pool) {
        QNameParser plain = new QNameParser(RESOLVER);
        QNameParser eq31 = plain.withAcceptEQName(true, 31);
        QNameParser eq40 = plain.withAcceptEQName(true, 40);
        QNameParser codes = eq40.withErrorOnBadSyntax("FOCA0002").withErrorOnUnresolvedPrefix("FONS0004");
        QNameParser unescaping = eq31.withUnescaper(new XQueryParser.Unescaper(IntPredicateLambda.of(c -> true)));
        line(p + "parse", () -> show(plain.parse(s, DEFAULT_NS)));
        line(p + "parse no default", () -> show(plain.parse(s, NamespaceUri.NULL)));
        line(p + "parse eq31", () -> show(eq31.parse(s, DEFAULT_NS)));
        line(p + "parse eq40", () -> show(eq40.parse(s, DEFAULT_NS)));
        line(p + "parse codes", () -> show(codes.parse(s, DEFAULT_NS)));
        line(p + "parse unescaping", () -> show(unescaping.parse(s, DEFAULT_NS)));
        line(p + "fromClarkName", () -> show(FingerprintedQName.fromClarkName(s)));
        line(p + "fromEQName", () -> show(FingerprintedQName.fromEQName(s)));
        line(p + "allocateClarkName", () -> {
            int fp = pool.allocateClarkName(s);
            return fp + " clark=" + quote(pool.getClarkName(fp)) + " eq=" + quote(pool.getEQName(fp))
                    + " display=" + quote(pool.getDisplayName(fp)) + " local=" + quote(pool.getLocalName(fp))
                    + " uri=" + quote(pool.getURI(fp).toString())
                    + " again=" + pool.allocateClarkName(s)
                    + " lookup=" + pool.getFingerprint(pool.getURI(fp), pool.getLocalName(fp))
                    + " prefixed=" + NamePool.isPrefixed(fp) + "," + NamePool.isPrefixed(fp | (3 << 20));
        });
        line(p + "lookup unallocated", () -> "" + pool.getFingerprint(NamespaceUri.of("http://unallocated.example/"), s));
    }

    // ---- Node names

    static void names(NamePool pool) {
        String[][] triples = {
            {"", "", "a"}, {"", "", "id"}, {"p", "http://a.example/", "a"}, {"q", "http://a.example/", "a"},
            {"", "http://a.example/", "a"}, {"xml", "http://www.w3.org/XML/1998/namespace", "id"},
            {"xml", "http://www.w3.org/XML/1998/namespace", "lang"}, {"xs", "http://www.w3.org/2001/XMLSchema", "string"},
            {"", "http://www.w3.org/2001/XMLSchema", "string"}, {"saxon", "http://saxon.sf.net/", "line-number"},
            {"", "", "été"}, {"p", "http://b.example/", "id"}};
        NamePool other = new NamePool();
        other.allocateClarkName("{http://other.example/}filler");
        List<String> labels = new ArrayList<>();
        List<NodeName> names = new ArrayList<>();
        for (int i = 0; i < triples.length; i++) {
            String prefix = triples[i][0];
            NamespaceUri uri = NamespaceUri.of(triples[i][1]);
            String local = triples[i][2];
            labels.add(i + " plain");
            names.add(new FingerprintedQName(prefix, uri, local));
            labels.add(i + " pooled");
            names.add(new FingerprintedQName(prefix, uri, local, pool));
            labels.add(i + " sqname-pooled");
            names.add(new FingerprintedQName(new StructuredQName(prefix, uri, local), pool));
            labels.add(i + " coded");
            names.add(new CodedName(pool.allocateFingerprint(uri, local), prefix, pool));
            labels.add(i + " coded-other");
            names.add(new CodedName(other.allocateFingerprint(uri, local), prefix, other));
            if (uri.isEmpty()) {
                labels.add(i + " nons");
                names.add(new NoNamespaceName(local));
                labels.add(i + " nons-coded");
                names.add(new NoNamespaceName(local, pool.allocateFingerprint(uri, local)));
            }
        }
        NamespaceUri[] testUris = {NamespaceUri.NULL, NamespaceUri.of("http://a.example/"), NamespaceUri.XML, NamespaceUri.SCHEMA};
        for (int i = 0; i < names.size(); i++) {
            NodeName n = names.get(i);
            String p = "name " + labels.get(i) + " ";
            line(p + "parts", () -> quote(n.getPrefix()) + " " + quote(n.getNamespaceUri().toString()) + " "
                    + quote(n.getURI()) + " " + quote(n.getLocalPart()) + " " + quote(n.getDisplayName()) + " " + quote(n.toString()));
            line(p + "structured", () -> show(n.getStructuredQName()));
            line(p + "binding", () -> n.getNamespaceBinding().toString() + " xml=" + n.getNamespaceBinding().isXmlNamespace()
                    + " undecl=" + n.getNamespaceBinding().isDefaultUndeclaration());
            line(p + "hasURI", () -> {
                StringBuilder sb = new StringBuilder();
                for (NamespaceUri u : testUris) {
                    sb.append(n.hasURI(u) ? 'T' : 'F');
                }
                return sb.toString();
            });
            line(p + "fingerprint", () -> n.hasFingerprint() + " " + n.getFingerprint());
        }
        // Obtaining fingerprints: done on copies, so the comparisons below see the names as made.
        for (int i = 0; i < triples.length; i++) {
            NamespaceUri uri = NamespaceUri.of(triples[i][1]);
            NodeName f = new FingerprintedQName(triples[i][0], uri, triples[i][2]);
            line("obtain " + i, () -> {
                int a = f.obtainFingerprint(pool);
                return a + " " + f.hasFingerprint() + " " + f.getFingerprint() + " " + f.obtainFingerprint(other);
            });
            if (uri.isEmpty()) {
                NodeName nn = new NoNamespaceName(triples[i][2]);
                line("obtain nons " + i, () -> {
                    int a = nn.obtainFingerprint(pool);
                    return a + " " + nn.hasFingerprint() + " " + nn.getFingerprint() + " " + nn.obtainFingerprint(other);
                });
            }
        }
        for (int i = 0; i < names.size(); i++) {
            StringBuilder eq = new StringBuilder();
            StringBuilder id = new StringBuilder();
            boolean hashOk = true;
            boolean idHashOk = true;
            for (int j = 0; j < names.size(); j++) {
                NodeName a = names.get(i);
                NodeName b = names.get(j);
                boolean e = a.equals(b);
                boolean d = a.isIdentical(b);
                eq.append(e ? 'T' : 'F');
                id.append(d ? 'T' : 'F');
                if (e && b.equals(a) && a.hashCode() != b.hashCode()) {
                    hashOk = false;
                }
                if (d && b.isIdentical(a) && a.identityHashCode() != b.identityHashCode()) {
                    idHashOk = false;
                }
            }
            boolean h = hashOk;
            boolean ih = idHashOk;
            line("equals " + labels.get(i), eq::toString);
            line("identical " + labels.get(i), id::toString);
            line("hashes " + labels.get(i), () -> h + " " + ih);
        }
        line("xml:id name", () -> StandardNames.XML_ID_NAME.getDisplayName() + " " + StandardNames.XML_ID_NAME.getFingerprint());
        line("suggest", () -> {
            NamePool sp = new NamePool();
            String before = sp.suggestPrefixForURI(NamespaceUri.of("http://a.example/")) + " " + sp.suggestPrefixForURI(NamespaceUri.XML);
            sp.suggestPrefix("a", NamespaceUri.of("http://a.example/"));
            sp.suggestPrefix("b", NamespaceUri.of("http://a.example/"));
            return before + " " + sp.suggestPrefixForURI(NamespaceUri.of("http://a.example/"));
        });
        line("unallocated", () -> {
            NamePool sp = new NamePool();
            return sp.getUnprefixedQName(5000) + " " + sp.getStructuredQName(1024) + " " + show(sp.getUnprefixedQName(0x300000 | StandardNames.XML_ID));
        });
        line("many names", () -> {
            NamePool sp = new NamePool();
            int last = 0;
            for (int i = 0; i < 5000; i++) {
                last = sp.allocateFingerprint(NamespaceUri.of("http://many.example/"), "n" + i);
            }
            return last + " " + sp.getLocalName(last) + " " + sp.getLocalName(1024) + " " + sp.getLocalName(3071)
                    + " " + sp.getFingerprint(NamespaceUri.of("http://many.example/"), "n2047");
        });
    }

    // ---- Prefix pool

    static void prefixPool() {
        PrefixPool pp = new PrefixPool();
        String[] prefixes = {"", "a", "b", "a", "c", "d", "e", "f", "g", "h", "b", "i", "j", "", "k", "a", "l"};
        StringBuilder codes = new StringBuilder();
        for (String s : prefixes) {
            codes.append(pp.obtainPrefixCode(s)).append(' ');
        }
        line("prefix codes", codes::toString);
        for (int i = -1; i < 16; i++) {
            int c = i;
            line("prefix " + i, () -> quote(pp.getPrefix(c)));
        }
        pp.condense();
        line("prefix after condense", () -> quote(pp.getPrefix(3)) + " " + pp.obtainPrefixCode("c") + " " + pp.obtainPrefixCode("m")
                + " " + quote(pp.getPrefix(13)));
        line("prefix limit", () -> {
            PrefixPool big = new PrefixPool();
            for (int i = 0; i < 3000; i++) {
                try {
                    big.obtainPrefixCode("p" + i);
                } catch (IllegalStateException e) {
                    return "limit at " + i + " " + big.getPrefix(2046) + " " + big.obtainPrefixCode("p5");
                }
            }
            return "no limit";
        });
    }

    // ---- Namespace maps

    static NamespaceUri uri() {
        return URIS[next(URIS.length)];
    }

    static String prefix() {
        return PREFIXES[next(PREFIXES.length)];
    }

    static void namespaceMaps() {
        line("standard", () -> show(NamespaceMap.STANDARD_QUERY_NAMESPACES));
        line("standard lookups", () -> NamespaceMap.STANDARD_QUERY_NAMESPACES.getURIForPrefix("fn", true) + " "
                + NamespaceMap.STANDARD_QUERY_NAMESPACES.getURIForPrefix("xq", false) + " "
                + NamespaceMap.STANDARD_QUERY_NAMESPACES.getURIForPrefix("", true) + " "
                + NamespaceMap.STANDARD_QUERY_NAMESPACES.getURIForPrefix("nope", true));
        line("empty", () -> show(NamespaceMap.emptyMap()) + " | " + show(NamespaceDeltaMap.emptyMap()));
        NamespaceMap m = NamespaceMap.emptyMap();
        NamespaceDeltaMap d = NamespaceDeltaMap.emptyMap();
        for (int step = 0; step < 4000; step++) {
            String p = "ns " + step + " ";
            int op = next(14);
            NamespaceMap before = m;
            switch (op) {
                case 0, 1, 2 -> {
                    String pr = prefix();
                    NamespaceUri u = uri();
                    String name = op == 0 ? "put" : op == 1 ? "remove" : "bind";
                    try {
                        m = op == 0 ? m.put(pr, u) : op == 1 ? m.remove(pr) : m.bind(pr, u);
                        line(p + name + " " + quote(pr) + " " + u, () -> "");
                    } catch (Exception e) {
                        line(p + name + " " + quote(pr) + " " + u, () -> "EXC");
                    }
                }
                case 3, 4 -> {
                    String pr = prefix();
                    NamespaceUri u = uri();
                    try {
                        d = op == 3 ? d.put(pr, u) : d.remove(pr);
                        line(p + (op == 3 ? "delta put " : "delta remove ") + quote(pr) + " " + u, () -> "");
                    } catch (Exception e) {
                        line(p + (op == 3 ? "delta put " : "delta remove ") + quote(pr) + " " + u, () -> "EXC");
                    }
                    NamespaceDeltaMap dd = d;
                    line(p + "delta", () -> show(dd));
                    continue;
                }
                case 5 -> {
                    NamespaceDeltaMap dd = d;
                    NamespaceMap mm = m;
                    line(p + "applyDifferences", () -> {
                        NamespaceMap r = mm.applyDifferences(dd);
                        return show(r) + same(r, mm);
                    });
                }
                case 6 -> {
                    NamespaceMap other;
                    if (next(2) == 0) {
                        other = d;
                    } else {
                        String pr = prefix();
                        NamespaceUri u = uri();
                        try {
                            other = NamespaceMap.of(pr, u);
                        } catch (Exception e) {
                            line(p + "of " + quote(pr) + " " + u, () -> "EXC");
                            continue;
                        }
                    }
                    NamespaceMap mm = m;
                    line(p + "putAll " + show(other), () -> {
                        NamespaceMap r = mm.putAll(other);
                        return show(r) + same(r, mm) + (r == other ? " (other)" : "");
                    });
                }
                case 7 -> {
                    NamespaceMap other = next(2) == 0 ? d : randomMap();
                    boolean undecl = next(2) == 0;
                    NamespaceMap mm = m;
                    line(p + "getDifferences " + undecl + " " + show(other), () -> Arrays.toString(mm.getDifferences(other, undecl))
                            + " | " + Arrays.toString(other.getDifferences(mm, undecl)));
                }
                case 8 -> {
                    String pr = prefix();
                    NamespaceMap mm = m;
                    line(p + "lookup " + quote(pr), () -> mm.getURIForPrefix(pr, true) + " " + mm.getURIForPrefix(pr, false)
                            + " " + mm.getNamespaceUri(pr) + " " + mm.getDefaultNamespace());
                }
                case 9 -> {
                    NamespaceMap r = randomMap();
                    m = r;
                    line(p + "new", () -> "");
                }
                case 10 -> {
                    NamespaceBindingSet set = next(2) == 0 ? d : new NamespaceBinding(prefix(), uri());
                    NamespaceMap mm = m;
                    line(p + "addAll " + (set instanceof NamespaceBinding ? set.toString() : show((NamespaceMap) set)), () -> {
                        NamespaceMap r = mm.addAll(set);
                        return show(r) + same(r, mm);
                    });
                }
                case 11 -> {
                    NamespaceDeltaMap dd = d;
                    line(p + "delta withoutUndeclarations", () -> {
                        NamespaceMap r = dd.withoutUndeclarations();
                        return show(r) + same(r, dd);
                    });
                }
                case 12 -> {
                    NamespaceMap mm = m;
                    NamespaceMap other = next(2) == 0 ? randomMap() : NamespaceMap.emptyMap().putAll(mm);
                    line(p + "equals " + show(other), () -> mm.equals(other) + " " + other.equals(mm)
                            + " " + (!mm.equals(other) || mm.hashCode() == other.hashCode()));
                }
                default -> {
                    NamespaceDeltaMap dd = d;
                    String pr = prefix();
                    line(p + "delta lookup " + quote(pr), () -> dd.getURIForPrefix(pr, true) + " " + dd.getNamespaceUri(pr)
                            + " " + dd.allowsNamespaceUndeclarations());
                }
            }
            NamespaceMap mm = m;
            line(p + "map", () -> show(mm) + same(mm, before));
            if (m.size() > 8 && next(3) == 0) {
                m = NamespaceMap.emptyMap();
            }
            if (d.size() > 6 && next(3) == 0) {
                d = NamespaceDeltaMap.emptyMap();
            }
        }
    }

    // A map from distinct prefixes (not "xml") bound to URIs (not the XML namespace).
    static NamespaceMap randomMap() {
        int n = next(6);
        List<NamespaceBinding> list = new ArrayList<>();
        Set<String> used = new HashSet<>();
        for (int i = 0; i < n; i++) {
            String pr = prefix();
            NamespaceUri u = uri();
            if (pr.equals("xml") || u == NamespaceUri.XML || !used.add(pr)) {
                continue;
            }
            list.add(new NamespaceBinding(pr, u));
        }
        return new NamespaceMap(list);
    }

    static String same(Object a, Object b) {
        return a == b ? " (same)" : "";
    }

    static String show(NamespaceMap m) {
        List<String> prefixes = new ArrayList<>();
        m.iteratePrefixes().forEachRemaining(prefixes::add);
        StringBuilder bindings = new StringBuilder();
        for (NamespaceBinding b : m) {
            bindings.append(b).append(';');
        }
        return m.getClass().getSimpleName() + " {" + m + "} size=" + m.size() + " empty=" + m.isEmpty()
                + " default=" + m.getDefaultNamespace() + " prefixes=" + prefixes + " arrays="
                + Arrays.toString(m.getPrefixArray()) + Arrays.toString(m.getURIsAsArray())
                + " bindings=" + bindings + " " + Arrays.toString(m.getNamespaceBindings());
    }

    // ---- Attribute maps

    static final SimpleType[] TYPES = {BuiltInAtomicType.UNTYPED_ATOMIC, BuiltInAtomicType.STRING, BuiltInAtomicType.ID};

    static NodeName randomName(NamePool pool) {
        String local = LOCALS[next(LOCALS.length)];
        int k = next(10);
        return switch (k) {
            case 0, 1, 2 -> new NoNamespaceName(local);
            case 3 -> new FingerprintedQName("xml", NamespaceUri.XML, local);
            case 4 -> new CodedName(pool.allocateFingerprint(NamespaceUri.of("http://a.example/"), local), "a", pool);
            case 5 -> new FingerprintedQName("b", NamespaceUri.of("http://a.example/"), local, pool);
            default -> new FingerprintedQName("", NamespaceUri.NULL, local);
        };
    }

    static AttributeInfo randomAttribute(NamePool pool) {
        NodeName name = randomName(pool);
        int props = next(4) == 0 ? ReceiverOption.IS_ID : ReceiverOption.NONE;
        return new AttributeInfo(name, TYPES[next(TYPES.length)], "v" + next(100), Loc.NONE, props);
    }

    static void attributeMaps(NamePool pool) {
        line("empty attributes", () -> show(EmptyAttributeMap.getInstance()));
        AttributeMap m = EmptyAttributeMap.INSTANCE;
        for (int step = 0; step < 3000; step++) {
            String p = "att " + step + " ";
            int op = next(12);
            AttributeMap before = m;
            switch (op) {
                case 0, 1 -> {
                    AttributeInfo a = randomAttribute(pool);
                    AttributeMap mm = m;
                    try {
                        m = m.put(a);
                        line(p + "put " + showAtt(a), () -> "");
                    } catch (Exception e) {
                        line(p + "put " + showAtt(a), () -> "EXC");
                    }
                }
                case 2 -> {
                    NodeName n = randomName(pool);
                    m = m.remove(n);
                    line(p + "remove " + n.getDisplayName(), () -> "");
                }
                case 3 -> {
                    int n = next(13);
                    List<AttributeInfo> list = new ArrayList<>();
                    for (int i = 0; i < n; i++) {
                        list.add(randomAttribute(pool));
                    }
                    try {
                        m = SequenceTool.attributeMapFromList(list);
                        line(p + "fromList " + n, () -> "");
                    } catch (Exception e) {
                        line(p + "fromList " + n, () -> "EXC");
                    }
                }
                case 4 -> {
                    NodeName n = randomName(pool);
                    AttributeMap mm = m;
                    line(p + "get " + n.getDisplayName(), () -> showAtt(mm.get(n)) + " " + showAtt(mm.get(n.getNamespaceUri(), n.getLocalPart()))
                            + " " + mm.getValue(n.getNamespaceUri(), n.getLocalPart()) + " " + mm.getValue(n.getLocalPart()));
                }
                case 5 -> {
                    NodeName n = randomName(pool);
                    int fp = n.obtainFingerprint(pool);
                    AttributeMap mm = m;
                    line(p + "getByFingerprint " + n.getDisplayName(), () -> showAtt(mm.getByFingerprint(fp, pool)));
                }
                case 6 -> {
                    AttributeMap mm = m;
                    m = m.apply(a -> new AttributeInfo(a.getNodeName(), a.getType(), a.getValue() + "!", a.getLocation(), a.getProperties()));
                    line(p + "apply", () -> "");
                }
                case 7 -> {
                    AttributeMap mm = m;
                    line(p + "items", () -> {
                        StringBuilder sb = new StringBuilder();
                        for (int i = -1; i <= mm.size(); i++) {
                            int c = i;
                            try {
                                sb.append(showAtt(mm.itemAt(c))).append(';');
                            } catch (Exception e) {
                                sb.append("EXC;");
                            }
                        }
                        return sb.toString();
                    });
                }
                case 8 -> {
                    AttributeMap mm = m;
                    line(p + "ids", () -> {
                        StringBuilder sb = new StringBuilder();
                        for (AttributeInfo a : mm) {
                            sb.append(a.isId() ? 'T' : 'F');
                        }
                        return sb.toString();
                    });
                }
                case 9 -> {
                    AttributeMap mm = m;
                    line(p + "asList", () -> {
                        List<AttributeInfo> list = mm.asList();
                        StringBuilder sb = new StringBuilder();
                        for (AttributeInfo a : list) {
                            sb.append(showAtt(a)).append(';');
                        }
                        return sb.toString();
                    });
                }
                case 10 -> {
                    AttributeMap mm = m;
                    line(p + "verify", () -> {
                        mm.verify();
                        return "ok";
                    });
                }
                default -> {
                    if (m.size() > 0) {
                        AttributeInfo first = m.itemAt(0);
                        NodeName renamed = randomName(pool);
                        line(p + "withNodeName", () -> showAtt(first.withNodeName(renamed)) + " "
                                + (SingletonAttributeMap.of(first) == first) + " " + showAtt(new AttributeInfo.Deleted(first)));
                    }
                }
            }
            AttributeMap mm = m;
            line(p + "map", () -> show(mm) + same(mm, before));
            if (m.size() > 14) {
                m = EmptyAttributeMap.INSTANCE;
            }
        }
    }

    static String show(AttributeMap m) {
        StringBuilder sb = new StringBuilder(m.getClass().getSimpleName()).append(' ').append(m.size()).append(" [");
        for (AttributeInfo a : m) {
            sb.append(showAtt(a)).append(';');
        }
        return sb.append(']').toString();
    }

    static String showAtt(AttributeInfo a) {
        if (a == null) {
            return "null";
        }
        return a.getNodeName().getDisplayName() + "{" + a.getNodeName().getURI() + "}=" + quote(a.getValue())
                + "/" + a.getType().getName() + "/" + a.getProperties() + "/" + a.getXdmStringValue().getStringValue()
                + "/" + Loc.isUnknown(a.getLocation());
    }

    // ---- Formatting

    static String show(StructuredQName q) {
        if (q == null) {
            return "null";
        }
        return quote(q.getPrefix()) + "|" + quote(q.getNamespaceUri().toString()) + "|" + quote(q.getLocalPart());
    }

    static String show(NodeName n) {
        return show(n.getStructuredQName()) + " fp=" + n.getFingerprint();
    }

    static String quote(String s) {
        if (s == null) {
            return "null";
        }
        StringBuilder sb = new StringBuilder("\"");
        for (int i = 0; i < s.length(); ) {
            int c = s.codePointAt(i);
            if (c < 0x20 || c > 0x7e || c == '"' || c == '\\') {
                sb.append("\\u{").append(Integer.toHexString(c)).append('}');
            } else {
                sb.append((char) c);
            }
            i += Character.charCount(c);
        }
        return sb.append('"').toString();
    }

    static void line(String op, Op f) {
        String r;
        try {
            r = f.get();
        } catch (XPathException e) {
            r = "XPE " + (e.getErrorCodeQName() == null ? "none" : e.getErrorCodeQName().getLocalPart());
        } catch (Exception | AssertionError e) {
            r = "EXC";
        }
        out.append(ascii(op)).append('\t').append(ascii(r)).append('\n');
    }

    // Escapes control characters and anything outside ASCII, so the output is the same bytes everywhere.
    static String ascii(String s) {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.length(); ) {
            int c = s.codePointAt(i);
            if (c < 0x20 || c > 0x7e) {
                sb.append("\\u{").append(Integer.toHexString(c)).append('}');
            } else {
                sb.append((char) c);
            }
            i += Character.charCount(c);
        }
        return sb.toString();
    }
}
