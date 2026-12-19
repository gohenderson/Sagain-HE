// New in the port: checks the names, namespaces and attributes against Saxon-HE's own Java.
// tools/reference/OmReference.java runs the Java net.sf.saxon.om classes on
// OmReference.inputs.txt, and on operations chosen by a small pseudo-random generator, and wrote
// what they answer to OmReference.expected.txt (CI's Java job checks that file is still what the
// Java says). This runs the same operations on the port, in the same order and format, with the
// same generator, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Tests.Om;

public class OmReferenceTests
{
    private static readonly NamespaceUri DefaultNs = NamespaceUri.Of("http://default.example/");

    private static readonly NamespaceMap Resolver = NamespaceMap.Empty
        .Put(string.Empty, DefaultNs)
        .Put("x", NamespaceUri.Of("http://x.example/"))
        .Put("y", NamespaceUri.Of("http://x.example/"));

    private static readonly string[] Prefixes = ["", "a", "b", "c", "aa", "p", "q", "Z", "ä", "xml", "x", "xmlns"];

    private static readonly NamespaceUri[] Uris =
    [
        NamespaceUri.Null, NamespaceUri.Of("http://a.example/"), NamespaceUri.Of("http://b.example/"),
        NamespaceUri.Of("http://c.example/"), NamespaceUri.Xml, NamespaceUri.Schema, NamespaceUri.Saxon,
    ];

    private static readonly string[] Locals = ["a", "b", "id", "lang", "string", "space", "été", "x-y", "base"];

    private static readonly ISimpleType[] Types = [BuiltInAtomicType.UntypedAtomic, BuiltInAtomicType.String, BuiltInAtomicType.Id];

    private readonly List<string> _out = [];

    private ulong _state = 20261205UL;

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Om");
        var expected = File.ReadAllLines(Path.Combine(dir, "OmReference.expected.txt"), Encoding.UTF8);

        Generate(File.ReadAllLines(Path.Combine(dir, "OmReference.inputs.txt"), Encoding.UTF8));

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

    // The Java's 64-bit linear congruential generator.
    private int Next(int n)
    {
        _state = unchecked((_state * 6364136223846793005UL) + 1442695040888963407UL);
        return (int)((_state >> 33) % (ulong)n);
    }

    private void Generate(string[] lines)
    {
        var inputs = new List<string>();
        foreach (var line in lines)
        {
            if (line.StartsWith("#", StringComparison.Ordinal) || line.Length == 0)
            {
                continue;
            }
            inputs.Add(line.Replace("\\t", "\t").Replace("\\s", " "));
        }
        var pool = new NamePool();
        for (var i = 0; i < inputs.Count; i++)
        {
            Strings("[" + I(i) + "] ", inputs[i], pool);
        }
        Names(pool);
        PrefixPoolChecks();
        NamespaceMaps();
        AttributeMaps(pool);
    }

    // ---- Strings: QNameParser, Clark names and EQNames, and the name pool

