// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java net.sf.saxon.str
// classes on the inputs in tests/Saxon.Tests/Str/StrReference.inputs.txt and prints what they
// answer, one "operation<TAB>result" line each. tests/Saxon.Tests/Str/StrReferenceTests.cs
// runs the same operations on the C# port and checks it answers the same. CI's Java job runs
// this and fails if the committed StrReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/StrReference.java \
//       tests/Saxon.Tests/Str/StrReference.inputs.txt > tests/Saxon.Tests/Str/StrReference.expected.txt
//
// Keep it in step with StrReferenceTests.cs: same operations, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.str.*;
import net.sf.saxon.z.IntIterator;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Base64;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Supplier;

public class StrReference {

    private static final StringBuilder out = new StringBuilder();

    public static void main(String[] args) throws Exception {
        List<int[]> inputs = new ArrayList<>();
        for (String line : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (line.startsWith("#")) {
                continue;
            }
            inputs.add(parse(line));
        }

        for (int i = 0; i < inputs.size(); i++) {
            int[] cps = inputs.get(i);
            for (String rep : reps(cps).keySet()) {
                describe("[" + i + "] " + rep, cps, () -> reps(cps).get(rep));
            }
            strings("[" + i + "]", cps);
        }

        for (int i = 0; i < inputs.size(); i++) {
            for (int j = 0; j < inputs.size(); j++) {
                int[] a = inputs.get(i);
                int[] b = inputs.get(j);
                for (String rep : reps(a).keySet()) {
                    String p = "[" + i + "] " + rep + " vs [" + j + "] ";
                    if (reps(b).containsKey(rep)) {
                        pair(p + rep, () -> reps(a).get(rep), () -> reps(b).get(rep));
                    }
                    pair(p + "Twine24", () -> reps(a).get(rep), () -> new Twine24(b));
                }
            }
        }

        others(inputs);
        System.out.print(out);
    }

    // Each way of making a UnicodeString of the given code points, by name.
    static Map<String, UnicodeString> reps(int[] cps) {
        Map<String, UnicodeString> m = new LinkedHashMap<>();
        String s = javaString(cps);
        int max = 0;
        for (int cp : cps) {
            max = Math.max(max, cp);
        }
        m.put("StringView.of", StringView.of(s));
        m.put("StringView.tidy", StringView.tidy(s));
        m.put("Twine24", new Twine24(cps));
        if (max <= 255) {
            byte[] bytes = new byte[cps.length];
            for (int k = 0; k < cps.length; k++) {
                bytes[k] = (byte) cps[k];
            }
            m.put("Twine8", new Twine8(bytes));
            m.put("Latin1", Latin1.of(s));
        }
        if (max <= 0xFFFF) {
            char[] chars = s.toCharArray();
            m.put("Twine16", new Twine16(chars, 0, chars.length));
            m.put("BMPString", BMPString.of(s));
        }
        ZenoString z = ZenoString.EMPTY;
        for (int cp : cps) {
            z = z.concat(new UnicodeChar(cp));
        }
        m.put("ZenoString", z);
        m.put("UnicodeBuilder", new UnicodeBuilder().append(s).toUnicodeString());
        TwineBuilder tb = TwineBuilder.make(2);
        for (int cp : cps) {
            tb = tb.append(cp);
        }
        m.put("TwineBuilder", tb.toUnicodeString());
        m.put("Slice", StringView.tidy("<<" + s + ">>").substring(2, cps.length + 2));
        if (cps.length > 0) {
            // An empty SegmentedString throws on length() in the Java (see ARCHITECTURE.md).
            m.put("SegmentedString", SegmentedString.of(new Twine24(cps)));
        }
        return m;
    }

