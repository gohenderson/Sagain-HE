// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java net.sf.saxon.value
// and net.sf.saxon.type classes on the inputs in tests/Saxon.Tests/Value/ValueReference.inputs.txt
// and prints what they answer, one "operation<TAB>result" line each.
// tests/Saxon.Tests/Value/ValueReferenceTests.cs runs the same operations on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// ValueReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/ValueReference.java \
//       tests/Saxon.Tests/Value/ValueReference.inputs.txt > tests/Saxon.Tests/Value/ValueReference.expected.txt
//
// Keep it in step with ValueReferenceTests.cs: same operations, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.expr.Calculator;
import net.sf.saxon.expr.sort.AtomicMatchKey;
import net.sf.saxon.expr.sort.AtomicSortComparer;
import net.sf.saxon.functions.Round;
import net.sf.saxon.lib.ConversionRules;
import net.sf.saxon.ma.map.BigDecimalMapKey;
import net.sf.saxon.ma.map.Int32MapKey;
import net.sf.saxon.om.NameChecker;
import net.sf.saxon.str.StringView;
import net.sf.saxon.str.ToLower;
import net.sf.saxon.str.ToUpper;
import net.sf.saxon.str.UnicodeString;
import net.sf.saxon.type.*;
import net.sf.saxon.value.*;

import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Supplier;

public class ValueReference {

    private static final StringBuilder out = new StringBuilder();
    private static final ConversionRules RULES = ConversionRules.DEFAULT;

    // The built-in atomic types, by local name.
    static final String[] TYPES = {
        "anyAtomicType", "string", "untypedAtomic", "normalizedString", "token", "language", "NMTOKEN", "Name",
        "NCName", "ID", "IDREF", "ENTITY", "boolean", "decimal", "integer", "long", "int", "short", "byte",
        "nonNegativeInteger", "positiveInteger", "nonPositiveInteger", "negativeInteger", "unsignedLong",
        "unsignedInt", "unsignedShort", "unsignedByte", "double", "float", "anyURI", "hexBinary", "base64Binary",
        "duration", "dayTimeDuration", "yearMonthDuration", "dateTime", "dateTimeStamp", "date", "time", "gYear",
        "gYearMonth", "gMonth", "gMonthDay", "gDay", "QName", "NOTATION"};

    // Targets for converting numeric values.
    static final String[] NUMERIC_TARGETS = {
        "integer", "decimal", "double", "float", "boolean", "string", "untypedAtomic", "long", "int", "short",
        "byte", "unsignedLong", "nonNegativeInteger", "positiveInteger"};

    static final Round.RoundingRule[] RULES_IN_ORDER = {
        Round.RoundingRule.FLOOR, Round.RoundingRule.CEILING, Round.RoundingRule.TOWARD_ZERO,
        Round.RoundingRule.AWAY_FROM_ZERO, Round.RoundingRule.HALF_TO_FLOOR, Round.RoundingRule.HALF_TO_CEILING,
        Round.RoundingRule.HALF_TOWARD_ZERO, Round.RoundingRule.HALF_AWAY_FROM_ZERO, Round.RoundingRule.HALF_TO_EVEN};

    public static void main(String[] args) throws Exception {
        BuiltInAtomicType.STRING.getName(); // registers the built-in types
        List<NumericValue> numbers = new ArrayList<>();
        int index = 0;
        for (String line : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (line.startsWith("#") || line.isEmpty()) {
                continue;
            }
            String p = "[" + index++ + "] ";
            String arg = line.substring(2);
            switch (line.charAt(0)) {
                case 's' -> casts(p, parse(arg));
                case 'n' -> {
                    int space = arg.indexOf(' ');
                    BuiltInAtomicType t = type(arg.substring(0, space));
                    NumericValue v = (NumericValue) t.getStringConverter(RULES).convertString(StringView.of(arg.substring(space + 1))).asAtomic();
                    numbers.add(v);
                    numeric(p, v);
                }
                case 'd' -> doubles(p, Double.longBitsToDouble(Long.parseUnsignedLong(arg, 16)));
                case 'f' -> floats(p, Float.intBitsToFloat(Integer.parseUnsignedInt(arg, 16)));
                case 'p' -> parses(p, arg);
                default -> throw new IllegalArgumentException(line);
            }
        }
        pairs(numbers);
        types();
        caseMapping();
        System.out.print(out);
    }