    private void Strings(string p, string s, NamePool pool)
    {
        var plain = new QNameParser(Resolver);
        var eq31 = plain.WithAcceptEQName(true, 31);
        var eq40 = plain.WithAcceptEQName(true, 40);
        var codes = eq40.WithErrorOnBadSyntax("FOCA0002").WithErrorOnUnresolvedPrefix("FONS0004");
        // The Java uses XQueryParser.Unescaper (query isn't ported yet); the inputs only need &amp;.
        var unescaping = eq31.WithUnescaper(u => u.Replace("&amp;", "&"));
        Line(p + "parse", () => Show(plain.Parse(s, DefaultNs)));
        Line(p + "parse no default", () => Show(plain.Parse(s, NamespaceUri.Null)));
        Line(p + "parse eq31", () => Show(eq31.Parse(s, DefaultNs)));
        Line(p + "parse eq40", () => Show(eq40.Parse(s, DefaultNs)));
        Line(p + "parse codes", () => Show(codes.Parse(s, DefaultNs)));
        Line(p + "parse unescaping", () => Show(unescaping.Parse(s, DefaultNs)));
        Line(p + "fromClarkName", () => Show(FingerprintedQName.FromClarkName(s)));
        Line(p + "fromEQName", () => Show(FingerprintedQName.FromEQName(s)));
        Line(p + "allocateClarkName", () =>
        {
            var fp = pool.AllocateClarkName(s);
            return I(fp) + " clark=" + Quote(pool.GetClarkName(fp)) + " eq=" + Quote(pool.GetEQName(fp))
                + " display=" + Quote(pool.GetDisplayName(fp)) + " local=" + Quote(pool.GetLocalName(fp))
                + " uri=" + Quote(pool.GetUri(fp).ToString())
                + " again=" + I(pool.AllocateClarkName(s))
                + " lookup=" + I(pool.GetFingerprint(pool.GetUri(fp), pool.GetLocalName(fp)))
                + " prefixed=" + B(NamePool.IsPrefixed(fp)) + "," + B(NamePool.IsPrefixed(fp | (3 << 20)));
        });
        Line(p + "lookup unallocated", () => I(pool.GetFingerprint(NamespaceUri.Of("http://unallocated.example/"), s)));
    }

    // ---- Node names