    static void describe(String p, int[] cps, Supplier<UnicodeString> make) {
        int len = cps.length;
        run(p + " class", () -> make.get().getClass().getSimpleName());
        run(p + " length", () -> make.get().length());
        run(p + " length32", () -> make.get().length32());
        run(p + " isEmpty", () -> make.get().isEmpty());
        run(p + " width", () -> make.get().getWidth());
        run(p + " toString", () -> StringTool.diagnosticDisplay(make.get().toString()));
        run(p + " codePoints", () -> hex(make.get().codePoints()));
        for (int k = -1; k <= len; k++) {
            int index = k;
            run(p + " codePointAt(" + k + ")", () -> make.get().codePointAt(index));
        }
        run(p + " hashCode", () -> make.get().hashCode());
        run(p + " longHashCode", () -> make.get().longHashCode());
        run(p + " collationKey", () -> Base64.getEncoder().encodeToString(collationKey(make.get())));
        run(p + " tidy", () -> make.get().tidy().getClass().getSimpleName());
        run(p + " economize", () -> show(make.get().economize()));

        List<Integer> sought = new ArrayList<>();
        for (int cp : cps) {
            if (!sought.contains(cp)) {
                sought.add(cp);
            }
        }
        sought.add(0x10FFFF);
        sought.add(-1);
        long[] froms = {-1, 0, 1, len - 1, len, len + 1};
        for (int cp : sought) {
            run(p + " indexOf(" + cp + ")", () -> make.get().indexOf(cp));
            for (long from : froms) {
                run(p + " indexOf(" + cp + "," + from + ")", () -> make.get().indexOf(cp, from));
            }
        }
        for (long from : new long[]{-1, 0, 1, len}) {
            run(p + " indexWhere(" + from + ")", () -> make.get().indexWhere(c -> c == ' ' || c > 0xFFFF, from));
        }

        List<int[]> subs = new ArrayList<>();
        subs.add(new int[0]);
        subs.add(new int[]{'z', 'z'});
        if (len >= 1) {
            subs.add(slice(cps, 0, 1));
            subs.add(slice(cps, len - 1, len));
        }
        if (len >= 3) {
            subs.add(slice(cps, 1, 3));
        }
        for (int[] sub : subs) {
            String name = StringTool.diagnosticDisplay(javaString(sub));
            for (long from : new long[]{-1, 0, 1, len}) {
                run(p + " indexOf(\"" + name + "\"," + from + ")",
                        () -> make.get().indexOf(StringView.tidy(javaString(sub)), from));
            }
            for (long offset : new long[]{-1, 0, 1, len, len + 1}) {
                run(p + " hasSubstring(\"" + name + "\"," + offset + ")",
                        () -> make.get().hasSubstring(StringView.tidy(javaString(sub)), offset));
            }
        }

        long[][] ranges = {{0, len}, {0, 0}, {1, len}, {0, len - 1}, {1, 2}, {len, len}, {-1, 1}, {2, 1}, {0, len + 1}};
        for (long[] r : ranges) {
            run(p + " substring(" + r[0] + "," + r[1] + ")", () -> show(make.get().substring(r[0], r[1])));
        }
        run(p + " substring(1)", () -> show(make.get().substring(1)));
        run(p + " prefix(1)", () -> show(make.get().prefix(1)));
    }

    // Operations on the code points as a Java string, and StringTool's on the UnicodeString.
    static void strings(String p, int[] cps) {
        String s = javaString(cps);
        run(p + " StringTool.getStringLength", () -> StringTool.getStringLength(s));
        run(p + " StringTool.getWidth", () -> StringTool.getWidth(s));
        run(p + " StringTool.containsSurrogates", () -> StringTool.containsSurrogates(s));
        run(p + " StringTool.fromCharSequence", () -> show(StringTool.fromCharSequence(s)));
        run(p + " StringTool.fromCodePoints", () -> show(StringTool.fromCodePoints(cps, cps.length)));
        run(p + " StringTool.codePoints", () -> hex(StringTool.codePoints(s)));
        run(p + " StringTool.lastCodePoint", () -> StringTool.lastCodePoint(new Twine24(cps)));
        run(p + " StringTool.lastIndexOf(a)", () -> StringTool.lastIndexOf(new Twine24(cps), 'a'));
        run(p + " StringTool.expand", () -> hex(StringTool.expand(StringView.tidy(s))));
        char[] chars = s.toCharArray();
        run(p + " StringTool.compress(ws)", () -> showCompressed(StringTool.compress(chars, 0, chars.length, true)));
        run(p + " StringTool.compress", () -> showCompressed(StringTool.compress(chars, 0, chars.length, false)));
        if (chars.length >= 2) {
            run(p + " StringTool.compress(1,len-1,ws)",
                    () -> showCompressed(StringTool.compress(chars, 1, chars.length - 1, true)));
        }
    }

    static void pair(String p, Supplier<UnicodeString> a, Supplier<UnicodeString> b) {
        run(p + " compareTo", () -> Integer.signum(a.get().compareTo(b.get())));
        run(p + " equals", () -> a.get().equals(b.get()));
        run(p + " sameHash", () -> a.get().hashCode() == b.get().hashCode());
        run(p + " concat", () -> show(a.get().concat(b.get())));
    }