    static BuiltInAtomicType type(String name) {
        return (BuiltInAtomicType) BuiltInType.getSchemaTypeByLocalName(name);
    }

    static void casts(String p, String s) {
        UnicodeString us = StringView.of(s);
        line(p + "string", () -> quote(s));
        for (String t : TYPES) {
            StringConverter c = type(t).getStringConverter(RULES);
            line(p + "cast " + t, () -> show(c.convertString(us)));
            line(p + "validate " + t, () -> {
                ValidationFailure f = c.validate(us);
                return f == null ? "ok" : f.getErrorCode();
            });
        }
        line(p + "normalizeWhitespace", () -> quote(Whitespace.normalizeWhitespace(us).toString()));
        line(p + "collapseWhitespace", () -> quote(Whitespace.collapseWhitespace(us).toString()));
        line(p + "trim", () -> quote(Whitespace.trim(us).toString()));
        line(p + "isAllWhite", () -> "" + Whitespace.isAllWhite(us));
        line(p + "isValidNCName", () -> "" + NameChecker.isValidNCName(us.codePoints()));
        line(p + "isValidNmtoken", () -> "" + NameChecker.isValidNmtoken(us));
        line(p + "isQName", () -> "" + NameChecker.isQName(us.codePoints()));
        line(p + "parseNumber", () -> show(NumericValue.parseNumber(s)));
        line(p + "castableAsDecimal", () -> "" + BigDecimalValue.castableAsDecimal(s));
        line(p + "castableAsInteger", () -> {
            ValidationFailure f = IntegerValue.castableAsInteger(us);
            return f == null ? "ok" : quote(f.getMessage());
        });
    }

    static void numeric(String p, NumericValue v) {
        line(p + "value", () -> show(v));
        line(p + "negate", () -> show(v.negate()));
        line(p + "floor", () -> show(v.floor()));
        line(p + "ceiling", () -> show(v.ceiling()));
        line(p + "abs", () -> show(v.abs()));
        for (int scale = -2; scale <= 2; scale++) {
            int s = scale;
            line(p + "round " + s, () -> show(v.round(s)));
            for (Round.RoundingRule r : RULES_IN_ORDER) {
                line(p + "round " + s + " " + r, () -> show(v.round(s, r)));
            }
        }
        line(p + "round -20", () -> show(v.round(-20)));
        line(p + "signum", () -> "" + v.signum());
        line(p + "isWholeNumber", () -> "" + v.isWholeNumber());
        line(p + "isNegativeZero", () -> "" + v.isNegativeZero());
        line(p + "asSubscript", () -> "" + v.asSubscript());
        line(p + "effectiveBooleanValue", () -> "" + v.effectiveBooleanValue());
        line(p + "getDoubleValue", () -> Double.toString(v.getDoubleValue()));
        line(p + "getFloatValue", () -> Float.toString(v.getFloatValue()));
        line(p + "longValue", () -> "" + v.longValue());
        line(p + "getDecimalValue", () -> v.getDecimalValue().toString());
        line(p + "getExactDecimalValue", () -> v.getExactDecimalValue().toString());
        line(p + "asMapKey", () -> key(v.asMapKey(40)));
        for (long l : new long[]{0, 1, -1, 2147483648L, Long.MIN_VALUE}) {
            line(p + "compareTo " + l, () -> "" + v.compareTo(l));
        }
        for (String t : NUMERIC_TARGETS) {
            line(p + "convert " + t, () -> show(RULES.getConverter(v.getPrimitiveType(), type(t)).convert(v)));
        }
    }

