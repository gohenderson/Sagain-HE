// New in the port: checks Sagain.Value and Sagain.Type against Saxon-HE's own Java.
// tools/reference/ValueReference.java runs the Java net.sf.saxon.value and net.sf.saxon.type
// classes on ValueReference.inputs.txt and wrote what they answer to ValueReference.expected.txt
// (CI's Java job checks that file is still what the Java says). This runs the same operations on
// the port, in the same order and format, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Value;

public class ValueReferenceTests
{
    private static readonly ConversionRules Rules = ConversionRules.Default;

    private static readonly string[] Types =
    [
        "anyAtomicType", "string", "untypedAtomic", "normalizedString", "token", "language", "NMTOKEN", "Name",
        "NCName", "ID", "IDREF", "ENTITY", "boolean", "decimal", "integer", "long", "int", "short", "byte",
        "nonNegativeInteger", "positiveInteger", "nonPositiveInteger", "negativeInteger", "unsignedLong",
        "unsignedInt", "unsignedShort", "unsignedByte", "double", "float", "anyURI", "hexBinary", "base64Binary",
        "duration", "dayTimeDuration", "yearMonthDuration", "dateTime", "dateTimeStamp", "date", "time", "gYear",
        "gYearMonth", "gMonth", "gMonthDay", "gDay", "QName", "NOTATION",
    ];

    private static readonly string[] NumericTargets =
    [
        "integer", "decimal", "double", "float", "boolean", "string", "untypedAtomic", "long", "int", "short",
        "byte", "unsignedLong", "nonNegativeInteger", "positiveInteger",
    ];

    private static readonly RoundingRule[] RulesInOrder =
    [
        RoundingRule.Floor, RoundingRule.Ceiling, RoundingRule.TowardZero, RoundingRule.AwayFromZero,
        RoundingRule.HalfToFloor, RoundingRule.HalfToCeiling, RoundingRule.HalfTowardZero,
        RoundingRule.HalfAwayFromZero, RoundingRule.HalfToEven,
    ];

    private readonly List<string> _out = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Value");
        var expected = File.ReadAllLines(Path.Combine(dir, "ValueReference.expected.txt"), Encoding.UTF8);

