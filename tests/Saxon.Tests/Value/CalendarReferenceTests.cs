// New in the port: checks the date, time, duration and QName values against Saxon-HE's own Java.
// tools/reference/CalendarReference.java runs the Java net.sf.saxon.value and net.sf.saxon.type
// classes on CalendarReference.inputs.txt and wrote what they answer to
// CalendarReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same operations on the port, in the same order and format, and expects the same
// answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Value;

public class CalendarReferenceTests
{
    private static readonly ConversionRules Rules = ConversionRules.Default;

    private static readonly CodepointCollator Coll = CodepointCollator.Instance;

    private static readonly string[] Targets =
    [
        "string", "untypedAtomic", "boolean", "decimal", "integer", "double", "float", "anyURI", "hexBinary",
        "duration", "dayTimeDuration", "yearMonthDuration", "dateTime", "dateTimeStamp", "date", "time",
        "gYear", "gYearMonth", "gMonth", "gMonthDay", "gDay", "QName", "NOTATION",
    ];

    private static readonly int[] Timezones = [0, 330, -840, 840, -300, CalendarValue.NoTimezone];

    // Java's names for the components, in the Java enum's order.
    private static readonly (AccessorComponent Component, string JavaName)[] Components =
    [
        (AccessorComponent.Year, "YEAR"), (AccessorComponent.Month, "MONTH"), (AccessorComponent.Day, "DAY"),
        (AccessorComponent.Hours, "HOURS"), (AccessorComponent.Minutes, "MINUTES"),
        (AccessorComponent.Seconds, "SECONDS"), (AccessorComponent.Timezone, "TIMEZONE"),
        (AccessorComponent.LocalName, "LOCALNAME"), (AccessorComponent.Namespace, "NAMESPACE"),
        (AccessorComponent.Prefix, "PREFIX"), (AccessorComponent.WholeSeconds, "WHOLE_SECONDS"),
    ];

    private static readonly INamespaceResolver Resolver = new TestResolver();

    private readonly List<string> _out = [];

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Value");
        var expected = File.ReadAllLines(Path.Combine(dir, "CalendarReference.expected.txt"), Encoding.UTF8);

