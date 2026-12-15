// New in the port: not a port of a Saxon file. It runs the JDK's own java.text.Normalizer and
// java.text.RuleBasedCollator, and Saxon-HE's collations built on them, on the inputs in
// tests/Saxon.Tests/JavaText/JavaTextReference.inputs.txt and prints what they answer, one
// "operation<TAB>result" line each. tests/Saxon.Tests/JavaText/JavaTextReferenceTests.cs runs
// the same operations on the port's stand-ins (src/Saxon/JavaText) and checks they answer the
// same. CI's Java job runs this and fails if the committed JavaTextReference.expected.txt
// differs from what the Java says.
//
// Run (from the repository root, after building the Java reference; JDK 21, as CI uses):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/JavaTextReference.java \
//       tests/Saxon.Tests/JavaText/JavaTextReference.inputs.txt > tests/Saxon.Tests/JavaText/JavaTextReference.expected.txt
//
// Keep it in step with JavaTextReferenceTests.cs: same operations, same order, same formatting.
//
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.expr.sort.AtomicMatchKey;
import net.sf.saxon.expr.sort.SimpleCollation;
import net.sf.saxon.lib.StringCollator;
import net.sf.saxon.lib.SubstringMatcher;
import net.sf.saxon.str.StringView;
import net.sf.saxon.str.UnicodeString;
import net.sf.saxon.trans.XPathException;

import java.io.PrintStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.text.Collator;
import java.text.Normalizer;
import java.text.ParseException;
import java.text.RuleBasedCollator;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

public class JavaTextReference {

    private static final StringBuilder out = new StringBuilder();
    private static final List<String> strings = new ArrayList<>();
    private static final List<String> needles = new ArrayList<>();

    // Strength and decomposition, as java.text.Collator numbers them.
    private static final int[][] MODES = {{2, 0}, {0, 0}, {1, 0}, {3, 0}, {2, 1}, {3, 1}, {1, 2}, {3, 2}};

    public static void main(String[] args) throws Exception {
        List<String[]> locales = new ArrayList<>();
        List<String> rules = new ArrayList<>();
        List<String> uris = new ArrayList<>();
        for (String line : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            String rest = line.length() > 2 ? line.substring(2) : "";
            switch (line.charAt(0)) {
                case 's' -> strings.add(unescape(rest));
                case 'n' -> needles.add(unescape(rest));
                case 'l' -> locales.add(rest.split(" "));
                case 'r' -> rules.add(unescape(rest));
                case 'u' -> uris.add(rest);
                default -> throw new IllegalArgumentException(line);
            }
        }
        normalization();
        for (String[] l : locales) {
            String language = l[0].equals("-") ? "" : l[0];
            String country = l[1].equals("-") ? "" : l[1];
            RuleBasedCollator c = (RuleBasedCollator) Collator.getInstance(new Locale(language, country));
            emit("locale", l[0] + " " + l[1] + " " + c.getStrength() + " " + c.getDecomposition() + " " + hex(hash(c.getRules())));
            for (int[] mode : MODES) {
                c.setStrength(mode[0]);
                c.setDecomposition(mode[1]);
                collator("l " + l[0] + " " + l[1] + " " + mode[0] + " " + mode[1], c, mode[0] == 2 && mode[1] == 0);
            }
        }
        for (int i = 0; i < rules.size(); i++) {
            RuleBasedCollator c;
            try {
                c = new RuleBasedCollator(rules.get(i));
            } catch (ParseException e) {
                emit("rules " + i, "ERR " + e.getMessage());
                continue;
            } catch (RuntimeException e) {
                emit("rules " + i, "ERR (not a ParseException)");
                continue;
            }
            emit("rules " + i, c.getStrength() + " " + c.getDecomposition());
            collator("r " + i + " 2 1", c, true);
            c.setStrength(Collator.IDENTICAL);
            c.setDecomposition(Collator.NO_DECOMPOSITION);
            collator("r " + i + " 3 0", c, false);
        }
        Configuration config = new Configuration();
        for (String uri : uris) {
            saxon(config, uri);
        }
        PrintStream stdout = new PrintStream(System.out, false, StandardCharsets.UTF_8);
        stdout.print(out);
        stdout.flush();
    }