    static void others(List<int[]> inputs) {
        for (long v : new long[]{0, 1, -1, 42, -42, 1234567890123L, Long.MAX_VALUE, Long.MIN_VALUE}) {
            run("fromLong(" + v + ")", () -> show(UnicodeString.fromLong(v)));
        }

        // Whitespace
        String ws = "\n\n    \t\r  ";
        UnicodeString cw = StringTool.compress(ws.toCharArray(), 0, ws.length(), true);
        run("CompressedWhitespace class", () -> cw.getClass().getSimpleName());
        run("CompressedWhitespace value", () -> ((CompressedWhitespace) cw).getCompressedValue());
        run("CompressedWhitespace length", cw::length);
        run("CompressedWhitespace codePoints", () -> hex(cw.codePoints()));
        for (int k = -1; k <= ws.length(); k++) {
            int index = k;
            run("CompressedWhitespace codePointAt(" + k + ")", () -> cw.codePointAt(index));
        }
        run("CompressedWhitespace uncompress", () -> show(((CompressedWhitespace) cw).uncompress()));
        run("CompressedWhitespace equals Twine8", () -> cw.equals(StringView.tidy(ws)));
        run("CompressedWhitespace equals itself", () -> cw.equals(new CompressedWhitespace(((CompressedWhitespace) cw).getCompressedValue())));
        run("CompressedWhitespace hashCode", cw::hashCode);
        run("CompressedWhitespace substring(1,5)", () -> show(cw.substring(1, 5)));
        run("CompressedWhitespace indexOf(9)", () -> cw.indexOf(9));
        String tooMany = " \n \n \n \n \n";
        run("compress(9 runs)", () -> show(StringTool.compress(tooMany.toCharArray(), 0, tooMany.length(), true)));
        String longRun = " ".repeat(70);
        run("compress(70 spaces)", () -> showCompressed(StringTool.compress(longRun.toCharArray(), 0, 70, true)));

        IndentWhitespace iw = IndentWhitespace.of(2, 3);
        run("IndentWhitespace length", iw::length);
        run("IndentWhitespace toString", () -> StringTool.diagnosticDisplay(iw.toString()));
        run("IndentWhitespace codePoints", () -> hex(iw.codePoints()));
        // codePointAt(-1) and (5) are left out: the Java gives a space there, where the port
        // throws (see ARCHITECTURE.md, Differences).
        for (int k = 0; k < 5; k++) {
            int index = k;
            run("IndentWhitespace codePointAt(" + k + ")", () -> iw.codePointAt(index));
        }
        run("IndentWhitespace uncompress", () -> show(iw.uncompress()));
        run("IndentWhitespace equals", () -> iw.equals(StringView.tidy("\n\n   ")));
        run("IndentWhitespace hashCode", iw::hashCode);

        // ZenoString's segments, as concatenation builds them
        ZenoString z = ZenoString.EMPTY;
        for (int k = 0; k < 300; k++) {
            z = z.concat(new UnicodeChar('a' + k % 26));
            if (k % 37 == 0) {
                ZenoString zz = z;
                run("ZenoString chars " + (k + 1) + " segments", () -> zz.debugSegmentLengths().toString());
            }
        }
        ZenoString words = ZenoString.EMPTY;
        String[] text = "In a hole in the ground there lived a hobbit. Not a nasty, dirty, wet hole".split(" ");
        for (int k = 0; k < 40; k++) {
            words = words.concat(StringView.tidy(text[k % text.length] + " "));
        }
        ZenoString w = words;
        run("ZenoString words segments", () -> w.debugSegmentLengths().toString());
        run("ZenoString words substring(10,180)", () -> show(w.substring(10, 180)));
        run("ZenoString words substring(100,103)", () -> show(w.substring(100, 103)));
        run("ZenoString words indexOf(\"hobbit\",0)", () -> w.indexOf(StringView.tidy("hobbit"), 0));
        run("ZenoString words indexOf(\"hobbit\",50)", () -> w.indexOf(StringView.tidy("hobbit"), 50));
        run("ZenoString words hashCode", w::hashCode);
        run("ZenoString words economize", () -> w.economize().getClass().getSimpleName());
        run("ZenoString words insert(3)", () -> show(w.insert(3, StringView.tidy("\u03A9\uD83D\uDE00")).substring(0, 10)));
        run("ZenoString words replace(0)", () -> show(w.replace(0, StringView.tidy("Out")).substring(0, 10)));
        ZenoString twoZenos = ZenoString.of(StringView.tidy("abc")).concat(ZenoString.of(StringView.tidy("\u00E9\u03A9")));
        run("ZenoString of Zenos segments", () -> twoZenos.debugSegmentLengths().toString());
        run("ZenoString of Zenos", () -> show(twoZenos));

        // A builder past one segment
        UnicodeBuilder big = new UnicodeBuilder();
        for (int k = 0; k < 70000; k++) {
            big.append(k == 66000 ? 0x1F600 : 'a' + k % 26);
        }
        big.append(StringView.tidy("\u00E9".repeat(70000)));
        UnicodeString bs = big.toUnicodeString();
        run("UnicodeBuilder big class", () -> bs.getClass().getSimpleName());
        run("UnicodeBuilder big length", bs::length);
        run("UnicodeBuilder big width", bs::getWidth);
        run("UnicodeBuilder big hashCode", bs::hashCode);
        run("UnicodeBuilder big longHashCode", bs::longHashCode);
        for (long k : new long[]{0, 65535, 65536, 66000, 69999, 70000, 139999}) {
            run("UnicodeBuilder big codePointAt(" + k + ")", () -> bs.codePointAt(k));
        }
        run("UnicodeBuilder big indexOf(1F600)", () -> bs.indexOf(0x1F600));
        run("UnicodeBuilder big indexOf(e9,1000)", () -> bs.indexOf(0xe9, 1000));
        run("UnicodeBuilder big indexOf(e9,80000)", () -> bs.indexOf(0xe9, 80000));
        run("UnicodeBuilder big substring(65530,65540)", () -> show(bs.substring(65530, 65540)));
        run("UnicodeBuilder big substring(65990,66010)", () -> show(bs.substring(65990, 66010)));
        run("UnicodeBuilder big substring(1,139999)", () -> bs.substring(1, 139999).length());
        run("UnicodeBuilder big economize", () -> bs.economize().getClass().getSimpleName());
        run("UnicodeBuilder big equals", () -> bs.equals(SegmentedString.of(new Twine24(StringTool.expand(bs)))));
        run("UnicodeBuilder big concat", () -> {
            UnicodeString c = bs.concat(StringView.tidy("xyz"));
            return c.getClass().getSimpleName() + " " + c.length() + " " + c.codePointAt(140001);
        });
    }