    static void pairs(List<NumericValue> numbers) {
        for (int i = 0; i < numbers.size(); i++) {
            for (int j = 0; j < numbers.size(); j += 2) {
                NumericValue a = numbers.get(i);
                NumericValue b = numbers.get(j);
                String p = "[" + i + "," + j + "] ";
                if (!a.isNaN() && !b.isNaN()) {
                    line(p + "compareTo", () -> "" + a.compareTo(b));
                    line(p + "transitiveCompareTo", () -> "" + a.transitiveCompareTo(b));
                }
                line(p + "equals", () -> "" + a.equals(b));
                if (a instanceof IntegerValue x && b instanceof IntegerValue y) {
                    line(p + "plus", () -> show(x.plus(y)));
                    line(p + "minus", () -> show(x.minus(y)));
                    line(p + "times", () -> show(x.times(y)));
                    line(p + "div", () -> show(x.div(y)));
                    line(p + "mod", () -> show(x.mod(y)));
                    line(p + "idiv", () -> show(x.idiv(y)));
                }
                if (a instanceof DecimalValue && b instanceof DecimalValue) {
                    line(p + "decimalDivide", () -> show(Calculator.decimalDivide(a, b)));
                }
            }
        }
    }

    static void doubles(String p, double d) {
        DoubleValue v = new DoubleValue(d);
        line(p + "Double.toString", () -> Double.toString(d));
        line(p + "value", () -> show(v));
        line(p + "BigDecimal.valueOf", () -> BigDecimal.valueOf(d).toString());
        line(p + "new BigDecimal", () -> new BigDecimal(d).toString());
        line(p + "fromDouble", () -> show(IntegerValue.fromDouble(d)));
        line(p + "round", () -> show(v.round(0)));
        line(p + "round 2", () -> show(v.round(2)));
        line(p + "round -2 HALF_TO_EVEN", () -> show(v.round(-2, Round.RoundingRule.HALF_TO_EVEN)));
        line(p + "asMapKey", () -> shortKey(v.asMapKey(40)));
        line(p + "float", () -> show(new FloatValue((float) d)));
        line(p + "reparse", () -> Long.toHexString(Double.doubleToLongBits(
                StringToDouble11.getInstance().stringToNumber(v.getUnicodeStringValue()))));
    }

    static void floats(String p, float f) {
        FloatValue v = new FloatValue(f);
        line(p + "Float.toString", () -> Float.toString(f));
        line(p + "value", () -> show(v));
        line(p + "getDecimalValue", () -> v.getDecimalValue().toString());
        line(p + "round", () -> show(v.round(0)));
        line(p + "round 1", () -> show(v.round(1)));
        line(p + "asMapKey", () -> shortKey(v.asMapKey(40)));
        line(p + "integer", () -> show(Converter.FloatToInteger.INSTANCE.convert(v)));
        line(p + "reparse", () -> show(new StringConverter.StringToFloat(RULES).convertString(v.getUnicodeStringValue())));
    }

    static void parses(String p, String s) {
        UnicodeString us = StringView.of(s);
        line(p + "string", () -> s);
        line(p + "Double.parseDouble", () -> Long.toHexString(Double.doubleToLongBits(Double.parseDouble(s))));
        line(p + "Float.parseFloat", () -> Integer.toHexString(Float.floatToIntBits(Float.parseFloat(s))));
        line(p + "stringToNumber", () -> Long.toHexString(Double.doubleToLongBits(StringToDouble11.getInstance().stringToNumber(us))));
        line(p + "xs:double", () -> show(type("double").getStringConverter(RULES).convertString(us)));
        line(p + "xs:float", () -> show(type("float").getStringConverter(RULES).convertString(us)));
        line(p + "xs:decimal", () -> show(BigDecimalValue.makeDecimalValue(s, true)));
        line(p + "new BigDecimal", () -> new BigDecimal(s).toString());
        line(p + "new BigDecimal stripped", () -> new BigDecimal(s).stripTrailingZeros().toString());
        line(p + "new BigDecimal plain", () -> new BigDecimal(s).toPlainString());
        line(p + "new BigDecimal hashCode", () -> "" + new BigDecimal(s).hashCode());
    }

