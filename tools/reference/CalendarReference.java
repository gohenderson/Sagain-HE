// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java date, time, duration
// and QName values (net.sf.saxon.value) and their converters (net.sf.saxon.type) on the inputs in
// tests/Saxon.Tests/Value/CalendarReference.inputs.txt and prints what they answer, one
// "operation<TAB>result" line each.
// tests/Saxon.Tests/Value/CalendarReferenceTests.cs runs the same operations on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// CalendarReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/CalendarReference.java \
//       tests/Saxon.Tests/Value/CalendarReference.inputs.txt > tests/Saxon.Tests/Value/CalendarReference.expected.txt
//
// Keep it in step with CalendarReferenceTests.cs: same operations, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.expr.sort.AtomicMatchKey;
import net.sf.saxon.expr.sort.CodepointCollator;
import net.sf.saxon.expr.sort.XPathComparable;
import net.sf.saxon.functions.AccessorFn;
import net.sf.saxon.lib.ConversionRules;
import net.sf.saxon.om.NamespaceResolver;
import net.sf.saxon.om.NamespaceUri;
import net.sf.saxon.str.StringView;
import net.sf.saxon.str.UnicodeString;
import net.sf.saxon.type.*;
import net.sf.saxon.value.*;

import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.*;

public class CalendarReference {

    private static final StringBuilder out = new StringBuilder();
    private static final ConversionRules RULES = ConversionRules.DEFAULT;
    private static final CodepointCollator COLL = CodepointCollator.getInstance();

    // Every built-in atomic type, as conversion targets.
    static final String[] TARGETS = {
        "string", "untypedAtomic", "boolean", "decimal", "integer", "double", "float", "anyURI", "hexBinary",
        "duration", "dayTimeDuration", "yearMonthDuration", "dateTime", "dateTimeStamp", "date", "time",
        "gYear", "gYearMonth", "gMonth", "gMonthDay", "gDay", "QName", "NOTATION"};

    static final int[] TIMEZONES = {0, 330, -840, 840, -300, CalendarValue.NO_TIMEZONE};

    static final NamespaceResolver RESOLVER = new NamespaceResolver() {
        final Map<String, NamespaceUri> map = new TreeMap<>(Map.of(
                "", NamespaceUri.of("http://default.example/"),
                "x", NamespaceUri.of("http://x.example/"),
                "y", NamespaceUri.of("http://x.example/"),
                "xml", NamespaceUri.XML));

        @Override
        public NamespaceUri getURIForPrefix(String prefix, boolean useDefault) {
            if (prefix.isEmpty() && !useDefault) {
                return NamespaceUri.NULL;
            }
            return map.get(prefix);
        }

        @Override
        public Iterator<String> iteratePrefixes() {
            return map.keySet().iterator();
        }
    };

    public static void main(String[] args) throws Exception {
        BuiltInAtomicType.STRING.getName(); // registers the built-in types
        List<AtomicValue> values = new ArrayList<>();
        int index = 0;
        for (String line : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (line.startsWith("#") || line.isEmpty()) {
                continue;
            }
            String p = "[" + index++ + "] ";
            String arg = line.substring(2);
            switch (line.charAt(0)) {
                case 'v' -> {
                    int space = arg.indexOf(' ');
                    String t = arg.substring(0, space);
                    UnicodeString lexical = StringView.of(arg.substring(space + 1));
                    ConversionResult r;
                    try {
                        r = type(t).getStringConverter(RULES).convertString(lexical);
                    } catch (Exception e) {
                        r = null;
                    }
                    ConversionResult made = r;
                    line(p + "make " + t, () -> show(made));
                    if (r instanceof AtomicValue v) {
                        values.add(v);
                        if (v instanceof CalendarValue c) {
                            calendar(p, c);
                        } else {
                            duration(p, (DurationValue) v);
                        }
                        conversions(p, v);
                    }
                }
                case 'q' -> {
                    String[] parts = arg.split(" ");
                    String prefix = parts[0].equals("-") ? "" : parts[0];
                    NamespaceUri uri = parts[1].equals("-") ? NamespaceUri.NULL : NamespaceUri.of(parts[1]);
                    String local = parts[2];
                    line(p + "make QName", () -> show(new QNameValue(prefix, uri, local, BuiltInAtomicType.QNAME, true)));
                    line(p + "make NOTATION", () -> show(new NotationValue(prefix, uri, local, true)));
                    try {
                        QNameValue q = new QNameValue(prefix, uri, local, BuiltInAtomicType.QNAME, true);
                        values.add(q);
                        qname(p, q);
                        conversions(p, q);
                    } catch (Exception e) {
                        // already reported
                    }
                }
                case 's' -> strings(p, arg);
                default -> throw new IllegalArgumentException(line);
            }
        }
        pairs(values);
        System.out.print(out);
    }

