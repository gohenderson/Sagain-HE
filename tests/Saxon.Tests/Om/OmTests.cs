// New in the port: tests of the .NET shape of the names, namespaces and attributes in
// net.sf.saxon.om, and of where the port deliberately differs from the Java (ARCHITECTURE.md,
// "Differences"). OmReferenceTests checks the behaviour against the Java itself.

using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Tests.Om;

public class OmTests
{
    private static readonly NamespaceUri A = NamespaceUri.Of("http://a.example/");
    private static readonly NamespaceUri B = NamespaceUri.Of("http://b.example/");

    private static AttributeInfo Att(string local, string value = "v") =>
        new(new NoNamespaceName(local), BuiltInAtomicType.UntypedAtomic, value, Loc.None, ReceiverOption.None);

    // Java bug not kept: the Java constructor calls remove("xml") and drops the result, so the
    // map keeps the binding (size 2, and "xml" twice among the prefixes).
    [Fact]
    public void ANamespaceMapFromBindingsLeavesOutTheXmlNamespace()
    {
        var map = new NamespaceMap([new NamespaceBinding("xml", NamespaceUri.Xml), new NamespaceBinding("a", A)]);

        Assert.Equal(1, map.Count);
        Assert.Equal(["a", "xml"], map.Prefixes());
        Assert.Equal(NamespaceUri.Xml, map.GetNamespaceUri("xml"));
    }

    // Java bug not kept: the Java keeps both bindings of a prefix (size 3 here).
    [Fact]
    public void ANamespaceMapFromBindingsKeepsTheLastBindingOfAPrefix()
    {
        var map = new NamespaceMap(
        [
            new NamespaceBinding("a", NamespaceUri.Of("http://1/")),
            new NamespaceBinding("b", B),
            new NamespaceBinding("a", NamespaceUri.Of("http://2/")),
        ]);

        Assert.Equal(2, map.Count);
        Assert.Equal(NamespaceUri.Of("http://2/"), map.GetNamespaceUri("a"));
        Assert.Equal("a=http://2/ b=http://b.example/ ", map.ToString());
    }

    [Fact]
    public void ANamespaceMapFromAResolverThatListsXmlLeavesItOut()
    {
        var map = NamespaceMap.FromNamespaceResolver(new ListingResolver());

        Assert.Equal(1, map.Count);
        Assert.Equal("a=http://a.example/ ", map.ToString());
        Assert.Same(map, NamespaceMap.FromNamespaceResolver(map));
    }

    [Fact]
    public void NamespaceMapsAreImmutable()
    {
        var empty = NamespaceMap.Empty;
        var one = empty.Put("a", A);
        var two = one.Put("b", B);

        Assert.True(empty.IsEmpty);
        Assert.Equal(1, one.Count);
        Assert.Equal(2, two.Count);
        Assert.Same(two, two.Put("b", B));
        Assert.Same(two, two.Put("xml", NamespaceUri.Xml));
        Assert.Same(one, one.Remove("z"));
        Assert.Equal(one, two.Remove("b"));
        Assert.Equal(one.GetHashCode(), two.Remove("b").GetHashCode());
        Assert.Throws<ArgumentException>(() => one.Put("xml", A));
        Assert.Throws<ArgumentException>(() => one.Put("x", NamespaceUri.Xml));
    }

    [Fact]
    public void DeltaMapsStayDeltaMapsButMergedMapsArePlain()
    {
        var delta = NamespaceDeltaMap.Empty.Put("a", NamespaceUri.Null).Put("b", B);

        Assert.IsType<NamespaceDeltaMap>(delta);
        Assert.True(delta.AllowsNamespaceUndeclarations);
        Assert.False(NamespaceMap.Empty.AllowsNamespaceUndeclarations);
        Assert.IsType<NamespaceDeltaMap>(((NamespaceMap)delta).Put("c", A));

        var applied = NamespaceMap.Of("a", A).Put("c", A).ApplyDifferences(delta);
        Assert.IsType<NamespaceMap>(applied);
        Assert.Equal("b=http://b.example/ c=http://a.example/ ", applied.ToString());

        var merged = NamespaceMap.Of("c", A).PutAll(delta);
        Assert.IsType<NamespaceMap>(merged);
    }

    [Fact]
    public void NamespaceMapArraysAreReadOnlyViews()
    {
        var map = NamespaceMap.Of("b", B).Put("a", A);

        Assert.Equal(["a", "b"], map.PrefixArray.ToArray());
        Assert.Equal([A, B], map.UriArray.ToArray());
        // (A binding is a set of one binding, which xUnit's collection comparison would recurse into.)
        Assert.True(map.SequenceEqual([new NamespaceBinding("a", A), new NamespaceBinding("b", B)]));
    }