    static void types() {
        for (String t : TYPES) {
            BuiltInAtomicType a = type(t);
            line("type " + t, () -> a.getDisplayName() + " fp=" + a.getFingerprint() + " primitive=" + a.getPrimitiveType()
                    + " isPrimitive=" + a.isPrimitiveType() + " abstract=" + a.isAbstract()
                    + " ordered=" + a.isOrdered(false) + "/" + a.isOrdered(true) + " utype=" + utype(a.getUType())
                    + " numeric=" + a.isNumericType() + " base=" + a.getBaseType().getName()
                    + " code=" + a.getBasicAlphaCode() + " ws=" + a.getWhitespaceAction()
                    + " primitiveItemType=" + a.getPrimitiveItemType().getDisplayName());
            StringBuilder sb = new StringBuilder();
            for (String u : TYPES) {
                sb.append(Type.isSubType(a, type(u)) ? '1' : '0');
            }
            line("subtypes " + t, sb::toString);
        }
    }

    // Every code point that ToUpper or ToLower changes, and a string of all of them.
    static void caseMapping() {
        StringBuilder all = new StringBuilder();
        for (int cp = 0; cp <= 0x10FFFF; cp++) {
            if (cp >= 0xD800 && cp <= 0xDFFF) {
                continue;
            }
            UnicodeString s = StringView.of(new String(Character.toChars(cp)));
            String upper = ToUpper.toUpper(s).toString();
            String lower = ToLower.toLower(s).toString();
            if (!upper.equals(s.toString()) || !lower.equals(s.toString())) {
                line("case " + Integer.toHexString(cp), () -> quote(upper) + " " + quote(lower));
                all.appendCodePoint(cp);
            }
        }
        UnicodeString a = StringView.of(all.toString());
        line("case all upper", () -> quote(ToUpper.toUpper(a).toString()));
        line("case all lower", () -> quote(ToLower.toLower(a).toString()));
    }

    // Formatting, the same in the C# test.

    static String show(Object r) {
        if (r instanceof ValidationFailure f) {
            return "FAIL " + f.getErrorCode() + " " + quote(f.getMessage());
        }
        AtomicValue v = (AtomicValue) r;
        String s = v.getItemType().toString() + " " + quote(v.getStringValue())
                + " canonical=" + quote(v.getCanonicalLexicalRepresentation().toString());
        if (!v.isNaN()) {
            s += " hash=" + v.hashCode();
        }
        return s;
    }

    static String key(AtomicMatchKey k) {
        if (k == AtomicSortComparer.COLLATION_KEY_NaN) {
            return "NaN";
        } else if (k instanceof Int32MapKey || k instanceof BigDecimalMapKey) {
            return k.getClass().getSimpleName() + " " + show(k.asAtomic()) + " keyhash=" + k.hashCode();
        } else {
            return "self " + show((AtomicValue) k);
        }
    }

    // UType.toString() lists the parts in HashSet order, which can change from run to run.
    static String utype(UType u) {
        return u.decompose().stream().sorted().map(Object::toString).collect(java.util.stream.Collectors.joining("|"));
    }

    static String shortKey(AtomicMatchKey k) {
        if (k == AtomicSortComparer.COLLATION_KEY_NaN) {
            return "NaN";
        }
        return k.getClass().getSimpleName() + " keyhash=" + k.hashCode();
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

    static String parse(String line) {
        StringBuilder sb = new StringBuilder();
        for (int k = 0; k < line.length(); ) {
            if (line.startsWith("\\u{", k)) {
                int close = line.indexOf('}', k);
                sb.appendCodePoint(Integer.parseInt(line.substring(k + 3, close), 16));
                k = close + 1;
            } else {
                int cp = line.codePointAt(k);
                sb.appendCodePoint(cp);
                k += Character.charCount(cp);
            }
        }
        return sb.toString();
    }
}