        Generate(File.ReadAllLines(Path.Combine(dir, "ValueReference.inputs.txt"), Encoding.UTF8));

        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, _out.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < _out.Count ? _out[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 40)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }

    private void Generate(string[] lines)
    {
        var numbers = new List<NumericValue>();
        var index = 0;
        foreach (var line in lines)
        {
            if (line.StartsWith("#", StringComparison.Ordinal) || line.Length == 0)
            {
                continue;
            }
            var p = "[" + index++ + "] ";
            var arg = line.Substring(2);
            switch (line[0])
            {
                case 's':
                    Casts(p, Parse(arg));
                    break;
                case 'n':
                    var space = arg.IndexOf(" ", StringComparison.Ordinal);
                    var t = TypeNamed(arg.Substring(0, space));
                    var v = (NumericValue)t.GetStringConverter(Rules).ConvertString(StringView.Of(arg.Substring(space + 1))).AsAtomic();
                    numbers.Add(v);
                    Numeric(p, v);
                    break;
                case 'd':
                    Doubles(p, BitConverter.Int64BitsToDouble(unchecked((long)ulong.Parse(arg, NumberStyles.HexNumber, CultureInfo.InvariantCulture))));
                    break;
                case 'f':
                    Floats(p, JavaNumbers.IntBitsToFloat(unchecked((int)uint.Parse(arg, NumberStyles.HexNumber, CultureInfo.InvariantCulture))));
                    break;
                case 'p':
                    Parses(p, arg);
                    break;
                default:
                    throw new ArgumentException(line);
            }
        }
        Pairs(numbers);
        TypesTable();
        CaseMapping();
    }

    private static BuiltInAtomicType TypeNamed(string name) => (BuiltInAtomicType)BuiltInType.GetSchemaTypeByLocalName(name)!;

    private void Casts(string p, string s)
    {
        var us = StringView.Of(s);
        Line(p + "string", () => Quote(s));
        foreach (var t in Types)
        {
            var c = TypeNamed(t).GetStringConverter(Rules);
            Line(p + "cast " + t, () => Show(c.ConvertString(us)));
            Line(p + "validate " + t, () => c.Validate(us)?.ErrorCode ?? "ok");
        }
        Line(p + "normalizeWhitespace", () => Quote(Whitespace.NormalizeWhitespace(us).ToString()));
        Line(p + "collapseWhitespace", () => Quote(Whitespace.CollapseWhitespace(us).ToString()));
        Line(p + "trim", () => Quote(Whitespace.Trim(us).ToString()));
        Line(p + "isAllWhite", () => Bool(Whitespace.IsAllWhite(us)));
        Line(p + "isValidNCName", () => Bool(NameChecker.IsValidNCName(us.CodePoints())));
        Line(p + "isValidNmtoken", () => Bool(NameChecker.IsValidNmtoken(us)));
        Line(p + "isQName", () => Bool(NameChecker.IsQName(us.CodePoints())));
        Line(p + "parseNumber", () => Show(NumericValue.ParseNumber(s)));
        Line(p + "castableAsDecimal", () => Bool(BigDecimalValue.CastableAsDecimal(s)));
        Line(p + "castableAsInteger", () => IntegerValue.CastableAsInteger(us) is { } f ? Quote(f.Message) : "ok");
    }

    private void Numeric(string p, NumericValue v)
    {
        Line(p + "value", () => Show(v));
        Line(p + "negate", () => Show(v.Negate()));
        Line(p + "floor", () => Show(v.Floor()));
        Line(p + "ceiling", () => Show(v.Ceiling()));
        Line(p + "abs", () => Show(v.Abs()));
        for (var scale = -2; scale <= 2; scale++)
        {
            var s = scale;
            Line(p + "round " + Int(s), () => Show(v.Round(s)));
            foreach (var r in RulesInOrder)
            {
                Line(p + "round " + Int(s) + " " + JavaName(r), () => Show(v.Round(s, r)));
            }
        }
        Line(p + "round -20", () => Show(v.Round(-20)));
        Line(p + "signum", () => Int(v.Signum));
        Line(p + "isWholeNumber", () => Bool(v.IsWholeNumber));
        Line(p + "isNegativeZero", () => Bool(v.IsNegativeZero));
        Line(p + "asSubscript", () => Int(v.AsSubscript()));
        Line(p + "effectiveBooleanValue", () => Bool(v.EffectiveBooleanValue()));
        Line(p + "getDoubleValue", () => JavaNumbers.DoubleToString(v.ToDouble()));
        Line(p + "getFloatValue", () => JavaNumbers.FloatToString(v.ToFloat()));
        Line(p + "longValue", () => v.ToLong().ToString(CultureInfo.InvariantCulture));
        Line(p + "getDecimalValue", () => v.ToBigDecimal().ToString());
        Line(p + "getExactDecimalValue", () => v.ToExactBigDecimal().ToString());
        Line(p + "asMapKey", () => Key(v.AsMapKey(40)));
        foreach (var l in new[] { 0L, 1L, -1L, 2147483648L, long.MinValue })
        {
            Line(p + "compareTo " + l.ToString(CultureInfo.InvariantCulture), () => Int(v.CompareTo(l)));
        }
        foreach (var t in NumericTargets)
        {
            Line(p + "convert " + t, () => Show(Rules.GetConverter(v.PrimitiveType, TypeNamed(t))!.Convert(v)));
        }
    }

    private void Pairs(List<NumericValue> numbers)
    {
        for (var i = 0; i < numbers.Count; i++)
        {
            for (var j = 0; j < numbers.Count; j += 2)
            {
                var a = numbers[i];
                var b = numbers[j];
                var p = "[" + Int(i) + "," + Int(j) + "] ";
                if (!a.IsNaN && !b.IsNaN)
                {
                    Line(p + "compareTo", () => Int(a.CompareTo(b)));
                    Line(p + "transitiveCompareTo", () => Int(a.TransitiveCompareTo(b)));
                }
                Line(p + "equals", () => Bool(a.Equals(b)));
                if (a is IntegerValue x && b is IntegerValue y)
                {
                    Line(p + "plus", () => Show(x.Plus(y)));
                    Line(p + "minus", () => Show(x.Minus(y)));
                    Line(p + "times", () => Show(x.Times(y)));
                    Line(p + "div", () => Show(x.Div(y)));
                    Line(p + "mod", () => Show(x.Mod(y)));
                    Line(p + "idiv", () => Show(x.Idiv(y)));
                }
                if (a is DecimalValue && b is DecimalValue)
                {
                    Line(p + "decimalDivide", () => Show(Calculator.DecimalDivide(a, b)));
                }
            }
        }
    }

    private void Doubles(string p, double d)
    {
        var v = new DoubleValue(d);
        Line(p + "Double.toString", () => JavaNumbers.DoubleToString(d));
        Line(p + "value", () => Show(v));
        Line(p + "BigDecimal.valueOf", () => BigDecimal.ValueOf(d).ToString());
        Line(p + "new BigDecimal", () => BigDecimal.FromDouble(d).ToString());
        Line(p + "fromDouble", () => Show(IntegerValue.FromDouble(d)));
        Line(p + "round", () => Show(v.Round(0)));
        Line(p + "round 2", () => Show(v.Round(2)));
        Line(p + "round -2 HALF_TO_EVEN", () => Show(v.Round(-2, RoundingRule.HalfToEven)));
        Line(p + "asMapKey", () => ShortKey(v.AsMapKey(40)));
        Line(p + "float", () => Show(new FloatValue((float)d)));
        Line(p + "reparse", () => Hex(BitConverter.DoubleToInt64Bits(StringToDouble11.Instance.StringToNumber(v.UnicodeStringValue))));
    }

    private void Floats(string p, float f)
    {
        var v = new FloatValue(f);
        Line(p + "Float.toString", () => JavaNumbers.FloatToString(f));
        Line(p + "value", () => Show(v));
        Line(p + "getDecimalValue", () => v.ToBigDecimal().ToString());
        Line(p + "round", () => Show(v.Round(0)));
        Line(p + "round 1", () => Show(v.Round(1)));
        Line(p + "asMapKey", () => ShortKey(v.AsMapKey(40)));
        Line(p + "integer", () => Show(Converter.FloatToInteger.Instance.Convert(v)));
        Line(p + "reparse", () => Show(new StringConverter.StringToFloat(Rules).ConvertString(v.UnicodeStringValue)));
    }

    private void Parses(string p, string s)
    {
        var us = StringView.Of(s);
        Line(p + "string", () => s);
        Line(p + "Double.parseDouble", () => Hex(BitConverter.DoubleToInt64Bits(JavaNumbers.ParseDouble(s))));
        Line(p + "Float.parseFloat", () => Hex(JavaNumbers.FloatToIntBits(JavaNumbers.ParseFloat(s))));
        Line(p + "stringToNumber", () => Hex(BitConverter.DoubleToInt64Bits(StringToDouble11.Instance.StringToNumber(us))));
        Line(p + "xs:double", () => Show(TypeNamed("double").GetStringConverter(Rules).ConvertString(us)));
        Line(p + "xs:float", () => Show(TypeNamed("float").GetStringConverter(Rules).ConvertString(us)));
        Line(p + "xs:decimal", () => Show(BigDecimalValue.MakeDecimalValue(s, true)));
        Line(p + "new BigDecimal", () => BigDecimal.Parse(s).ToString());
        Line(p + "new BigDecimal stripped", () => BigDecimal.Parse(s).StripTrailingZeros().ToString());
        Line(p + "new BigDecimal plain", () => BigDecimal.Parse(s).ToPlainString());
        Line(p + "new BigDecimal hashCode", () => Int(BigDecimal.Parse(s).GetHashCode()));
    }

    private void TypesTable()
    {
        foreach (var t in Types)
        {
            var a = TypeNamed(t);
            Line("type " + t, () => a.DisplayName + " fp=" + Int(a.Fingerprint) + " primitive=" + Int(a.PrimitiveType)
                                    + " isPrimitive=" + Bool(a.IsPrimitiveType) + " abstract=" + Bool(a.IsAbstract)
                                    + " ordered=" + Bool(a.IsOrdered(false)) + "/" + Bool(a.IsOrdered(true)) + " utype=" + UTypeString(a.UType)
                                    + " numeric=" + Bool(a.IsNumericType) + " base=" + a.BaseType!.Name
                                    + " code=" + a.BasicAlphaCode + " ws=" + Int(a.WhitespaceAction)
                                    + " primitiveItemType=" + a.PrimitiveItemType.DisplayName);
            var sb = new StringBuilder();
            foreach (var u in Types)
            {
                sb.Append(SaxonType.IsSubType(a, TypeNamed(u)) ? '1' : '0');
            }
            Line("subtypes " + t, sb.ToString);
        }
    }

    // Every code point that ToUpper or ToLower changes, and a string of all of them.
    private void CaseMapping()
    {
        var all = new StringBuilder();
        for (var cp = 0; cp <= 0x10FFFF; cp++)
        {
            if (cp is >= 0xD800 and <= 0xDFFF)
            {
                continue;
            }
            var text = char.ConvertFromUtf32(cp);
            var s = StringView.Of(text);
            var upper = ToUpper.Transform(s).ToString();
            var lower = ToLower.Transform(s).ToString();
            if (upper != text || lower != text)
            {
                Line("case " + cp.ToString("x", CultureInfo.InvariantCulture), () => Quote(upper) + " " + Quote(lower));
                all.Append(text);
            }
        }
        var a = StringView.Of(all.ToString());
        Line("case all upper", () => Quote(ToUpper.Transform(a).ToString()));
        Line("case all lower", () => Quote(ToLower.Transform(a).ToString()));
    }

    // Formatting, the same as the Java's.

    private static string Show(object r)
    {
        if (r is ValidationFailure f)
        {
            return "FAIL " + f.ErrorCode + " " + Quote(f.Message);
        }
        var v = (AtomicValue)r;
        var s = v.ItemType + " " + Quote(v.StringValue) + " canonical=" + Quote(v.CanonicalLexicalRepresentation.ToString());
        if (!v.IsNaN)
        {
            s += " hash=" + Int(v.GetHashCode());
        }
        return s;
    }

    private static string Key(IAtomicMatchKey k)
    {
        if (ReferenceEquals(k, AtomicSortComparer.CollationKeyNaN))
        {
            return "NaN";
        }
        if (k is Int32MapKey or BigDecimalMapKey)
        {
            return k.GetType().Name + " " + Show(k.AsAtomic()) + " keyhash=" + Int(k.GetHashCode());
        }
        return "self " + Show((AtomicValue)k);
    }

    // As the Java test prints it: the parts in PrimitiveUType order (Java's toString uses HashSet order).
    private static string UTypeString(UType u) => string.Join("|", u.Decompose().Select(p => p.ToDisplayString()));

    private static string ShortKey(IAtomicMatchKey k) =>
        ReferenceEquals(k, AtomicSortComparer.CollationKeyNaN) ? "NaN" : k.GetType().Name + " keyhash=" + Int(k.GetHashCode());

    private static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        for (var i = 0; i < s.Length; i++)
        {
            int c = s[i];
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                c = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }
            if (c is >= 0x20 and < 0x7F && c != '\\')
            {
                sb.Append((char)c);
            }
            else
            {
                sb.Append("\\u{").Append(c.ToString("X", CultureInfo.InvariantCulture)).Append('}');
            }
        }
        return sb.Append('"').ToString();
    }

    private static string Bool(bool b) => b ? "true" : "false";

    private static string Int(long i) => i.ToString(CultureInfo.InvariantCulture);

    private static string Hex(long bits) => unchecked((ulong)bits).ToString("x", CultureInfo.InvariantCulture);

    private static string Hex(int bits) => unchecked((uint)bits).ToString("x", CultureInfo.InvariantCulture);

    // Java's name for a rounding rule: HALF_TO_EVEN for HalfToEven.
    private static string JavaName(RoundingRule r)
    {
        var sb = new StringBuilder();
        foreach (var c in r.ToString())
        {
            if (char.IsUpper(c) && sb.Length > 0)
            {
                sb.Append('_');
            }
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    private void Line(string op, Func<string> f)
    {
        string r;
        try
        {
            r = f();
        }
#pragma warning disable CA1031 // The Java prints EXC for any exception; so does this.
        catch (Exception)
#pragma warning restore CA1031
        {
            r = "EXC";
        }
        _out.Add(op + "\t" + r);
    }

    private static string Parse(string line)
    {
        var sb = new StringBuilder();
        for (var k = 0; k < line.Length;)
        {
            if (string.CompareOrdinal(line, k, "\\u{", 0, 3) == 0)
            {
                var close = line.IndexOf('}', k);
                var cp = int.Parse(line.Substring(k + 3, close - k - 3), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                sb.Append(char.ConvertFromUtf32(cp));
                k = close + 1;
            }
            else
            {
                sb.Append(line[k]);
                k++;
            }
        }
        return sb.ToString();
    }
}