    private void Names(NamePool pool)
    {
        string[][] triples =
        [
            ["", "", "a"], ["", "", "id"], ["p", "http://a.example/", "a"], ["q", "http://a.example/", "a"],
            ["", "http://a.example/", "a"], ["xml", "http://www.w3.org/XML/1998/namespace", "id"],
            ["xml", "http://www.w3.org/XML/1998/namespace", "lang"], ["xs", "http://www.w3.org/2001/XMLSchema", "string"],
            ["", "http://www.w3.org/2001/XMLSchema", "string"], ["saxon", "http://saxon.sf.net/", "line-number"],
            ["", "", "été"], ["p", "http://b.example/", "id"],
        ];
        var other = new NamePool();
        other.AllocateClarkName("{http://other.example/}filler");
        var labels = new List<string>();
        var names = new List<INodeName>();
        for (var i = 0; i < triples.Length; i++)
        {
            var prefix = triples[i][0];
            var uri = NamespaceUri.Of(triples[i][1]);
            var local = triples[i][2];
            labels.Add(I(i) + " plain");
            names.Add(new FingerprintedQName(prefix, uri, local));
            labels.Add(I(i) + " pooled");
            names.Add(new FingerprintedQName(prefix, uri, local, pool));
            labels.Add(I(i) + " sqname-pooled");
            names.Add(new FingerprintedQName(new StructuredQName(prefix, uri, local), pool));
            labels.Add(I(i) + " coded");
            names.Add(new CodedName(pool.AllocateFingerprint(uri, local), prefix, pool));
            labels.Add(I(i) + " coded-other");
            names.Add(new CodedName(other.AllocateFingerprint(uri, local), prefix, other));
            if (uri.IsEmpty)
            {
                labels.Add(I(i) + " nons");
                names.Add(new NoNamespaceName(local));
                labels.Add(I(i) + " nons-coded");
                names.Add(new NoNamespaceName(local, pool.AllocateFingerprint(uri, local)));
            }
        }
        NamespaceUri[] testUris = [NamespaceUri.Null, NamespaceUri.Of("http://a.example/"), NamespaceUri.Xml, NamespaceUri.Schema];
        for (var i = 0; i < names.Count; i++)
        {
            var n = names[i];
            var p = "name " + labels[i] + " ";
            Line(p + "parts", () => Quote(n.Prefix) + " " + Quote(n.NamespaceUri.ToString()) + " "
                + Quote(n.Uri) + " " + Quote(n.LocalPart) + " " + Quote(n.DisplayName) + " " + Quote(n.ToString()));
            Line(p + "structured", () => Show(n.StructuredQName));
            Line(p + "binding", () => n.NamespaceBinding + " xml=" + B(n.NamespaceBinding.IsXmlNamespace)
                + " undecl=" + B(n.NamespaceBinding.IsDefaultUndeclaration));
            Line(p + "hasURI", () =>
            {
                var sb = new StringBuilder();
                foreach (var u in testUris)
                {
                    sb.Append(n.HasUri(u) ? 'T' : 'F');
                }
                return sb.ToString();
            });
            Line(p + "fingerprint", () => B(n.HasFingerprint) + " " + I(n.Fingerprint));
        }
        for (var i = 0; i < triples.Length; i++)
        {
            var uri = NamespaceUri.Of(triples[i][1]);
            var f = new FingerprintedQName(triples[i][0], uri, triples[i][2]);
            Line("obtain " + I(i), () =>
            {
                var a = f.ObtainFingerprint(pool);
                return I(a) + " " + B(f.HasFingerprint) + " " + I(f.Fingerprint) + " " + I(f.ObtainFingerprint(other));
            });
            if (uri.IsEmpty)
            {
                var nn = new NoNamespaceName(triples[i][2]);
                Line("obtain nons " + I(i), () =>
                {
                    var a = nn.ObtainFingerprint(pool);
                    return I(a) + " " + B(nn.HasFingerprint) + " " + I(nn.Fingerprint) + " " + I(nn.ObtainFingerprint(other));
                });
            }
        }
        for (var i = 0; i < names.Count; i++)
        {
            var eq = new StringBuilder();
            var id = new StringBuilder();
            var hashOk = true;
            var idHashOk = true;
            for (var j = 0; j < names.Count; j++)
            {
                var a = names[i];
                var b = names[j];
                var e = a.Equals(b);
                var d = a.IsIdentical(b);
                eq.Append(e ? 'T' : 'F');
                id.Append(d ? 'T' : 'F');
                if (e && b.Equals(a) && a.GetHashCode() != b.GetHashCode())
                {
                    hashOk = false;
                }
                if (d && b.IsIdentical(a) && a.IdentityHashCode() != b.IdentityHashCode())
                {
                    idHashOk = false;
                }
            }
            var h = hashOk;
            var ih = idHashOk;
            Line("equals " + labels[i], eq.ToString);
            Line("identical " + labels[i], id.ToString);
            Line("hashes " + labels[i], () => B(h) + " " + B(ih));
        }
        Line("xml:id name", () => StandardNames.XmlIdName.DisplayName + " " + I(StandardNames.XmlIdName.Fingerprint));
        Line("suggest", () =>
        {
            var sp = new NamePool();
            var before = Str(sp.SuggestPrefixForUri(NamespaceUri.Of("http://a.example/"))) + " " + Str(sp.SuggestPrefixForUri(NamespaceUri.Xml));
            sp.SuggestPrefix("a", NamespaceUri.Of("http://a.example/"));
            sp.SuggestPrefix("b", NamespaceUri.Of("http://a.example/"));
            return before + " " + Str(sp.SuggestPrefixForUri(NamespaceUri.Of("http://a.example/")));
        });
        Line("unallocated", () =>
        {
            var sp = new NamePool();
            return Str(sp.GetUnprefixedQName(5000)) + " " + Str(sp.GetStructuredQName(1024)) + " "
                + Show(sp.GetUnprefixedQName(0x300000 | StandardNames.XmlId));
        });
        Line("many names", () =>
        {
            var sp = new NamePool();
            var last = 0;
            for (var i = 0; i < 5000; i++)
            {
                last = sp.AllocateFingerprint(NamespaceUri.Of("http://many.example/"), "n" + I(i));
            }
            return I(last) + " " + sp.GetLocalName(last) + " " + sp.GetLocalName(1024) + " " + sp.GetLocalName(3071)
                + " " + I(sp.GetFingerprint(NamespaceUri.Of("http://many.example/"), "n2047"));
        });
    }

    // ---- Prefix pool