        Generate(File.ReadAllLines(Path.Combine(dir, "CalendarReference.inputs.txt"), Encoding.UTF8));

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
        var values = new List<AtomicValue>();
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
                case 'v':
                    var space = arg.IndexOf(" ", StringComparison.Ordinal);
                    var t = arg.Substring(0, space);
                    var lexical = StringView.Of(arg.Substring(space + 1));
                    IConversionResult? made;
                    try
                    {
                        made = TypeNamed(t).GetStringConverter(Rules).ConvertString(lexical);
                    }
#pragma warning disable CA1031 // As the Java: an exception here is reported on the "make" line.
                    catch (Exception)
#pragma warning restore CA1031
                    {
                        made = null;
                    }
                    Line(p + "make " + t, () => Show(made!));
                    if (made is AtomicValue v)
                    {
                        values.Add(v);
                        if (v is CalendarValue c)
                        {
                            Calendar(p, c);
                        }
                        else
                        {
                            Duration(p, (DurationValue)v);
                        }
                        Conversions(p, v);
                    }
                    break;
                case 'q':
                    var parts = arg.Split(' ');
                    var prefix = parts[0] == "-" ? "" : parts[0];
                    var uri = parts[1] == "-" ? NamespaceUri.Null : NamespaceUri.Of(parts[1]);
                    var local = parts[2];
                    Line(p + "make QName", () => Show(new QNameValue(prefix, uri, local, BuiltInAtomicType.QName, true)));
                    Line(p + "make NOTATION", () => Show(new NotationValue(prefix, uri, local, true)));
                    try
                    {
                        var q = new QNameValue(prefix, uri, local, BuiltInAtomicType.QName, true);
                        values.Add(q);
                        QName(p, q);
                        Conversions(p, q);
                    }
                    catch (Sagain.Trans.XPathException)
                    {
                        // already reported
                    }
                    break;
                case 's':
                    Strings(p, arg);
                    break;
                default:
                    throw new ArgumentException(line);
            }
        }
        Pairs(values);
    }

    private static BuiltInAtomicType TypeNamed(string name) => (BuiltInAtomicType)BuiltInType.GetSchemaTypeByLocalName(name)!;

    private void Calendar(string p, CalendarValue c)
    {
        ComponentsOf(p, c);
        Line(p + "toDateTime", () => Show(c.ToDateTime()));
        Line(p + "hasTimezone", () => Bool(c.HasTimezone));
        foreach (var tz in Timezones)
        {
            Line(p + "adjust " + Int(tz), () => Show(c.AdjustTimezone(tz)));
        }
        Line(p + "adjust PT1H30M", () => Show(c.AdjustTimezone(new DayTimeDurationValue(BigDecimal.ValueOf(5400)))));
        Line(p + "adjust PT1H30M10S", () => Show(c.AdjustTimezone(new DayTimeDurationValue(BigDecimal.ValueOf(5410)))));
        Line(p + "adjust PT15H", () => Show(c.AdjustTimezone(new DayTimeDurationValue(BigDecimal.ValueOf(54000)))));
        Line(p + "removeTimezone", () => Show(c.RemoveTimezone()));
        Keys(p, c);
        Line(p + "identityHash", () => Int(c.IdentityHashCode()));
        Line(p + "identical self", () => Bool(c.IsIdentical(c)));
        if (c is DateTimeValue dt)
        {
            Line(p + "schemaHash", () => Int(dt.GetSchemaComparable().GetHashCode()));
            Line(p + "julianInstant", () => dt.ToJulianInstant().ToString());
            Line(p + "secondsSinceEpoch", () => dt.SecondsSinceEpoch().ToString());
            Line(p + "toDateValue", () => Show(dt.ToDateValue()));
            Line(p + "toTimeValue", () => Show(dt.ToTimeValue()));
            Line(p + "splitSeconds", () => JavaArray(DateTimeValue.SplitSeconds(dt.Second)));
        }
        else if (c is TimeValue t)
        {
            Line(p + "schemaHash", () => Int(t.GetSchemaComparable().GetHashCode()));
            Line(p + "splitSecond", () => JavaArray(TimeValue.SplitSecond(t.Second)));
        }
        else
        {
            var g = (GDateValue)c;
            Line(p + "schemaHash", () => Int(g.GetSchemaComparable().GetHashCode()));
            int y = g.Year, m = g.Month, d = g.Day;
            Line(p + "julianDay", () => Int(DateValue.GetJulianDayNumber(y, m, d)));
            Line(p + "fromJulianDay", () => Show(DateValue.DateFromJulianDayNumber(DateValue.GetJulianDayNumber(y, m, d))));
            Line(p + "dayOfWeek", () => Int(DateValue.GetDayOfWeek(y, m, d)));
            Line(p + "dayWithinYear", () => Int(DateValue.GetDayWithinYear(y, m, d)));
            Line(p + "weekNumberWithinMonth", () => Int(DateValue.GetWeekNumberWithinMonth(y, m, d)));
            Line(p + "tomorrow", () => Show(DateValue.Tomorrow(y, m, d)));
            Line(p + "yesterday", () => Show(DateValue.Yesterday(y, m, d)));
            if (y >= 1 && y <= 9999)
            {
                Line(p + "weekNumber", () => Int(DateValue.GetWeekNumber(y, m, d)));
            }
        }
    }

    private void Duration(string p, DurationValue d)
    {
        ComponentsOf(p, d);
        Line(p + "signum", () => Int(d.Signum));
        Line(p + "parts", () => Int(d.Years) + " " + Int(d.Months) + " " + Int(d.Days) + " " + Int(d.Hours) + " "
            + Int(d.Minutes) + " " + d.Seconds + " " + Int(d.TotalMonths) + " " + d.TotalSeconds);
        Line(p + "dhms", () => "[" + string.Join(", ", d.GetDaysHoursMinutesAndSeconds().Select(x => x.ToString())) + "]");
        Line(p + "negate", () => Show(d.Negate()));
        foreach (var f in new long[] { 2, -3, 40000, 0 })
        {
            Line(p + "multiply long " + Int(f), () => Show(d.Multiply(f)));
        }
        foreach (var f in new[] { 1.5, -0.25, 1e10, 0.1, double.NaN, double.PositiveInfinity })
        {
            Line(p + "multiply double " + JavaNumbers.DoubleToString(f), () => Show(d.Multiply(f)));
        }
        foreach (var f in new[] { "0.5", "-2.25", "3" })
        {
            Line(p + "multiply decimal " + f, () => Show(d.Multiply(BigDecimal.Parse(f))));
        }
        foreach (var f in new[] { 2, 3, 0, -0.5, 0.1, double.NaN, double.PositiveInfinity })
        {
            Line(p + "divide " + JavaNumbers.DoubleToString(f), () => Show(d.Divide(f)));
        }
        Keys(p, d);
        Line(p + "schemaHash", () => Int(d.GetSchemaComparable().GetHashCode()));
        Line(p + "identical self", () => Bool(d.IsIdentical(d)));
        if (d is DayTimeDurationValue dt)
        {
            Line(p + "lengthInSeconds", () => JavaNumbers.DoubleToString(dt.LengthInSeconds));
            Line(p + "lengthInMicroseconds", () => Int(dt.LengthInMicroseconds));
        }
    }

    private void QName(string p, QNameValue q)
    {
        foreach (var (c, name) in Components.Where(x => x.Component is AccessorComponent.LocalName
                     or AccessorComponent.Namespace or AccessorComponent.Prefix))
        {
            Line(p + "component " + name, () => ShowOrNull(q.GetComponent(c)));
        }
        Line(p + "component YEAR", () => ShowOrNull(q.GetComponent(AccessorComponent.Year)));
        Line(p + "names", () => q.ClarkName + " " + q.EQName + " " + q.Show());
        Keys(p, q);
    }

    private void ComponentsOf(string p, AtomicValue v)
    {
        foreach (var (c, name) in Components)
        {
            Line(p + "component " + name, () => ShowOrNull(v.GetComponent(c)));
        }
    }

    private void Keys(string p, AtomicValue v)
    {
        Line(p + "matchKey 60", () => ShowOrNull((AtomicValue?)v.GetXPathMatchKey(Coll, 60, 31)));
        Line(p + "matchKey missing", () => ShowOrNull((AtomicValue?)v.GetXPathMatchKey(Coll, CalendarValue.MissingTimezone, 31)));
        Line(p + "comparable31", () => Comparable(v.GetXPathComparable(Coll, 60, 31)));
        Line(p + "comparable40", () => Comparable(v.GetXPathComparable(Coll, -60, 40)));
        if (v is not QualifiedNameValue)
        {
            Line(p + "mapKeyHash", () => Int(v.AsMapKey(40)!.GetHashCode()));
        }
    }

    private void Conversions(string p, AtomicValue v)
    {
        foreach (var t in Targets)
        {
            Line(p + "convert " + t, () =>
            {
                var c = Rules.GetConverter(v.ItemType, TypeNamed(t));
                return c is null ? "none" : Show(c.Convert(v));
            });
        }
    }

    private void Strings(string p, string s)
    {
        var us = StringView.Of(s);
        Line(p + "string", () => Quote(s));
        Line(p + "calendar", () => Show(CalendarValue.MakeCalendarValue(us, Rules)));
        Line(p + "QName", () => Show(((StringConverter)TypeNamed("QName").GetStringConverter(Rules).SetNamespaceResolver(Resolver)).ConvertString(us)));
        Line(p + "NOTATION", () => Show(((StringConverter)TypeNamed("NOTATION").GetStringConverter(Rules).SetNamespaceResolver(Resolver)).ConvertString(us)));
        Line(p + "QName validate", () => TypeNamed("QName").ValidateContent(us, Resolver, Rules)?.ErrorCode ?? "ok");
        var xsd10 = Rules.Copy();
        xsd10.AllowYearZero = false;
        Line(p + "date xsd10", () => Show(TypeNamed("date").GetStringConverter(xsd10).ConvertString(us)));
        Line(p + "dateTime xsd10", () => Show(TypeNamed("dateTime").GetStringConverter(xsd10).ConvertString(us)));
        Line(p + "gYear xsd10", () => Show(TypeNamed("gYear").GetStringConverter(xsd10).ConvertString(us)));
    }

    private void Pairs(List<AtomicValue> values)
    {
        var durations = values.OfType<DurationValue>().ToList();
        for (var i = 0; i < values.Count; i++)
        {
            var a = values[i];
            var p = "(" + i + ") ";
            for (var j = 0; j < values.Count; j++)
            {
                var b = values[j];
                if (!ReferenceEquals(a.PrimitiveType, b.PrimitiveType))
                {
                    continue;
                }
                var q = p + "(" + j + ") ";
                Line(q + "equals", () => Bool(a.Equals(b)));
                Line(q + "identical", () => Bool(a.IsIdentical(b)));
                Line(q + "mapKeyEquals", () => Bool(a.AsMapKey(40)!.Equals(b.AsMapKey(40))));
                Line(q + "compare40", () =>
                {
                    var ca = a.GetXPathComparable(Coll, 60, 40);
                    var cb = b.GetXPathComparable(Coll, 60, 40);
                    return ca is null || cb is null ? "null" : Int(ca.CompareTo(cb));
                });
                if (a is CalendarValue calA && b is CalendarValue calB)
                {
                    Line(q + "compare 60", () => Int(calA.CompareTo(calB, 60)));
                    Line(q + "compare missing", () => Int(calA.CompareTo(calB, CalendarValue.MissingTimezone)));
                    Line(q + "subtract", () => Show(calA.Subtract(calB, CalendarValue.MissingTimezone)));
                    Line(q + "schemaCompare", () => Int(SchemaCompare(calA, calB)));
                }
                else if (a is DurationValue da && b is DurationValue db)
                {
                    Line(q + "schemaCompare", () => Int(da.GetSchemaComparable().CompareTo(db.GetSchemaComparable())));
                    Line(q + "add", () => Show(da.Add(db)));
                    Line(q + "subtract", () => Show(da.Subtract(db)));
                    Line(q + "divide", () => Show(da.Divide(db)));
                }
            }
            if (a is CalendarValue c)
            {
                for (var k = 0; k < durations.Count; k++)
                {
                    var d = durations[k];
                    Line(p + "add {" + k + "}", () => Show(c.Add(d)));
                }
            }
        }
    }

    private static int SchemaCompare(CalendarValue a, CalendarValue b) => a switch
    {
        DateTimeValue x => x.GetSchemaComparable().CompareTo(((DateTimeValue)b).GetSchemaComparable()),
        TimeValue x => x.GetSchemaComparable().CompareTo(((TimeValue)b).GetSchemaComparable()),
        _ => ((GDateValue)a).GetSchemaComparable().CompareTo(((GDateValue)b).GetSchemaComparable()),
    };

    // Formatting, the same as the Java's.

    private static string Comparable(IXPathComparable? c) => c is null ? "null" : Show((AtomicValue)c);

    private static string ShowOrNull(AtomicValue? v) => v is null ? "null" : Show(v);

    private static string Show(object r)
    {
        if (r is ValidationFailure f)
        {
            return "FAIL " + f.ErrorCode + " " + Quote(f.Message);
        }
        var v = (AtomicValue)r;
        var s = v.ItemType + " " + Quote(v.StringValue) + " canonical=" + Quote(v.CanonicalLexicalRepresentation.ToString());
        // As the Java: a QName's Java hash code changes from run to run, so it isn't printed.
        if (!v.IsNaN && v is not QualifiedNameValue)
        {
            s += " hash=" + Int(v.GetHashCode());
        }
        return s;
    }

    private static string JavaArray(int[] a) => "[" + string.Join(", ", a.Select(x => Int(x))) + "]";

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

    // The same bindings as the Java's: a default namespace, x and y (to the same URI), and xml.
    private sealed class TestResolver : INamespaceResolver
    {
        private readonly SortedDictionary<string, NamespaceUri> _map = new(StringComparer.Ordinal)
        {
            [""] = NamespaceUri.Of("http://default.example/"),
            ["x"] = NamespaceUri.Of("http://x.example/"),
            ["y"] = NamespaceUri.Of("http://x.example/"),
            ["xml"] = NamespaceUri.Xml,
        };

        public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault)
        {
            if (prefix.Length == 0 && !useDefault)
            {
                return NamespaceUri.Null;
            }
            return _map.TryGetValue(prefix, out var uri) ? uri : null;
        }

        public IEnumerable<string> Prefixes() => _map.Keys;
    }
}