    [Fact]
    public void NamespaceBindingsAreSetsOfOne()
    {
        var binding = new NamespaceBinding("a", A);

        // (A binding is a set of itself, which xUnit's collection comparison would recurse into.)
        Assert.Same(binding, binding.Single());
        Assert.Equal(A, binding.GetNamespaceUri("a"));
        Assert.Null(binding.GetNamespaceUri("b"));
        Assert.True(new NamespaceBinding("a", A).Equals(binding));
        Assert.Equal(new NamespaceBinding("a", A).GetHashCode(), binding.GetHashCode());
        Assert.False(new NamespaceBinding("a", B).Equals(binding));
        Assert.True(NamespaceBinding.DefaultUndeclaration.IsDefaultUndeclaration);
        Assert.True(NamespaceBinding.Xml.IsXmlNamespace);
        Assert.Throws<ArgumentNullException>(() => new NamespaceBinding(null!, A));
    }

    [Fact]
    public void NodeNamesOfEveryKindAreEqualWhenTheirNamesAre()
    {
        var pool = new NamePool();
        INodeName[] names =
        [
            new NoNamespaceName("a"),
            new FingerprintedQName(string.Empty, NamespaceUri.Null, "a"),
            new FingerprintedQName("p", NamespaceUri.Null, "a", pool),
            new CodedName(pool.AllocateFingerprint(NamespaceUri.Null, "a"), string.Empty, pool),
        ];
        foreach (var x in names)
        {
            foreach (var y in names)
            {
                Assert.True(x.Equals(y));
                Assert.Equal(x.GetHashCode(), y.GetHashCode());
            }
        }
        Assert.False(names[0].IsIdentical(names[2]));
        Assert.True(names[0].IsIdentical(names[3]));
    }

    [Fact]
    public void ANoNamespaceNameWithoutACodeHasTheMaskAsItsFingerprint()
    {
        var name = new NoNamespaceName("a");

        Assert.False(name.HasFingerprint);
        Assert.Equal(NamePool.FpMask, name.Fingerprint);
    }