    static BuiltInAtomicType type(String name) {
        return (BuiltInAtomicType) BuiltInType.getSchemaTypeByLocalName(name);
    }

    static void calendar(String p, CalendarValue c) {
        components(p, c);
        line(p + "toDateTime", () -> show(c.toDateTime()));
        line(p + "hasTimezone", () -> "" + c.hasTimezone());
        for (int tz : TIMEZONES) {
            line(p + "adjust " + tz, () -> show(c.adjustTimezone(tz)));
        }
        line(p + "adjust PT1H30M", () -> show(c.adjustTimezone(new DayTimeDurationValue(BigDecimal.valueOf(5400)))));
        line(p + "adjust PT1H30M10S", () -> show(c.adjustTimezone(new DayTimeDurationValue(BigDecimal.valueOf(5410)))));
        line(p + "adjust PT15H", () -> show(c.adjustTimezone(new DayTimeDurationValue(BigDecimal.valueOf(54000)))));
        line(p + "removeTimezone", () -> show(c.removeTimezone()));
        keys(p, c);
        line(p + "identityHash", () -> "" + c.identityHashCode());
        line(p + "identical self", () -> "" + c.isIdentical(c));
        if (c instanceof DateTimeValue dt) {
            line(p + "schemaHash", () -> "" + dt.getSchemaComparable().hashCode());
            line(p + "julianInstant", () -> dt.toJulianInstant().toString());
            line(p + "secondsSinceEpoch", () -> dt.secondsSinceEpoch().toString());
            line(p + "toDateValue", () -> show(dt.toDateValue()));
            line(p + "toTimeValue", () -> show(dt.toTimeValue()));
            line(p + "splitSeconds", () -> Arrays.toString(DateTimeValue.splitSeconds(dt.getSecond())));
        } else if (c instanceof TimeValue t) {
            line(p + "schemaHash", () -> "" + t.getSchemaComparable().hashCode());
            line(p + "splitSecond", () -> Arrays.toString(TimeValue.splitSecond(t.getSecond())));
        } else {
            GDateValue g = (GDateValue) c;
            line(p + "schemaHash", () -> "" + g.getSchemaComparable().hashCode());
            int y = g.getYear(), m = g.getMonth(), d = g.getDay();
            line(p + "julianDay", () -> "" + DateValue.getJulianDayNumber(y, m, d));
            line(p + "fromJulianDay", () -> show(DateValue.dateFromJulianDayNumber(DateValue.getJulianDayNumber(y, m, d))));
            line(p + "dayOfWeek", () -> "" + DateValue.getDayOfWeek(y, m, d));
            line(p + "dayWithinYear", () -> "" + DateValue.getDayWithinYear(y, m, d));
            line(p + "weekNumberWithinMonth", () -> "" + DateValue.getWeekNumberWithinMonth(y, m, d));
            line(p + "tomorrow", () -> show(DateValue.tomorrow(y, m, d)));
            line(p + "yesterday", () -> show(DateValue.yesterday(y, m, d)));
            if (y >= 1 && y <= 9999) {
                line(p + "weekNumber", () -> "" + DateValue.getWeekNumber(y, m, d));
            }
        }
    }