    private static void emit(String operation, String result) {
        out.append(operation).append('\t').append(result).append('\n');
    }

    private static String unescape(String s) {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.length(); i++) {
            if (s.charAt(i) == '\\') {
                sb.append((char) Integer.parseInt(s.substring(i + 2, i + 6), 16));
                i += 5;
            } else {
                sb.append(s.charAt(i));
            }
        }
        return sb.toString();
    }

    private static String escape(String s) {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            if (c > 0x20 && c < 0x7f && c != '\\') {
                sb.append(c);
            } else {
                sb.append(String.format("\\u%04X", (int) c));
            }
        }
        return sb.toString();
    }

    // FNV-1a, 64 bits.
    private static long hash(long h, int b) {
        return (h ^ (b & 0xff)) * 0x100000001b3L;
    }

    private static final long SEED = 0xcbf29ce484222325L;

    private static long hash(long h, String s) {
        for (int i = 0; i < s.length(); i++) {
            h = hash(h, s.charAt(i) >> 8);
            h = hash(h, s.charAt(i));
        }
        return hash(h, 0xff);
    }

    private static long hash(String s) {
        return hash(SEED, s);
    }

    private static long hash(long h, byte[] bytes) {
        for (byte b : bytes) {
            h = hash(h, b);
        }
        return hash(h, 0xff);
    }

    private static String hex(long h) {
        return String.format("%016x", h);
    }

    private static char sign(int c) {
        return c < 0 ? '<' : c > 0 ? '>' : '=';
    }

    // ---- java.text.Normalizer ----------------------------------------------------------------

    private static final Normalizer.Form[] FORMS = {
            Normalizer.Form.NFC, Normalizer.Form.NFD, Normalizer.Form.NFKC, Normalizer.Form.NFKD};

    private static void normalization() {
        for (int i = 0; i < strings.size(); i++) {
            StringBuilder sb = new StringBuilder();
            for (Normalizer.Form form : FORMS) {
                sb.append(sb.length() == 0 ? "" : " ").append(escape(Normalizer.normalize(strings.get(i), form)));
            }
            emit("normalize " + i, sb.toString());
        }
        // Every code point of planes 0 to 2 and 14, 256 to a line: alone, and among combining
        // marks. (The other planes have no characters that normalization changes.)
        for (int block = 0; block < 0xe10; block++) {
            if (block == 0x300) {
                block = 0xe00;
            }
            StringBuilder sb = new StringBuilder();
            for (Normalizer.Form form : FORMS) {
                long alone = SEED;
                long among = SEED;
                for (int c = block << 8; c < (block + 1) << 8; c++) {
                    String s = new String(Character.toChars(c));
                    alone = hash(alone, Normalizer.normalize(s, form));
                    among = hash(among, Normalizer.normalize("ạ" + s + "̧́" + s + "ᆨ", form));
                }
                sb.append(sb.length() == 0 ? "" : " ").append(hex(alone)).append(' ').append(hex(among));
            }
            emit("block " + Integer.toHexString(block), sb.toString());
        }
    }

    // ---- java.text.RuleBasedCollator ---------------------------------------------------------

    private static void collator(String name, RuleBasedCollator c, boolean eachKey) {
        int n = strings.size();
        StringBuilder next = new StringBuilder();
        StringBuilder far = new StringBuilder();
        long keys = SEED;
        for (int i = 0; i < n; i++) {
            String s = strings.get(i);
            next.append(sign(c.compare(s, strings.get((i + 1) % n))));
            far.append(sign(c.compare(s, strings.get((i + 37) % n))));
            byte[] key = c.getCollationKey(s).toByteArray();
            keys = hash(keys, key);
            if (eachKey && i % 16 == 0) {
                emit("key " + name + " " + i, hex(hash(SEED, key)));
            }
        }
        emit("compare " + name, next + " " + far);
        emit("keys " + name, hex(keys));
    }

    // ---- Saxon's collations ------------------------------------------------------------------

    private static boolean hasSurrogate(String s) {
        for (int i = 0; i < s.length(); i++) {
            if (Character.isSurrogate(s.charAt(i))) {
                return true;
            }
        }
        return false;
    }

    private static boolean wellFormed(String s) {
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            if (Character.isHighSurrogate(c) && i + 1 < s.length() && Character.isLowSurrogate(s.charAt(i + 1))) {
                i++;
            } else if (Character.isSurrogate(c)) {
                return false;
            }
        }
        return true;
    }

    private static void saxon(Configuration config, String uri) {
        StringCollator collator;
        try {
            collator = config.getCollation(uri);
        } catch (XPathException e) {
            emit("uri " + uri, "ERR " + (e.getErrorCodeQName() == null ? "-" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage());
            return;
        }
        if (collator == null) {
            emit("uri " + uri, "null");
            return;
        }
        StringCollator matcher = collator;
        if (matcher instanceof SimpleCollation) {
            matcher = ((SimpleCollation) matcher).getSubstringMatcher();
        }
        emit("uri " + uri, matcher instanceof SubstringMatcher ? "matcher" : "no matcher");
        // Saxon's strings are code points: the strings with unpaired surrogates are left out.
        List<String> strings = new ArrayList<>();
        for (String s : JavaTextReference.strings) {
            if (wellFormed(s)) {
                strings.add(s);
            }
        }
        int n = strings.size();
        StringBuilder next = new StringBuilder();
        StringBuilder far = new StringBuilder();
        long keys = SEED;
        for (int i = 0; i < n; i++) {
            UnicodeString s = StringView.of(strings.get(i));
            next.append(sign(collator.compareStrings(s, StringView.of(strings.get((i + 1) % n)))));
            far.append(collator.comparesEqual(s, StringView.of(strings.get((i + 37) % n))) ? '=' : '!');
            AtomicMatchKey key = collator.getCollationKey(s);
            keys = hash(keys, key.asAtomic().getUnicodeStringValue().toString());
        }
        emit("compare " + uri, next + " " + far);
        emit("keys " + uri, hex(keys));
        // With decomposition (which a collation from rules has unless it says otherwise),
        // Saxon's substring matching can loop for ever (SAXON-BUGS.md), so it's left out for
        // those collations.
        boolean decomposes = uri.contains("normalization=yes") || uri.contains("decomposition=standard")
                || uri.contains("decomposition=full") || (uri.contains("rules=") && !uri.contains("decomposition=none"));
        if (!(matcher instanceof SubstringMatcher) || decomposes) {
            return;
        }
        SubstringMatcher m = (SubstringMatcher) matcher;
        for (int i = 0; i < n; i += 9) {
            String h = strings.get(i);
            UnicodeString s = StringView.of(h);
            StringBuilder sb = new StringBuilder();
            for (String needle : needles) {
                UnicodeString t = StringView.of(needle);
                int flags = (m.contains(s, t) ? 1 : 0) + (m.startsWith(s, t) ? 2 : 0) + (m.endsWith(s, t) ? 4 : 0);
                sb.append(sb.length() == 0 ? "" : " ").append(flags);
                // Saxon cuts the string at a UTF-16 offset as if it were a code point offset
                // (SAXON-BUGS.md), so these are compared only where the two are the same.
                if (!hasSurrogate(h)) {
                    sb.append(':').append(m.substringBefore(s, t).length()).append(':').append(m.substringAfter(s, t).length());
                }
            }
            emit("match " + i + " " + uri, sb.toString());
        }
    }
}