    private void PrefixPoolChecks()
    {
        var pp = new PrefixPool();
        string[] prefixes = ["", "a", "b", "a", "c", "d", "e", "f", "g", "h", "b", "i", "j", "", "k", "a", "l"];
        var codes = new StringBuilder();
        foreach (var s in prefixes)
        {
            codes.Append(I(pp.ObtainPrefixCode(s))).Append(' ');
        }
        Line("prefix codes", codes.ToString);
        for (var i = -1; i < 16; i++)
        {
            var c = i;
            Line("prefix " + I(i), () => Quote(pp.GetPrefix(c)));
        }
        pp.Condense();
        Line("prefix after condense", () => Quote(pp.GetPrefix(3)) + " " + I(pp.ObtainPrefixCode("c")) + " " + I(pp.ObtainPrefixCode("m"))
            + " " + Quote(pp.GetPrefix(13)));
        Line("prefix limit", () =>
        {
            var big = new PrefixPool();
            for (var i = 0; i < 3000; i++)
            {
                try
                {
                    big.ObtainPrefixCode("p" + I(i));
                }
                catch (InvalidOperationException)
                {
                    return "limit at " + I(i) + " " + big.GetPrefix(2046) + " " + I(big.ObtainPrefixCode("p5"));
                }
            }
            return "no limit";
        });
    }

    // ---- Namespace maps

    private NamespaceUri Uri() => Uris[Next(Uris.Length)];

    private string Prefix() => Prefixes[Next(Prefixes.Length)];