    static void duration(String p, DurationValue d) {
        components(p, d);
        line(p + "signum", () -> "" + d.signum());
        line(p + "parts", () -> d.getYears() + " " + d.getMonths() + " " + d.getDays() + " " + d.getHours() + " "
                + d.getMinutes() + " " + d.getSeconds() + " " + d.getTotalMonths() + " " + d.getTotalSeconds());
        line(p + "dhms", () -> Arrays.toString(d.getDaysHoursMinutesAndSeconds()));
        line(p + "negate", () -> show(d.negate()));
        for (long f : new long[]{2, -3, 40000, 0}) {
            line(p + "multiply long " + f, () -> show(d.multiply(f)));
        }
        for (double f : new double[]{1.5, -0.25, 1e10, 0.1, Double.NaN, Double.POSITIVE_INFINITY}) {
            line(p + "multiply double " + f, () -> show(d.multiply(f)));
        }
        for (String f : new String[]{"0.5", "-2.25", "3"}) {
            line(p + "multiply decimal " + f, () -> show(d.multiply(new BigDecimal(f))));
        }
        for (double f : new double[]{2, 3, 0, -0.5, 0.1, Double.NaN, Double.POSITIVE_INFINITY}) {
            line(p + "divide " + f, () -> show(d.divide(f)));
        }
        keys(p, d);
        line(p + "schemaHash", () -> "" + d.getSchemaComparable().hashCode());
        line(p + "identical self", () -> "" + d.isIdentical(d));
        if (d instanceof DayTimeDurationValue dt) {
            line(p + "lengthInSeconds", () -> "" + dt.getLengthInSeconds());
            line(p + "lengthInMicroseconds", () -> "" + dt.getLengthInMicroseconds());
        }
    }

    static void qname(String p, QNameValue q) {
        for (AccessorFn.Component c : new AccessorFn.Component[]{
                AccessorFn.Component.LOCALNAME, AccessorFn.Component.NAMESPACE, AccessorFn.Component.PREFIX, AccessorFn.Component.YEAR}) {
            line(p + "component " + c, () -> showOrNull(q.getComponent(c)));
        }
        line(p + "names", () -> q.getClarkName() + " " + q.getEQName() + " " + q.show());
        keys(p, q);
    }

    static void components(String p, AtomicValue v) {
        for (AccessorFn.Component c : AccessorFn.Component.values()) {
            line(p + "component " + c, () -> showOrNull(v.getComponent(c)));
        }
    }

    static void keys(String p, AtomicValue v) {
        line(p + "matchKey 60", () -> showOrNull((AtomicValue) v.getXPathMatchKey(COLL, 60, 31)));
        line(p + "matchKey missing", () -> showOrNull((AtomicValue) v.getXPathMatchKey(COLL, CalendarValue.MISSING_TIMEZONE, 31)));
        line(p + "comparable31", () -> comparable(v.getXPathComparable(COLL, 60, 31)));
        line(p + "comparable40", () -> comparable(v.getXPathComparable(COLL, -60, 40)));
        if (!(v instanceof QualifiedNameValue)) {
            line(p + "mapKeyHash", () -> "" + v.asMapKey(40).hashCode());
        }
    }

    static void conversions(String p, AtomicValue v) {
        for (String t : TARGETS) {
            line(p + "convert " + t, () -> {
                Converter c = RULES.getConverter(v.getItemType(), type(t));
                return c == null ? "none" : show(c.convert(v));
            });
        }
    }

    static void strings(String p, String s) {
        UnicodeString us = StringView.of(s);
        line(p + "string", () -> quote(s));
        line(p + "calendar", () -> show(CalendarValue.makeCalendarValue(us, RULES)));
        line(p + "QName", () -> show(((StringConverter) type("QName").getStringConverter(RULES).setNamespaceResolver(RESOLVER)).convertString(us)));
        line(p + "NOTATION", () -> show(((StringConverter) type("NOTATION").getStringConverter(RULES).setNamespaceResolver(RESOLVER)).convertString(us)));
        line(p + "QName validate", () -> {
            ValidationFailure f = type("QName").validateContent(us, RESOLVER, RULES);
            return f == null ? "ok" : f.getErrorCode();
        });
        ConversionRules xsd10 = RULES.copy();
        xsd10.setAllowYearZero(false);
        line(p + "date xsd10", () -> show(type("date").getStringConverter(xsd10).convertString(us)));
        line(p + "dateTime xsd10", () -> show(type("dateTime").getStringConverter(xsd10).convertString(us)));
        line(p + "gYear xsd10", () -> show(type("gYear").getStringConverter(xsd10).convertString(us)));
    }