    // Helpers

    static void run(String label, Supplier<Object> op) {
        String result;
        try {
            result = String.valueOf(op.get());
        } catch (RuntimeException e) {
            result = "error";
        }
        out.append(label).append('\t').append(result).append('\n');
    }

    static String show(UnicodeString s) {
        return s.getClass().getSimpleName() + ":" + StringTool.diagnosticDisplay(s.toString());
    }

    static String showCompressed(UnicodeString s) {
        return s instanceof CompressedWhitespace
                ? "CompressedWhitespace:" + Long.toHexString(((CompressedWhitespace) s).getCompressedValue())
                : show(s);
    }

    static String hex(IntIterator iter) {
        StringBuilder sb = new StringBuilder();
        while (iter.hasNext()) {
            sb.append(sb.length() == 0 ? "" : " ").append(Integer.toHexString(iter.next()));
        }
        return sb.toString();
    }

    static String hex(int[] cps) {
        StringBuilder sb = new StringBuilder();
        for (int cp : cps) {
            sb.append(sb.length() == 0 ? "" : " ").append(Integer.toHexString(cp));
        }
        return sb.toString();
    }

    // UnicodeString's private getCodepointCollationKey(), through asAtomic() (a base64Binary).
    static byte[] collationKey(UnicodeString s) {
        return Base64.getDecoder().decode(s.asAtomic().getUnicodeStringValue().toString());
    }

    static int[] slice(int[] a, int from, int to) {
        int[] r = new int[to - from];
        System.arraycopy(a, from, r, 0, to - from);
        return r;
    }

    static String javaString(int[] cps) {
        return new String(cps, 0, cps.length);
    }

    // An input line: characters as they are, except \\u{hex} for any code point.
    static int[] parse(String line) {
        List<Integer> cps = new ArrayList<>();
        for (int k = 0; k < line.length(); ) {
            if (line.startsWith("\\u{", k)) {
                int close = line.indexOf('}', k);
                cps.add(Integer.parseInt(line.substring(k + 3, close), 16));
                k = close + 1;
            } else {
                int cp = line.codePointAt(k);
                cps.add(cp);
                k += Character.charCount(cp);
            }
        }
        return cps.stream().mapToInt(Integer::intValue).toArray();
    }
}