    private void NamespaceMaps()
    {
        var std = NamespaceMap.StandardQueryNamespaces;
        Line("standard", () => Show(std));
        Line("standard lookups", () => Str(std.GetUriForPrefix("fn", true)) + " " + Str(std.GetUriForPrefix("xq", false)) + " "
            + Str(std.GetUriForPrefix(string.Empty, true)) + " " + Str(std.GetUriForPrefix("nope", true)));
        Line("empty", () => Show(NamespaceMap.Empty) + " | " + Show(NamespaceDeltaMap.Empty));
        var m = NamespaceMap.Empty;
        var d = NamespaceDeltaMap.Empty;
        for (var step = 0; step < 4000; step++)
        {
            var p = "ns " + I(step) + " ";
            var op = Next(14);
            var before = m;
            switch (op)
            {
                case 0 or 1 or 2:
                    {
                        var pr = Prefix();
                        var u = Uri();
                        var name = op == 0 ? "put" : op == 1 ? "remove" : "bind";
                        try
                        {
                            m = op == 0 ? m.Put(pr, u) : op == 1 ? m.Remove(pr) : m.Bind(pr, u);
                            Line(p + name + " " + Quote(pr) + " " + u, () => string.Empty);
                        }
                        catch (ArgumentException)
                        {
                            Line(p + name + " " + Quote(pr) + " " + u, () => "EXC");
                        }
                        break;
                    }
                case 3 or 4:
                    {
                        var pr = Prefix();
                        var u = Uri();
                        try
                        {
                            d = op == 3 ? d.Put(pr, u) : d.Remove(pr);
                            Line(p + (op == 3 ? "delta put " : "delta remove ") + Quote(pr) + " " + u, () => string.Empty);
                        }
                        catch (ArgumentException)
                        {
                            Line(p + (op == 3 ? "delta put " : "delta remove ") + Quote(pr) + " " + u, () => "EXC");
                        }
                        var dd = d;
                        Line(p + "delta", () => Show(dd));
                        continue;
                    }
                case 5:
                    {
                        var dd = d;
                        var mm = m;
                        Line(p + "applyDifferences", () =>
                        {
                            var r = mm.ApplyDifferences(dd);
                            return Show(r) + Same(r, mm);
                        });
                        break;
                    }
                case 6:
                    {
                        NamespaceMap other;
                        if (Next(2) == 0)
                        {
                            other = d;
                        }
                        else
                        {
                            var pr = Prefix();
                            var u = Uri();
                            try
                            {
                                other = NamespaceMap.Of(pr, u);
                            }
                            catch (ArgumentException)
                            {
                                Line(p + "of " + Quote(pr) + " " + u, () => "EXC");
                                continue;
                            }
                        }
                        var mm = m;
                        Line(p + "putAll " + Show(other), () =>
                        {
                            var r = mm.PutAll(other);
                            return Show(r) + Same(r, mm) + (ReferenceEquals(r, other) ? " (other)" : string.Empty);
                        });
                        break;
                    }
                case 7:
                    {
                        var other = Next(2) == 0 ? d : RandomMap();
                        var undecl = Next(2) == 0;
                        var mm = m;
                        Line(p + "getDifferences " + B(undecl) + " " + Show(other), () => JavaArray(mm.GetDifferences(other, undecl))
                            + " | " + JavaArray(other.GetDifferences(mm, undecl)));
                        break;
                    }
                case 8:
                    {
                        var pr = Prefix();
                        var mm = m;
                        Line(p + "lookup " + Quote(pr), () => Str(mm.GetUriForPrefix(pr, true)) + " " + Str(mm.GetUriForPrefix(pr, false))
                            + " " + Str(mm.GetNamespaceUri(pr)) + " " + mm.DefaultNamespace);
                        break;
                    }
                case 9:
                    m = RandomMap();
                    Line(p + "new", () => string.Empty);
                    break;
                case 10:
                    {
                        INamespaceBindingSet set = Next(2) == 0 ? d : new NamespaceBinding(Prefix(), Uri());
                        var mm = m;
                        Line(p + "addAll " + (set is NamespaceBinding ? set.ToString() : Show((NamespaceMap)set)), () =>
                        {
                            var r = mm.AddAll(set);
                            return Show(r) + Same(r, mm);
                        });
                        break;
                    }
                case 11:
                    {
                        var dd = d;
                        Line(p + "delta withoutUndeclarations", () =>
                        {
                            var r = dd.WithoutUndeclarations();
                            return Show(r) + Same(r, dd);
                        });
                        break;
                    }
                case 12:
                    {
                        var mm = m;
                        var other = Next(2) == 0 ? RandomMap() : NamespaceMap.Empty.PutAll(mm);
                        Line(p + "equals " + Show(other), () => B(mm.Equals(other)) + " " + B(other.Equals(mm))
                            + " " + B(!mm.Equals(other) || mm.GetHashCode() == other.GetHashCode()));
                        break;
                    }
                default:
                    {
                        var dd = d;
                        var pr = Prefix();
                        Line(p + "delta lookup " + Quote(pr), () => Str(dd.GetUriForPrefix(pr, true)) + " " + Str(dd.GetNamespaceUri(pr))
                            + " " + B(dd.AllowsNamespaceUndeclarations));
                        break;
                    }
            }
            var m2 = m;
            Line(p + "map", () => Show(m2) + Same(m2, before));
            if (m.Count > 8 && Next(3) == 0)
            {
                m = NamespaceMap.Empty;
            }
            if (d.Count > 6 && Next(3) == 0)
            {
                d = NamespaceDeltaMap.Empty;
            }
        }
    }