    static void pairs(List<AtomicValue> values) {
        List<DurationValue> durations = new ArrayList<>();
        for (AtomicValue v : values) {
            if (v instanceof DurationValue d) {
                durations.add(d);
            }
        }
        for (int i = 0; i < values.size(); i++) {
            AtomicValue a = values.get(i);
            String p = "(" + i + ") ";
            for (int j = 0; j < values.size(); j++) {
                AtomicValue b = values.get(j);
                if (a.getPrimitiveType() != b.getPrimitiveType()) {
                    continue;
                }
                String q = p + "(" + j + ") ";
                line(q + "equals", () -> "" + a.equals(b));
                line(q + "identical", () -> "" + a.isIdentical(b));
                line(q + "mapKeyEquals", () -> "" + a.asMapKey(40).equals(b.asMapKey(40)));
                line(q + "compare40", () -> {
                    XPathComparable ca = a.getXPathComparable(COLL, 60, 40);
                    XPathComparable cb = b.getXPathComparable(COLL, 60, 40);
                    return ca == null || cb == null ? "null" : "" + ca.compareTo(cb);
                });
                if (a instanceof CalendarValue ca && b instanceof CalendarValue cb) {
                    line(q + "compare 60", () -> "" + ca.compareTo(cb, 60));
                    line(q + "compare missing", () -> "" + ca.compareTo(cb, CalendarValue.MISSING_TIMEZONE));
                    line(q + "subtract", () -> show(ca.subtract(cb, null)));
                    line(q + "schemaCompare", () -> "" + schemaCompare(ca, cb));
                } else if (a instanceof DurationValue da && b instanceof DurationValue db) {
                    line(q + "schemaCompare", () -> "" + da.getSchemaComparable().compareTo(db.getSchemaComparable()));
                    line(q + "add", () -> show(da.add(db)));
                    line(q + "subtract", () -> show(da.subtract(db)));
                    line(q + "divide", () -> show(da.divide(db)));
                }
            }
            if (a instanceof CalendarValue c) {
                for (int k = 0; k < durations.size(); k++) {
                    DurationValue d = durations.get(k);
                    line(p + "add {" + k + "}", () -> show(c.add(d)));
                }
            }
        }
    }

    static int schemaCompare(CalendarValue a, CalendarValue b) {
        if (a instanceof DateTimeValue x) {
            return x.getSchemaComparable().compareTo(((DateTimeValue) b).getSchemaComparable());
        } else if (a instanceof TimeValue x) {
            return x.getSchemaComparable().compareTo(((TimeValue) b).getSchemaComparable());
        } else {
            return ((GDateValue) a).getSchemaComparable().compareTo(((GDateValue) b).getSchemaComparable());
        }
    }

    // Formatting, the same in the C# test.

    static String comparable(XPathComparable c) {
        return c == null ? "null" : show((AtomicValue) c);
    }

    static String showOrNull(AtomicValue v) {
        return v == null ? "null" : show(v);
    }

    static String show(Object r) {
        if (r instanceof ValidationFailure f) {
            return "FAIL " + f.getErrorCode() + " " + quote(f.getMessage());
        }
        AtomicValue v = (AtomicValue) r;
        String s = v.getItemType().toString() + " " + quote(v.getStringValue())
                + " canonical=" + quote(v.getCanonicalLexicalRepresentation().toString());
        // A QName's hash code comes from NamespaceUri's identity hash code, which changes from run to run.
        if (!v.isNaN() && !(v instanceof QualifiedNameValue)) {
            s += " hash=" + v.hashCode();
        }
        return s;
    }

    static String quote(String s) {
        StringBuilder sb = new StringBuilder("\"");
        s.codePoints().forEach(c -> {
            if (c >= 0x20 && c < 0x7F && c != '\\') {
                sb.append((char) c);
            } else {
                sb.append("\\u{").append(Integer.toHexString(c).toUpperCase()).append('}');
            }
        });
        return sb.append('"').toString();
    }

    interface Op {
        String get() throws Exception;
    }

    static void line(String op, Op f) {
        String r;
        try {
            r = f.get();
        } catch (Exception | AssertionError e) {
            r = "EXC";
        }
        out.append(op).append('\t').append(r).append('\n');
    }
}