    [Fact]
    public void TheNamePoolAllocatesEachNameOnceAcrossThreads()
    {
        var pool = new NamePool();
        var results = new int[8][];
        Parallel.For(0, 8, t =>
        {
            results[t] = new int[2000];
            for (var i = 0; i < 2000; i++)
            {
                results[t][i] = pool.AllocateFingerprint(A, "n" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        });
        for (var t = 1; t < 8; t++)
        {
            Assert.Equal(results[0], results[t]);
        }
        Assert.Equal(2000, results[0].Distinct().Count());
        for (var i = 0; i < 2000; i++)
        {
            Assert.Equal("n" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), pool.GetLocalName(results[0][i]));
        }
    }

    [Fact]
    public void WellKnownNamesHaveFixedFingerprints()
    {
        var pool = new NamePool();

        Assert.Equal(StandardNames.XsString, pool.AllocateFingerprint(NamespaceUri.Schema, "string"));
        Assert.Equal(StandardNames.XmlId, pool.GetFingerprint(NamespaceUri.Xml, "id"));
        Assert.Equal(-1, pool.GetFingerprint(A, "never"));
        Assert.Null(pool.GetUnprefixedQName(5000));
        Assert.Throws<ArgumentException>(() => pool.AllocateClarkName("{http://a.example/"));
    }

    [Fact]
    public void TheAtomicCounterReturnsTheValueBeforeTheIncrement()
    {
        var counter = new AtomicCounter(5);

        Assert.Equal(5, counter.GetAndIncrement());
        Assert.Equal(7, counter.IncrementAndGet());
        Assert.Equal(7, counter.Value);
    }

    [Fact]
    public void ThePrefixPoolRejectsUnknownCodes()
    {
        var pool = new PrefixPool();

        Assert.Equal(1, pool.ObtainPrefixCode("a"));
        Assert.Equal("a", pool.GetPrefix(1));
        Assert.Throws<ArgumentException>(() => pool.GetPrefix(-1));
        Assert.Throws<ArgumentException>(() => pool.GetPrefix(2));
    }

    [Fact]
    public void TheQNameParserReportsItsErrorCodes()
    {
        var parser = new QNameParser(NamespaceMap.Of("x", A)).WithAcceptEQName(true, 31);

        Assert.Equal(new StructuredQName("x", A, "b"), parser.Parse(" x:b ", NamespaceUri.Null));
        Assert.Equal("XPST0081", Assert.Throws<XPathException>(() => parser.Parse("y:b", NamespaceUri.Null)).ErrorCodeQName!.LocalPart);
        Assert.Equal("XPST0003", Assert.Throws<XPathException>(() => parser.Parse("1b", NamespaceUri.Null)).ErrorCodeQName!.LocalPart);
        Assert.Equal("XQST0070", Assert.Throws<XPathException>(() => parser.Parse("Q{http://www.w3.org/2000/xmlns/}a", NamespaceUri.Null)).ErrorCodeQName!.LocalPart);
        Assert.Null(Assert.Throws<XPathException>(() => parser.Parse("Q{http://a/}p:a", NamespaceUri.Null)).ErrorCodeQName);
        Assert.Same(parser, parser.WithErrorOnBadSyntax("XPST0003"));
    }

    [Fact]
    public void AttributeMapsPickTheirKindBySize()
    {
        Assert.IsType<EmptyAttributeMap>(SequenceTool.AttributeMapFromList([]));
        Assert.IsType<SingletonAttributeMap>(SequenceTool.AttributeMapFromList([Att("a")]));
        Assert.IsType<SmallAttributeMap>(SequenceTool.AttributeMapFromList([.. Enumerable.Range(0, 8).Select(i => Att("a" + i))]));
        Assert.IsType<LargeAttributeMap>(SequenceTool.AttributeMapFromList([.. Enumerable.Range(0, 9).Select(i => Att("a" + i))]));
    }

    // The Java's SmallAttributeMap.asList hands out its own list; the port returns a copy, as the
    // interface's contract says.
    [Fact]
    public void ChangingASmallMapsListDoesntChangeTheMap()
    {
        var map = new SmallAttributeMap([Att("a"), Att("b")]);

        map.AsList().Clear();

        Assert.Equal(2, map.Count);
    }

    [Fact]
    public void ALargeMapKeepsItsOrderWhenAnAttributeIsReplaced()
    {
        var map = new LargeAttributeMap(Enumerable.Range(0, 10).Select(i => Att("a" + i)));

        var replaced = map.Put(Att("a3", "new"));
        var removed = replaced.Remove(new NoNamespaceName("a0"));

        Assert.Equal("new", replaced[3].Value);
        Assert.Equal("new", replaced.GetValue("a3"));
        Assert.Equal("v", map.GetValue("a3"));
        Assert.Equal(9, removed.Count);
        Assert.Equal("a1", removed[0].NodeName.LocalPart);
        Assert.Equal("new", removed.GetValue("a3"));
        Assert.Throws<ArgumentException>(() => new LargeAttributeMap([Att("a"), Att("a")]));
        Assert.Throws<ArgumentOutOfRangeException>(() => map[10]);
    }

    [Fact]
    public void AnAttributeIsAnIdByNameByPropertyOrByType()
    {
        Assert.False(Att("a").IsId);
        Assert.True(new AttributeInfo(StandardNames.XmlIdName, BuiltInAtomicType.UntypedAtomic, "x", Loc.None, 0).IsId);
        Assert.True(new AttributeInfo(new NoNamespaceName("a"), BuiltInAtomicType.UntypedAtomic, "x", Loc.None, ReceiverOption.IsId).IsId);
        Assert.True(new AttributeInfo(new NoNamespaceName("a"), BuiltInAtomicType.Id, "x", Loc.None, 0).IsId);
    }

    [Fact]
    public void LocationsAndOptions()
    {
        Assert.True(Loc.IsUnknown(null));
        Assert.True(Loc.IsUnknown(Loc.None));
        Assert.True(Loc.IsUnknown(new Loc(string.Empty, -1, 5)));
        Assert.False(Loc.IsUnknown(new Loc("file:///a", -1, -1)));
        Assert.Same(Loc.None, Loc.None.SaveLocation());
        Assert.Equal(3, new Loc(new Loc("s", 3, 4)).LineNumber);
        Assert.True(ReceiverOption.Contains(ReceiverOption.IsId | ReceiverOption.IsIdref, ReceiverOption.IsIdref));
        Assert.False(ReceiverOption.Contains(ReceiverOption.IsId, ReceiverOption.IsIdref));
    }

    private sealed class ListingResolver : INamespaceResolver
    {
        public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault) =>
            prefix == "xml" ? NamespaceUri.Xml : prefix == "a" ? A : null;

        public IEnumerable<string> Prefixes() => ["a", "xml"];
    }
}