    private NamespaceMap RandomMap()
    {
        var n = Next(6);
        var list = new List<NamespaceBinding>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < n; i++)
        {
            var pr = Prefix();
            var u = Uri();
            if (pr == "xml" || u == NamespaceUri.Xml || !used.Add(pr))
            {
                continue;
            }
            list.Add(new NamespaceBinding(pr, u));
        }
        return new NamespaceMap(list);
    }

    private static string Same(object a, object b) => ReferenceEquals(a, b) ? " (same)" : string.Empty;

    private static string Show(NamespaceMap m)
    {
        var bindings = new StringBuilder();
        foreach (var b in m)
        {
            bindings.Append(b).Append(';');
        }
        return m.GetType().Name + " {" + m + "} size=" + I(m.Count) + " empty=" + B(m.IsEmpty)
            + " default=" + m.DefaultNamespace + " prefixes=" + JavaList(m.Prefixes()) + " arrays="
            + JavaList(m.PrefixArray.ToArray()) + JavaList(m.UriArray.ToArray())
            + " bindings=" + bindings + " " + JavaArray(m.GetNamespaceBindings());
    }

    // ---- Attribute maps

    private INodeName RandomName(NamePool pool)
    {
        var local = Locals[Next(Locals.Length)];
        var k = Next(10);
        return k switch
        {
            0 or 1 or 2 => new NoNamespaceName(local),
            3 => new FingerprintedQName("xml", NamespaceUri.Xml, local),
            4 => new CodedName(pool.AllocateFingerprint(NamespaceUri.Of("http://a.example/"), local), "a", pool),
            5 => new FingerprintedQName("b", NamespaceUri.Of("http://a.example/"), local, pool),
            _ => new FingerprintedQName(string.Empty, NamespaceUri.Null, local),
        };
    }

    private AttributeInfo RandomAttribute(NamePool pool)
    {
        var name = RandomName(pool);
        var props = Next(4) == 0 ? ReceiverOption.IsId : ReceiverOption.None;
        var type = Types[Next(Types.Length)];
        return new AttributeInfo(name, type, "v" + I(Next(100)), Loc.None, props);
    }

    private void AttributeMaps(NamePool pool)
    {
        Line("empty attributes", () => Show(EmptyAttributeMap.Instance));
        IAttributeMap m = EmptyAttributeMap.Instance;
        for (var step = 0; step < 3000; step++)
        {
            var p = "att " + I(step) + " ";
            var op = Next(12);
            var before = m;
            switch (op)
            {
                case 0 or 1:
                    {
                        var a = RandomAttribute(pool);
                        try
                        {
                            m = m.Put(a);
                            Line(p + "put " + ShowAtt(a), () => string.Empty);
                        }
                        catch (ArgumentException)
                        {
                            Line(p + "put " + ShowAtt(a), () => "EXC");
                        }
                        break;
                    }
                case 2:
                    {
                        var n = RandomName(pool);
                        m = m.Remove(n);
                        Line(p + "remove " + n.DisplayName, () => string.Empty);
                        break;
                    }
                case 3:
                    {
                        var n = Next(13);
                        var list = new List<AttributeInfo>();
                        for (var i = 0; i < n; i++)
                        {
                            list.Add(RandomAttribute(pool));
                        }
                        try
                        {
                            m = SequenceTool.AttributeMapFromList(list);
                            Line(p + "fromList " + I(n), () => string.Empty);
                        }
                        catch (ArgumentException)
                        {
                            Line(p + "fromList " + I(n), () => "EXC");
                        }
                        break;
                    }
                case 4:
                    {
                        var n = RandomName(pool);
                        var mm = m;
                        Line(p + "get " + n.DisplayName, () => ShowAtt(mm.Get(n)) + " " + ShowAtt(mm.Get(n.NamespaceUri, n.LocalPart))
                            + " " + Str(mm.GetValue(n.NamespaceUri, n.LocalPart)) + " " + Str(mm.GetValue(n.LocalPart)));
                        break;
                    }
                case 5:
                    {
                        var n = RandomName(pool);
                        var fp = n.ObtainFingerprint(pool);
                        var mm = m;
                        Line(p + "getByFingerprint " + n.DisplayName, () => ShowAtt(mm.GetByFingerprint(fp, pool)));
                        break;
                    }
                case 6:
                    m = m.Apply(a => new AttributeInfo(a.NodeName, a.Type, a.Value + "!", a.Location, a.Properties));
                    Line(p + "apply", () => string.Empty);
                    break;
                case 7:
                    {
                        var mm = m;
                        Line(p + "items", () =>
                        {
                            var sb = new StringBuilder();
                            for (var i = -1; i <= mm.Count; i++)
                            {
                                try
                                {
                                    sb.Append(ShowAtt(mm[i])).Append(';');
                                }
                                catch (ArgumentOutOfRangeException)
                                {
                                    sb.Append("EXC;");
                                }
                            }
                            return sb.ToString();
                        });
                        break;
                    }
                case 8:
                    {
                        var mm = m;
                        Line(p + "ids", () =>
                        {
                            var sb = new StringBuilder();
                            foreach (var a in mm)
                            {
                                sb.Append(a.IsId ? 'T' : 'F');
                            }
                            return sb.ToString();
                        });
                        break;
                    }
                case 9:
                    {
                        var mm = m;
                        Line(p + "asList", () =>
                        {
                            var sb = new StringBuilder();
                            foreach (var a in mm.AsList())
                            {
                                sb.Append(ShowAtt(a)).Append(';');
                            }
                            return sb.ToString();
                        });
                        break;
                    }
                case 10:
                    {
                        var mm = m;
                        Line(p + "verify", () =>
                        {
                            mm.Verify();
                            return "ok";
                        });
                        break;
                    }
                default:
                    if (m.Count > 0)
                    {
                        var first = m[0];
                        var renamed = RandomName(pool);
                        Line(p + "withNodeName", () => ShowAtt(first.WithNodeName(renamed)) + " "
                            + B(ReferenceEquals(SingletonAttributeMap.Of(first), first)) + " " + ShowAtt(new DeletedAttributeInfo(first)));
                    }
                    break;
            }
            var m2 = m;
            Line(p + "map", () => Show(m2) + Same(m2, before));
            if (m.Count > 14)
            {
                m = EmptyAttributeMap.Instance;
            }
        }
    }

    private static string Show(IAttributeMap m)
    {
        var sb = new StringBuilder(m.GetType().Name).Append(' ').Append(I(m.Count)).Append(" [");
        foreach (var a in m)
        {
            sb.Append(ShowAtt(a)).Append(';');
        }
        return sb.Append(']').ToString();
    }

    private static string ShowAtt(AttributeInfo? a)
    {
        if (a is null)
        {
            return "null";
        }
        return a.NodeName.DisplayName + "{" + a.NodeName.Uri + "}=" + Quote(a.Value)
            + "/" + a.Type.Name + "/" + I(a.Properties) + "/" + a.XdmStringValue.StringValue
            + "/" + B(Loc.IsUnknown(a.Location));
    }

    // ---- Formatting, as the Java prints

    private static string Show(StructuredQName? q) =>
        q is null ? "null" : Quote(q.Prefix) + "|" + Quote(q.NamespaceUri.ToString()) + "|" + Quote(q.LocalPart);

    private static string Show(FingerprintedQName n) => Show(n.StructuredQName) + " fp=" + I(n.Fingerprint);

    private static string I(int i) => i.ToString(CultureInfo.InvariantCulture);

    private static string B(bool b) => b ? "true" : "false";

    private static string Str(object? o) => o?.ToString() ?? "null";

    private static string JavaList<T>(IEnumerable<T> items) => "[" + string.Join(", ", items.Select(x => Str(x))) + "]";

    private static string JavaArray<T>(T[] items) => JavaList(items);

    private static string Quote(string? s)
    {
        if (s is null)
        {
            return "null";
        }
        var sb = new StringBuilder("\"");
        foreach (var c in Sagain.Str.StringTool.CodePoints(s))
        {
            if (c < 0x20 || c > 0x7e || c == '"' || c == '\\')
            {
                sb.Append("\\u{").Append(c.ToString("x", CultureInfo.InvariantCulture)).Append('}');
            }
            else
            {
                sb.Append((char)c);
            }
        }
        return sb.Append('"').ToString();
    }

    // Escapes control characters and anything outside ASCII, as the Java does.
    private static string Ascii(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in Sagain.Str.StringTool.CodePoints(s))
        {
            if (c < 0x20 || c > 0x7e)
            {
                sb.Append("\\u{").Append(c.ToString("x", CultureInfo.InvariantCulture)).Append('}');
            }
            else
            {
                sb.Append((char)c);
            }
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
        catch (XPathException e)
        {
            r = "XPE " + (e.ErrorCodeQName is null ? "none" : e.ErrorCodeQName.LocalPart);
        }
#pragma warning disable CA1031 // The Java prints EXC for any exception; so does this.
        catch (Exception)
#pragma warning restore CA1031
        {
            r = "EXC";
        }
        _out.Add(Ascii(op) + "\t" + Ascii(r));
    }
}
